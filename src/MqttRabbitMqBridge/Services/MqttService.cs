using Microsoft.Extensions.Options;
using MqttRabbitMqBridge.Configuration;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Extensions.ManagedClient;
using System.Text;
using System.Text.Json;

namespace MqttRabbitMqBridge.Services;

public class MqttService : IMqttService, IDisposable
{
    private readonly MqttSettings _settings;
    private readonly ILogger<MqttService> _logger;
    private IManagedMqttClient? _mqttClient;
    private readonly Dictionary<string, Func<string, string, Task>> _subscriptions = new();
    private bool _isConnected = false;

    public bool IsConnected => _isConnected;

    public event Func<string, string, Task>? MessageReceived;

    public MqttService(IOptions<MqttSettings> settings, ILogger<MqttService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("🔌 Starting MQTT service...");

            var mqttFactory = new MqttFactory();
            _mqttClient = mqttFactory.CreateManagedMqttClient();

            var clientId = _settings.ClientId + "_" + Environment.MachineName + "_" + Guid.NewGuid().ToString("N")[..8];
            
            var clientOptionsBuilder = new MqttClientOptionsBuilder()
                .WithTcpServer(_settings.BrokerHost, _settings.BrokerPort)
                .WithClientId(clientId)
                .WithCleanSession(_settings.CleanSession)
                .WithKeepAlivePeriod(TimeSpan.FromSeconds(_settings.KeepAlivePeriod));

            if (!string.IsNullOrEmpty(_settings.Username))
            {
                clientOptionsBuilder.WithCredentials(_settings.Username, _settings.Password);
            }

            if (_settings.UseTls)
            {
                clientOptionsBuilder.WithTlsOptions(o => o.UseTls());
            }

            var managedOptions = new ManagedMqttClientOptionsBuilder()
                .WithClientOptions(clientOptionsBuilder.Build())
                .WithAutoReconnectDelay(TimeSpan.FromSeconds(_settings.RetryInterval))
                .Build();

            _mqttClient.ConnectedAsync += OnConnectedAsync;
            _mqttClient.DisconnectedAsync += OnDisconnectedAsync;
            _mqttClient.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;

            await _mqttClient.StartAsync(managedOptions);

            _logger.LogInformation("📡 MQTT client started. Connecting to {Host}:{Port}...", 
                _settings.BrokerHost, _settings.BrokerPort);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to start MQTT service");
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_mqttClient != null)
            {
                _logger.LogInformation("🔌 Stopping MQTT service...");
                await _mqttClient.StopAsync();
                _isConnected = false;
                _logger.LogInformation("✅ MQTT service stopped");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error stopping MQTT service");
        }
    }

    public async Task PublishAsync(string topic, object payload, CancellationToken cancellationToken = default)
    {
        if (!_isConnected || _mqttClient == null)
        {
            _logger.LogWarning("⚠️ MQTT client is not connected. Cannot publish to topic: {Topic}", topic);
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(payload);
            var message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(json)
                .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
                .WithRetainFlag(false)
                .Build();

            await _mqttClient.EnqueueAsync(message);
            _logger.LogDebug("📤 Published MQTT message to topic: {Topic}", topic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to publish MQTT message to topic: {Topic}", topic);
            throw;
        }
    }

    public async Task SubscribeAsync(string topic, Func<string, string, Task> messageHandler, CancellationToken cancellationToken = default)
    {
        if (_mqttClient == null)
        {
            throw new InvalidOperationException("MQTT client not initialized");
        }

        try
        {
            _subscriptions[topic] = messageHandler;
            await _mqttClient.SubscribeAsync(topic);
            _logger.LogInformation("🔔 Subscribed to MQTT topic: {Topic}", topic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to subscribe to MQTT topic: {Topic}", topic);
            throw;
        }
    }

    public async Task UnsubscribeAsync(string topic, CancellationToken cancellationToken = default)
    {
        if (_mqttClient == null)
        {
            return;
        }

        try
        {
            _subscriptions.Remove(topic);
            await _mqttClient.UnsubscribeAsync(topic);
            _logger.LogInformation("🔕 Unsubscribed from MQTT topic: {Topic}", topic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to unsubscribe from MQTT topic: {Topic}", topic);
        }
    }

    private Task OnConnectedAsync(MqttClientConnectedEventArgs e)
    {
        _isConnected = true;
        _logger.LogInformation("✅ MQTT client connected to {Host}:{Port}", 
            _settings.BrokerHost, _settings.BrokerPort);
        return Task.CompletedTask;
    }

    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        _isConnected = false;
        _logger.LogWarning("⚠️ MQTT client disconnected: {Reason}", e.Reason);
        return Task.CompletedTask;
    }

    private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        try
        {
            var topic = e.ApplicationMessage.Topic;
            var payload = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment.ToArray());
            
            _logger.LogDebug("📨 Received MQTT message on topic: {Topic}", topic);

            // Find matching subscription handlers
            var matchedHandlers = new List<Task>();
            foreach (var subscription in _subscriptions)
            {
                if (IsTopicMatch(subscription.Key, topic))
                {
                    matchedHandlers.Add(subscription.Value(topic, payload));
                }
            }

            // Also trigger the general event
            if (MessageReceived != null)
            {
                matchedHandlers.Add(MessageReceived(topic, payload));
            }

            if (matchedHandlers.Any())
            {
                await Task.WhenAll(matchedHandlers);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error processing MQTT message");
        }
    }

    private static bool IsTopicMatch(string filter, string topic)
    {
        // Simple topic matching implementation
        // Support for + (single level) and # (multi level) wildcards
        
        if (filter == topic)
            return true;

        var filterParts = filter.Split('/');
        var topicParts = topic.Split('/');

        return MatchTopicParts(filterParts, topicParts, 0, 0);
    }

    private static bool MatchTopicParts(string[] filter, string[] topic, int filterIndex, int topicIndex)
    {
        // End of filter
        if (filterIndex >= filter.Length)
        {
            return topicIndex >= topic.Length;
        }

        // Multi-level wildcard
        if (filter[filterIndex] == "#")
        {
            return true; // # matches everything remaining
        }

        // End of topic but filter continues
        if (topicIndex >= topic.Length)
        {
            return false;
        }

        // Single-level wildcard or exact match
        if (filter[filterIndex] == "+" || filter[filterIndex] == topic[topicIndex])
        {
            return MatchTopicParts(filter, topic, filterIndex + 1, topicIndex + 1);
        }

        return false;
    }

    public void Dispose()
    {
        _mqttClient?.Dispose();
    }
}
