using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MqttRabbitMqBridge.Services;

public class MqttHealthCheck : IHealthCheck
{
    private readonly IMqttService _mqttService;

    public MqttHealthCheck(IMqttService mqttService)
    {
        _mqttService = mqttService;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (_mqttService.IsConnected)
            {
                return Task.FromResult(HealthCheckResult.Healthy("MQTT service is connected"));
            }
            else
            {
                return Task.FromResult(HealthCheckResult.Unhealthy("MQTT service is not connected"));
            }
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy($"MQTT health check failed: {ex.Message}", ex));
        }
    }
}

public class RabbitMqHealthCheck : IHealthCheck
{
    private readonly IRabbitMqService _rabbitMqService;

    public RabbitMqHealthCheck(IRabbitMqService rabbitMqService)
    {
        _rabbitMqService = rabbitMqService;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (_rabbitMqService.IsConnected)
            {
                return Task.FromResult(HealthCheckResult.Healthy("RabbitMQ service is connected"));
            }
            else
            {
                return Task.FromResult(HealthCheckResult.Unhealthy("RabbitMQ service is not connected"));
            }
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy($"RabbitMQ health check failed: {ex.Message}", ex));
        }
    }
}
