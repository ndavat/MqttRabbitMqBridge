namespace MqttRabbitMqBridge.Services;

public class MqttBridgeHostedService : BackgroundService
{
    private readonly IMqttService _mqttService;
    private readonly IRabbitMqService _rabbitMqService;
    private readonly IBridgeService _bridgeService;
    private readonly ILogger<MqttBridgeHostedService> _logger;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public MqttBridgeHostedService(
        IMqttService mqttService,
        IRabbitMqService rabbitMqService,
        IBridgeService bridgeService,
        ILogger<MqttBridgeHostedService> logger,
        IHostApplicationLifetime applicationLifetime)
    {
        _mqttService = mqttService;
        _rabbitMqService = rabbitMqService;
        _bridgeService = bridgeService;
        _logger = logger;
        _applicationLifetime = applicationLifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation("🚀 Starting MQTT-RabbitMQ Bridge Services...");

            // Start services in order
            await _rabbitMqService.StartAsync(stoppingToken);
            await _mqttService.StartAsync(stoppingToken);
            await _bridgeService.StartAsync(stoppingToken);

            _logger.LogInformation("✅ All services started successfully");

            // Keep the service running and perform health checks
            var healthCheckInterval = TimeSpan.FromMinutes(1);
            var lastHealthCheck = DateTimeOffset.UtcNow;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Perform periodic health checks
                    if (DateTimeOffset.UtcNow - lastHealthCheck > healthCheckInterval)
                    {
                        await PerformHealthCheck();
                        lastHealthCheck = DateTimeOffset.UtcNow;
                    }

                    // Wait before next iteration
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // This is expected when cancellation is requested
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ Error in service monitoring loop");
                    
                    // If we get repeated errors, we might want to restart services
                    // For now, we'll just continue and log the error
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }

            _logger.LogInformation("🔌 Service execution completed");
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "💥 Critical error in hosted service");
            
            // Stop the application gracefully
            _applicationLifetime.StopApplication();
            throw;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🔌 Stopping MQTT-RabbitMQ Bridge Services...");

        try
        {
            // Stop services in reverse order
            await _bridgeService.StopAsync(cancellationToken);
            await _mqttService.StopAsync(cancellationToken);
            await _rabbitMqService.StopAsync(cancellationToken);

            _logger.LogInformation("✅ All services stopped successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error stopping services");
        }

        await base.StopAsync(cancellationToken);
    }

    private async Task PerformHealthCheck()
    {
        try
        {
            var mqttHealthy = _mqttService.IsConnected;
            var rabbitMqHealthy = _rabbitMqService.IsConnected;
            
            if (mqttHealthy && rabbitMqHealthy)
            {
                _logger.LogDebug("💚 Health check passed - all services healthy");
            }
            else
            {
                _logger.LogWarning("⚠️ Health check issues detected - MQTT: {MqttStatus}, RabbitMQ: {RabbitMqStatus}", 
                    mqttHealthy ? "Connected" : "Disconnected",
                    rabbitMqHealthy ? "Connected" : "Disconnected");
            }

            // Get bridge statistics
            var stats = await _bridgeService.GetStatisticsAsync();
            _logger.LogDebug("📊 Bridge Statistics - Processed: {Processed}, Failed: {Failed}, MQTT→RabbitMQ: {M2R}, RabbitMQ→MQTT: {R2M}", 
                stats.MessagesProcessed, stats.MessagesFailed, stats.MqttToRabbitMqCount, stats.RabbitMqToMqttCount);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ Error performing health check");
        }
    }
}
