namespace MqttRabbitMqBridge.Services;

public interface IMqttService
{
    bool IsConnected { get; }
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task PublishAsync(string topic, object payload, CancellationToken cancellationToken = default);
    Task SubscribeAsync(string topic, Func<string, string, Task> messageHandler, CancellationToken cancellationToken = default);
    Task UnsubscribeAsync(string topic, CancellationToken cancellationToken = default);
    event Func<string, string, Task> MessageReceived;
}

public interface IRabbitMqService
{
    bool IsConnected { get; }
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task PublishAsync(string exchange, string routingKey, object message, CancellationToken cancellationToken = default);
    Task SubscribeAsync(string queueName, Func<string, Task> messageHandler, CancellationToken cancellationToken = default);
    Task DeclareTopologyAsync(CancellationToken cancellationToken = default);
}

public interface IBridgeService
{
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task<BridgeStatistics> GetStatisticsAsync();
}

public record BridgeStatistics(
    int MessagesProcessed,
    int MessagesFailed,
    int MqttToRabbitMqCount,
    int RabbitMqToMqttCount,
    DateTimeOffset LastMessageTime,
    TimeSpan Uptime
);

public record BridgeMessage(
    string Id,
    string Source,
    string OriginalTopic,
    string Payload,
    DateTimeOffset Timestamp,
    Dictionary<string, object> Metadata
);
