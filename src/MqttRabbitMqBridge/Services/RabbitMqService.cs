using Microsoft.Extensions.Options;
using MqttRabbitMqBridge.Configuration;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

namespace MqttRabbitMqBridge.Services;

public class RabbitMqService : IRabbitMqService, IDisposable
{
    private readonly RabbitMqSettings _settings;
    private readonly ILogger<RabbitMqService> _logger;
    private IConnection? _connection;
    private IModel? _channel;
    private readonly Dictionary<string, Func<string, Task>> _subscriptions = new();
    private bool _isConnected = false;

    public bool IsConnected => _isConnected;

    public RabbitMqService(IOptions<RabbitMqSettings> settings, ILogger<RabbitMqService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("🔌 Starting RabbitMQ service...");

            var factory = new ConnectionFactory();

            if (_settings.UseLocal)
            {
                // Use local RabbitMQ configuration
                factory.HostName = _settings.Host;
                factory.Port = _settings.Port;
                factory.UserName = _settings.Username;
                factory.Password = _settings.Password;
                factory.VirtualHost = _settings.VirtualHost;
                
                _logger.LogInformation("🐰 Connecting to local RabbitMQ at {Host}:{Port}", 
                    _settings.Host, _settings.Port);
            }
            else if (!string.IsNullOrEmpty(_settings.ConnectionString))
            {
                // Use hosted RabbitMQ (e.g., CloudAMQP)
                factory.Uri = new Uri(_settings.ConnectionString);
                _logger.LogInformation("🐰 Connecting to hosted RabbitMQ");
            }
            else
            {
                throw new InvalidOperationException(
                    "No valid RabbitMQ configuration found. Either set UseLocal=true or provide ConnectionString");
            }

            // Configure connection settings for better reliability
            factory.AutomaticRecoveryEnabled = _settings.AutomaticRecoveryEnabled;
            factory.TopologyRecoveryEnabled = _settings.TopologyRecoveryEnabled;
            factory.RequestedHeartbeat = TimeSpan.FromSeconds(_settings.RequestedHeartbeat);
            factory.NetworkRecoveryInterval = TimeSpan.FromSeconds(_settings.NetworkRecoveryInterval);

            _connection = await Task.Run(() => factory.CreateConnection());
            _channel = _connection.CreateModel();

            _connection.ConnectionShutdown += OnConnectionShutdown;

            // Declare topology
            await DeclareTopologyAsync(cancellationToken);

            _isConnected = true;
            _logger.LogInformation("✅ Successfully connected to RabbitMQ");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to connect to RabbitMQ");
            _isConnected = false;
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("🔌 Stopping RabbitMQ service...");
            
            _channel?.Close();
            _connection?.Close();
            _isConnected = false;
            
            _logger.LogInformation("✅ RabbitMQ connection closed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error closing RabbitMQ connection");
        }

        await Task.CompletedTask;
    }

    public async Task PublishAsync(string exchange, string routingKey, object message, CancellationToken cancellationToken = default)
    {
        if (!_isConnected || _channel == null)
        {
            _logger.LogWarning("⚠️ RabbitMQ channel is not available. Cannot publish message");
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = _channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.MessageId = Guid.NewGuid().ToString();
            properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            properties.ContentType = "application/json";
            properties.DeliveryMode = 2; // persistent

            _channel.BasicPublish(
                exchange: exchange,
                routingKey: routingKey,
                basicProperties: properties,
                body: body);

            _logger.LogDebug("📤 Published RabbitMQ message to exchange: {Exchange}, routingKey: {RoutingKey}", 
                exchange, routingKey);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to publish RabbitMQ message to exchange: {Exchange}, routingKey: {RoutingKey}", 
                exchange, routingKey);
            throw;
        }

        await Task.CompletedTask;
    }

    public async Task SubscribeAsync(string queueName, Func<string, Task> messageHandler, CancellationToken cancellationToken = default)
    {
        if (!_isConnected || _channel == null)
        {
            _logger.LogWarning("⚠️ RabbitMQ channel is not available. Cannot subscribe to queue: {QueueName}", queueName);
            return;
        }

        try
        {
            var consumer = new EventingBasicConsumer(_channel);
            _subscriptions[queueName] = messageHandler;

            consumer.Received += async (model, ea) =>
            {
                try
                {
                    var body = ea.Body.ToArray();
                    var message = Encoding.UTF8.GetString(body);
                    
                    _logger.LogDebug("📨 Received RabbitMQ message from queue: {QueueName}", queueName);

                    if (_subscriptions.TryGetValue(queueName, out var handler))
                    {
                        await handler(message);
                    }

                    // Acknowledge the message
                    _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ Error processing RabbitMQ message from queue: {QueueName}", queueName);
                    
                    // Send to dead letter queue by rejecting without requeue
                    _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
                }
            };

            _channel.BasicConsume(queue: queueName, autoAck: false, consumer: consumer);
            _logger.LogInformation("🔔 Subscribed to RabbitMQ queue: {QueueName}", queueName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to subscribe to RabbitMQ queue: {QueueName}", queueName);
            throw;
        }

        await Task.CompletedTask;
    }

    public async Task DeclareTopologyAsync(CancellationToken cancellationToken = default)
    {
        if (!_isConnected || _channel == null)
        {
            _logger.LogWarning("⚠️ RabbitMQ channel is not available. Cannot declare topology");
            return;
        }

        try
        {
            _logger.LogInformation("🏗️ Declaring RabbitMQ topology...");

            // Declare dead letter exchange and queue first
            _channel.ExchangeDeclare(
                exchange: _settings.DeadLetterExchange, 
                type: ExchangeType.Topic, 
                durable: true);

            _channel.QueueDeclare(
                queue: _settings.DeadLetterQueue, 
                durable: true, 
                exclusive: false, 
                autoDelete: false);

            _channel.QueueBind(
                queue: _settings.DeadLetterQueue, 
                exchange: _settings.DeadLetterExchange, 
                routingKey: "#");

            // Declare main exchange
            _channel.ExchangeDeclare(
                exchange: _settings.ExchangeName, 
                type: ExchangeType.Topic, 
                durable: true);

            // Declare main queue with dead letter exchange
            var arguments = new Dictionary<string, object>
            {
                ["x-dead-letter-exchange"] = _settings.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = "failed",
                ["x-message-ttl"] = _settings.RequestedHeartbeat * 1000 * 60, // TTL in milliseconds
                ["x-max-length"] = 10000 // Maximum queue length
            };

            _channel.QueueDeclare(
                queue: _settings.QueueName, 
                durable: true, 
                exclusive: false, 
                autoDelete: false,
                arguments: arguments);

            // Bind main queue to exchange
            _channel.QueueBind(
                queue: _settings.QueueName, 
                exchange: _settings.ExchangeName, 
                routingKey: _settings.RoutingKey);

            _logger.LogInformation("✅ RabbitMQ topology declared successfully");
            _logger.LogDebug("📋 Exchange: {Exchange}, Queue: {Queue}, RoutingKey: {RoutingKey}", 
                _settings.ExchangeName, _settings.QueueName, _settings.RoutingKey);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to declare RabbitMQ topology");
            throw;
        }

        await Task.CompletedTask;
    }

    private void OnConnectionShutdown(object? sender, ShutdownEventArgs e)
    {
        _isConnected = false;
        _logger.LogWarning("⚠️ RabbitMQ connection shutdown: {Reason}", e.ReplyText);
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
