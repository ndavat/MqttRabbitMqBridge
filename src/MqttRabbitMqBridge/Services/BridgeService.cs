using Microsoft.Extensions.Options;
using MqttRabbitMqBridge.Configuration;
using System.Collections.Concurrent;
using System.Text.Json;

namespace MqttRabbitMqBridge.Services;

public class BridgeService : IBridgeService
{
    private readonly MqttSettings _mqttSettings;
    private readonly RabbitMqSettings _rabbitMqSettings;
    private readonly BridgeSettings _bridgeSettings;
    private readonly IMqttService _mqttService;
    private readonly IRabbitMqService _rabbitMqService;
    private readonly ILogger<BridgeService> _logger;

    private readonly ConcurrentDictionary<string, BridgeMessage> _messageCache = new();
    private int _messagesProcessed = 0;
    private int _messagesFailed = 0;
    private int _mqttToRabbitMqCount = 0;
    private int _rabbitMqToMqttCount = 0;
    private DateTimeOffset _startTime = DateTimeOffset.UtcNow;
    private DateTimeOffset _lastMessageTime = DateTimeOffset.MinValue;

    public BridgeService(
        IOptions<MqttSettings> mqttSettings,
        IOptions<RabbitMqSettings> rabbitMqSettings,
        IOptions<BridgeSettings> bridgeSettings,
        IMqttService mqttService,
        IRabbitMqService rabbitMqService,
        ILogger<BridgeService> logger)
    {
        _mqttSettings = mqttSettings.Value;
        _rabbitMqSettings = rabbitMqSettings.Value;
        _bridgeSettings = bridgeSettings.Value;
        _mqttService = mqttService;
        _rabbitMqService = rabbitMqService;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("🌉 Starting Bridge Service...");

        try
        {
            // Set up MQTT message handling
            _mqttService.MessageReceived += OnMqttMessageReceived;

            // Subscribe to configured MQTT topics
            foreach (var topic in _mqttSettings.SubscribeTopics)
            {
                await _mqttService.SubscribeAsync(topic, OnMqttMessageReceived, cancellationToken);
                _logger.LogInformation("🔔 Bridge subscribed to MQTT topic: {Topic}", topic);
            }

            // Subscribe to RabbitMQ queue for bidirectional bridging (optional)
            await _rabbitMqService.SubscribeAsync(_rabbitMqSettings.QueueName, OnRabbitMqMessageReceived, cancellationToken);

            _logger.LogInformation("✅ Bridge Service started successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to start Bridge Service");
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("🔌 Stopping Bridge Service...");

        try
        {
            _mqttService.MessageReceived -= OnMqttMessageReceived;
            _logger.LogInformation("✅ Bridge Service stopped");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error stopping Bridge Service");
        }

        await Task.CompletedTask;
    }

    public async Task<BridgeStatistics> GetStatisticsAsync()
    {
        return await Task.FromResult(new BridgeStatistics(
            _messagesProcessed,
            _messagesFailed,
            _mqttToRabbitMqCount,
            _rabbitMqToMqttCount,
            _lastMessageTime,
            DateTimeOffset.UtcNow - _startTime
        ));
    }

    private async Task OnMqttMessageReceived(string topic, string payload)
    {
        try
        {
            _logger.LogDebug("🌉 Processing MQTT message from topic: {Topic}", topic);

            var messageId = Guid.NewGuid().ToString();
            var bridgeMessage = new BridgeMessage(
                messageId,
                "MQTT",
                topic,
                payload,
                DateTimeOffset.UtcNow,
                new Dictionary<string, object>
                {
                    ["OriginalTopic"] = topic,
                    ["Source"] = "MQTT",
                    ["ProcessedBy"] = Environment.MachineName
                }
            );

            // Check for duplicate messages if deduplication is enabled
            if (_bridgeSettings.EnableMessageDeduplication)
            {
                var cacheKey = GenerateCacheKey(topic, payload);
                if (_messageCache.ContainsKey(cacheKey))
                {
                    _logger.LogDebug("🔄 Duplicate message detected, skipping: {Topic}", topic);
                    return;
                }

                _messageCache.TryAdd(cacheKey, bridgeMessage);
                
                // Clean up old cache entries periodically
                CleanupMessageCache();
            }

            // Forward message to RabbitMQ
            var routingKey = GenerateRoutingKey(topic);
            var enrichedPayload = new
            {
                Id = messageId,
                Source = "MQTT",
                OriginalTopic = topic,
                Payload = payload,
                Timestamp = DateTimeOffset.UtcNow,
                Metadata = bridgeMessage.Metadata
            };

            await RetryAsync(async () =>
            {
                await _rabbitMqService.PublishAsync(_rabbitMqSettings.ExchangeName, routingKey, enrichedPayload);
            });

            Interlocked.Increment(ref _messagesProcessed);
            Interlocked.Increment(ref _mqttToRabbitMqCount);
            _lastMessageTime = DateTimeOffset.UtcNow;

            _logger.LogDebug("✅ Successfully bridged MQTT message to RabbitMQ: {Topic} -> {RoutingKey}", topic, routingKey);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _messagesFailed);
            _logger.LogError(ex, "❌ Failed to bridge MQTT message from topic: {Topic}", topic);
        }
    }

    private async Task OnRabbitMqMessageReceived(string message)
    {
        try
        {
            _logger.LogDebug("🌉 Processing RabbitMQ message");

            var messageData = JsonSerializer.Deserialize<JsonElement>(message);
            
            // Check if this message originated from MQTT (avoid infinite loops)
            if (messageData.TryGetProperty("Source", out var source) && source.GetString() == "MQTT")
            {
                _logger.LogDebug("🔄 Skipping RabbitMQ message that originated from MQTT");
                return;
            }

            // Extract topic and payload for MQTT publishing
            var mqttTopic = _mqttSettings.PublishTopicPrefix + "rabbitmq/" + Guid.NewGuid().ToString("N")[..8];
            
            if (messageData.TryGetProperty("OriginalTopic", out var originalTopic))
            {
                mqttTopic = _mqttSettings.PublishTopicPrefix + originalTopic.GetString()?.Replace("/", "_");
            }

            var enrichedPayload = new
            {
                Source = "RabbitMQ",
                ProcessedAt = DateTimeOffset.UtcNow,
                OriginalMessage = message
            };

            await RetryAsync(async () =>
            {
                await _mqttService.PublishAsync(mqttTopic, enrichedPayload);
            });

            Interlocked.Increment(ref _messagesProcessed);
            Interlocked.Increment(ref _rabbitMqToMqttCount);
            _lastMessageTime = DateTimeOffset.UtcNow;

            _logger.LogDebug("✅ Successfully bridged RabbitMQ message to MQTT: {Topic}", mqttTopic);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _messagesFailed);
            _logger.LogError(ex, "❌ Failed to bridge RabbitMQ message");
        }
    }

    private string GenerateRoutingKey(string mqttTopic)
    {
        // Convert MQTT topic to RabbitMQ routing key
        // Replace MQTT wildcards with RabbitMQ routing patterns
        var routingKey = mqttTopic
            .Replace("/", ".")
            .Replace("+", "*")
            .Replace("#", "#");

        // Ensure it fits RabbitMQ naming conventions
        if (string.IsNullOrEmpty(routingKey))
        {
            routingKey = "unknown";
        }

        return $"mqtt.{routingKey}";
    }

    private string GenerateCacheKey(string topic, string payload)
    {
        // Simple cache key generation - you might want to improve this
        var combined = $"{topic}:{payload}";
        return Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(combined)))[..16];
    }

    private void CleanupMessageCache()
    {
        // Clean up cache entries older than TTL
        var cutoffTime = DateTimeOffset.UtcNow.AddSeconds(-_bridgeSettings.MessageTtlSeconds);
        var keysToRemove = _messageCache
            .Where(kvp => kvp.Value.Timestamp < cutoffTime)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in keysToRemove)
        {
            _messageCache.TryRemove(key, out _);
        }

        if (keysToRemove.Count > 0)
        {
            _logger.LogDebug("🧹 Cleaned up {Count} expired message cache entries", keysToRemove.Count);
        }
    }

    private async Task RetryAsync(Func<Task> operation)
    {
        var retryCount = 0;
        while (retryCount < _bridgeSettings.MessageRetryCount)
        {
            try
            {
                await operation();
                return;
            }
            catch (Exception ex) when (retryCount < _bridgeSettings.MessageRetryCount - 1)
            {
                retryCount++;
                _logger.LogWarning(ex, "⚠️ Operation failed, retrying {RetryCount}/{MaxRetries}", retryCount, _bridgeSettings.MessageRetryCount);
                await Task.Delay(_bridgeSettings.MessageRetryDelayMs);
            }
        }
    }
}
