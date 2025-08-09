using DotNetEnv;
using MqttRabbitMqBridge.Configuration;
using MqttRabbitMqBridge.Services;
using Serilog;

// Load .env file if it exists (this will override appsettings.json values via environment variables)
if (File.Exists(".env"))
{
    Env.Load(".env");
    Console.WriteLine("📄 Loaded configuration from .env file");
}
else if (File.Exists("/app/.env"))
{
    Env.Load("/app/.env");
    Console.WriteLine("📄 Loaded configuration from /app/.env file");
}

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog for better logging
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/app-.log", 
        rollingInterval: RollingInterval.Day,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Configure options from appsettings.json and environment variables
builder.Services.Configure<MqttSettings>(options =>
{
    // Load from appsettings.json first
    builder.Configuration.GetSection("MqttConfiguration").Bind(options);
    
    // Override with environment variables if they exist
    options.BrokerHost = Environment.GetEnvironmentVariable("MQTT_BROKER_HOST") ?? options.BrokerHost;
    options.BrokerPort = int.TryParse(Environment.GetEnvironmentVariable("MQTT_BROKER_PORT"), out var port) ? port : options.BrokerPort;
    options.ClientId = Environment.GetEnvironmentVariable("MQTT_CLIENT_ID") ?? options.ClientId;
    options.Username = Environment.GetEnvironmentVariable("MQTT_USERNAME") ?? options.Username;
    options.Password = Environment.GetEnvironmentVariable("MQTT_PASSWORD") ?? options.Password;
    options.UseTls = bool.TryParse(Environment.GetEnvironmentVariable("MQTT_USE_TLS"), out var useTls) ? useTls : options.UseTls;
    
    // Handle topic lists from environment variables
    var subscribeTopics = Environment.GetEnvironmentVariable("MQTT_SUBSCRIBE_TOPICS");
    if (!string.IsNullOrEmpty(subscribeTopics))
    {
        options.SubscribeTopics = subscribeTopics.Split(',').Select(t => t.Trim()).ToArray();
    }
    
    options.PublishTopicPrefix = Environment.GetEnvironmentVariable("MQTT_PUBLISH_TOPIC_PREFIX") ?? options.PublishTopicPrefix;
});

builder.Services.Configure<RabbitMqSettings>(options =>
{
    // Load from appsettings.json first
    builder.Configuration.GetSection("RabbitMqConfiguration").Bind(options);
    
    // Override with environment variables if they exist
    options.UseLocal = bool.TryParse(Environment.GetEnvironmentVariable("USE_LOCAL_RABBITMQ"), out var useLocal) ? useLocal : options.UseLocal;
    options.Host = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? options.Host;
    options.Port = int.TryParse(Environment.GetEnvironmentVariable("RABBITMQ_PORT"), out var rabbitPort) ? rabbitPort : options.Port;
    options.Username = Environment.GetEnvironmentVariable("RABBITMQ_USERNAME") ?? options.Username;
    options.Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? options.Password;
    options.VirtualHost = Environment.GetEnvironmentVariable("RABBITMQ_VIRTUAL_HOST") ?? options.VirtualHost;
    options.ConnectionString = Environment.GetEnvironmentVariable("RABBITMQ_CONNECTION_STRING") ?? options.ConnectionString;
    options.ExchangeName = Environment.GetEnvironmentVariable("RABBITMQ_EXCHANGE_NAME") ?? options.ExchangeName;
    options.QueueName = Environment.GetEnvironmentVariable("RABBITMQ_QUEUE_NAME") ?? options.QueueName;
    options.RoutingKey = Environment.GetEnvironmentVariable("RABBITMQ_ROUTING_KEY") ?? options.RoutingKey;
});

builder.Services.Configure<BridgeSettings>(options =>
{
    // Load from appsettings.json first
    builder.Configuration.GetSection("BridgeConfiguration").Bind(options);
    
    // Override with environment variables
    options.MessageRetryCount = int.TryParse(Environment.GetEnvironmentVariable("MESSAGE_RETRY_COUNT"), out var retryCount) ? retryCount : options.MessageRetryCount;
    options.MessageRetryDelayMs = int.TryParse(Environment.GetEnvironmentVariable("MESSAGE_RETRY_DELAY_MS"), out var retryDelay) ? retryDelay : options.MessageRetryDelayMs;
    options.BatchSize = int.TryParse(Environment.GetEnvironmentVariable("BATCH_SIZE"), out var batchSize) ? batchSize : options.BatchSize;
    options.HealthCheckInterval = int.TryParse(Environment.GetEnvironmentVariable("HEALTH_CHECK_INTERVAL_SECONDS"), out var healthInterval) ? healthInterval : options.HealthCheckInterval;
});

// Configure Swagger
var enableSwagger = bool.TryParse(Environment.GetEnvironmentVariable("ENABLE_SWAGGER"), out var swagger) ? swagger : 
                   builder.Configuration.GetSection("SwaggerConfiguration:Enable").Get<bool>() ?? true;

if (enableSwagger)
{
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = builder.Configuration["SwaggerConfiguration:Title"] ?? "MQTT-RabbitMQ Bridge API",
            Version = builder.Configuration["SwaggerConfiguration:Version"] ?? "v1",
            Description = builder.Configuration["SwaggerConfiguration:Description"] ?? "API for bridging messages between MQTT and RabbitMQ"
        });
    });
}

// Configure CORS
var corsOrigins = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS") ?? 
                 string.Join(",", builder.Configuration.GetSection("CorsConfiguration:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>());

if (!string.IsNullOrEmpty(corsOrigins))
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowSpecificOrigins", policy =>
        {
            policy.WithOrigins(corsOrigins.Split(','))
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
    });
}

// Register application services
builder.Services.AddSingleton<IMqttService, MqttService>();
builder.Services.AddSingleton<IRabbitMqService, RabbitMqService>();
builder.Services.AddSingleton<IBridgeService, BridgeService>();

// Register hosted services
builder.Services.AddHostedService<MqttBridgeHostedService>();

// Add health checks
builder.Services.AddHealthChecks()
    .AddCheck<MqttHealthCheck>("mqtt")
    .AddCheck<RabbitMqHealthCheck>("rabbitmq");

var app = builder.Build();

// Configure the HTTP request pipeline
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "MQTT-RabbitMQ Bridge API v1");
        c.RoutePrefix = "swagger";
    });
}

if (!string.IsNullOrEmpty(corsOrigins))
{
    app.UseCors("AllowSpecificOrigins");
}

app.UseRouting();

// Map health check endpoint
app.MapHealthChecks("/health");

// Map controllers
app.MapControllers();

// Add some basic endpoints for testing and monitoring
app.MapGet("/", () => new
{
    Service = "MQTT-RabbitMQ Bridge",
    Status = "Running",
    Timestamp = DateTimeOffset.UtcNow,
    Environment = app.Environment.EnvironmentName,
    Version = "1.0.0",
    Endpoints = new
    {
        Health = "/health",
        Swagger = enableSwagger ? "/swagger" : null,
        Api = "/api"
    }
});

app.MapPost("/api/mqtt/publish", async (IMqttService mqttService, PublishRequest request) =>
{
    try
    {
        await mqttService.PublishAsync(request.Topic, request.Payload);
        return Results.Ok(new { Success = true, Message = $"Published to MQTT topic: {request.Topic}" });
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Failed to publish MQTT message");
        return Results.BadRequest(new { Success = false, Error = ex.Message });
    }
});

app.MapPost("/api/rabbitmq/publish", async (IRabbitMqService rabbitMqService, PublishRabbitMqRequest request) =>
{
    try
    {
        await rabbitMqService.PublishAsync(request.Exchange, request.RoutingKey, request.Message);
        return Results.Ok(new { Success = true, Message = $"Published to RabbitMQ exchange: {request.Exchange}" });
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Failed to publish RabbitMQ message");
        return Results.BadRequest(new { Success = false, Error = ex.Message });
    }
});

app.MapGet("/api/status", (IMqttService mqttService, IRabbitMqService rabbitMqService) =>
{
    return new
    {
        MqttConnected = mqttService.IsConnected,
        RabbitMqConnected = rabbitMqService.IsConnected,
        Timestamp = DateTimeOffset.UtcNow
    };
});

try
{
    Log.Information("🚀 Starting MQTT-RabbitMQ Bridge Application");
    Log.Information("📡 MQTT Broker: {MqttHost}:{MqttPort}", 
        Environment.GetEnvironmentVariable("MQTT_BROKER_HOST") ?? "broker.hivemq.com",
        Environment.GetEnvironmentVariable("MQTT_BROKER_PORT") ?? "1883");
    Log.Information("🐰 RabbitMQ Mode: {RabbitMqMode}", 
        bool.TryParse(Environment.GetEnvironmentVariable("USE_LOCAL_RABBITMQ"), out var isLocal) && isLocal ? "Local" : "Hosted");
    
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "❌ Application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Request DTOs
public record PublishRequest(string Topic, object Payload);
public record PublishRabbitMqRequest(string Exchange, string RoutingKey, object Message);
