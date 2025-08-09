namespace MqttRabbitMqBridge.Configuration;

public class MqttSettings
{
    public string BrokerHost { get; set; } = "broker.hivemq.com";
    public int BrokerPort { get; set; } = 1883;
    public string ClientId { get; set; } = "dotnet-mqtt-bridge";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool UseTls { get; set; } = false;
    public string[] SubscribeTopics { get; set; } = Array.Empty<string>();
    public string PublishTopicPrefix { get; set; } = "processed/";
    public int KeepAlivePeriod { get; set; } = 60;
    public bool CleanSession { get; set; } = true;
    public int RetryInterval { get; set; } = 5;
}

public class RabbitMqSettings
{
    public bool UseLocal { get; set; } = true;
    public string Host { get; set; } = "rabbitmq";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public string ConnectionString { get; set; } = string.Empty;
    public string ExchangeName { get; set; } = "mqtt_bridge_exchange";
    public string QueueName { get; set; } = "mqtt_messages_queue";
    public string RoutingKey { get; set; } = "mqtt.messages";
    public string DeadLetterExchange { get; set; } = "mqtt_bridge_dlx";
    public string DeadLetterQueue { get; set; } = "mqtt_messages_dlq";
    public bool AutomaticRecoveryEnabled { get; set; } = true;
    public bool TopologyRecoveryEnabled { get; set; } = true;
    public int RequestedHeartbeat { get; set; } = 60;
    public int NetworkRecoveryInterval { get; set; } = 10;
}

public class BridgeSettings
{
    public int MessageRetryCount { get; set; } = 3;
    public int MessageRetryDelayMs { get; set; } = 1000;
    public int BatchSize { get; set; } = 100;
    public int HealthCheckInterval { get; set; } = 30;
    public bool EnableMessageDeduplication { get; set; } = true;
    public int MessageTtlSeconds { get; set; } = 3600;
    public int MaxQueueLength { get; set; } = 10000;
}

public class SwaggerSettings
{
    public bool Enable { get; set; } = true;
    public string Title { get; set; } = "MQTT-RabbitMQ Bridge API";
    public string Version { get; set; } = "v1";
    public string Description { get; set; } = "API for bridging messages between MQTT and RabbitMQ";
}

public class CorsSettings
{
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
    public string[] AllowedMethods { get; set; } = Array.Empty<string>();
    public string[] AllowedHeaders { get; set; } = Array.Empty<string>();
    public bool AllowCredentials { get; set; } = true;
}
