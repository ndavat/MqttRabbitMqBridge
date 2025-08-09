# MQTT-RabbitMQ Bridge Development Environment

A complete Docker-based development environment for a .NET 8 application that bridges MQTT and RabbitMQ messaging systems.

## Features

- **🐰 RabbitMQ Integration**: Support for both local (containerized) and hosted RabbitMQ (CloudAMQP)
- **📡 MQTT Connectivity**: Connects to HiveMQ public broker by default, fully configurable
- **🌉 Message Bridging**: Bidirectional message routing between MQTT and RabbitMQ
- **🔧 Configuration Management**: All settings configurable via `appsettings.json` and `.env` files
- **🚀 Docker Development**: Complete containerized development environment
- **🏥 Health Monitoring**: Built-in health checks and monitoring
- **📊 Statistics**: Real-time bridge statistics and metrics
- **🔄 Auto-Recovery**: Automatic connection recovery and retry logic

---

## Quick Start

### Option 1: Local RabbitMQ (Default)

```bash
# Clone and navigate to project
cd /path/to/project

# Start all services (RabbitMQ + .NET app)
docker-compose up -d

# View logs
docker-compose logs -f dotnet-app
```

### Option 2: Hosted RabbitMQ (CloudAMQP)

```bash
# 1. Update .env file
echo "USE_LOCAL_RABBITMQ=false" >> .env
echo "RABBITMQ_CONNECTION_STRING=amqps://user:pass@your-instance.cloudamqp.com/vhost" >> .env

# 2. Start only the .NET app (RabbitMQ service disabled)
docker-compose up -d dotnet-app
```

---

## Project Structure

```
📁 attempt-3.2/
├── 🐳 docker-compose.yml          # Multi-service Docker configuration
├── 🐳 Dockerfile                  # .NET application container
├── 📜 entrypoint.sh               # Container initialization script
├── ⚙️ .env                        # Environment configuration
├── ⚙️ .env.example               # Environment template
├── ⚙️ appsettings.json            # Default application settings
├── 📖 README.md                   # This documentation
│
├── 📁 src/MqttRabbitMqBridge/
│   ├── 🚀 Program.cs              # Application entry point
│   ├── 📁 Configuration/
│   │   └── Settings.cs            # Configuration models
│   └── 📁 Services/
│       ├── Interfaces.cs          # Service contracts
│       ├── MqttService.cs         # MQTT client implementation
│       ├── RabbitMqService.cs     # RabbitMQ client implementation
│       ├── BridgeService.cs       # Message bridging logic
│       ├── MqttBridgeHostedService.cs  # Background service coordinator
│       └── HealthChecks.cs        # Health monitoring
```

---

## Configuration

### Environment Variables (.env file)

| Category | Variable | Default | Description |
|----------|----------|---------|-------------|
| **MQTT** | `MQTT_BROKER_HOST` | `broker.hivemq.com` | MQTT broker hostname |
| | `MQTT_BROKER_PORT` | `1883` | MQTT broker port |
| | `MQTT_CLIENT_ID` | `dotnet-mqtt-bridge` | Client identifier |
| | `MQTT_USERNAME` | *(empty)* | Authentication username |
| | `MQTT_PASSWORD` | *(empty)* | Authentication password |
| | `MQTT_USE_TLS` | `false` | Enable TLS/SSL |
| **RabbitMQ** | `USE_LOCAL_RABBITMQ` | `true` | Use local vs hosted |
| | `RABBITMQ_HOST` | `rabbitmq` | Local RabbitMQ hostname |
| | `RABBITMQ_PORT` | `5672` | Local RabbitMQ port |
| | `RABBITMQ_USERNAME` | `guest` | Local username |
| | `RABBITMQ_PASSWORD` | `guest` | Local password |
| | `RABBITMQ_CONNECTION_STRING` | *(empty)* | Hosted connection string |
| **Bridge** | `MESSAGE_RETRY_COUNT` | `3` | Retry attempts |
| | `BATCH_SIZE` | `100` | Processing batch size |
| | `LOG_LEVEL` | `Information` | Logging verbosity |

### Configuration Priority

1. **Environment Variables** (highest priority)
2. **appsettings.json** (fallback defaults)

---

## CloudAMQP Setup (Free Hosted RabbitMQ)

### Why CloudAMQP?
- ✅ **Free Tier**: 1M messages/month, 20 connections
- ✅ **No Credit Card Required**
- ✅ **Production-Ready**: Managed infrastructure
- ✅ **Easy Setup**: 5-minute configuration

### Setup Steps

1. **Create Account**
   ```bash
   # Visit https://www.cloudamqp.com/
   # Click "Get started for free"
   # Sign up with email (no credit card needed)
   ```

2. **Create Instance**
   - Plan: **"Little Lemur (Free)"**
   - Name: `mqtt-bridge-dev`
   - Region: Choose closest to your location
   - Click **"Create instance"**

3. **Get Connection Details**
   ```bash
   # From your CloudAMQP dashboard:
   # Click on your instance → Copy "AMQP URL"
   # Example: amqps://user:pass@lemur.cloudamqp.com/vhost
   ```

4. **Configure Application**
   ```bash
   # Update your .env file:
   echo "USE_LOCAL_RABBITMQ=false" >> .env
   echo "RABBITMQ_CONNECTION_STRING=amqps://your-url-here" >> .env
   
   # Restart the application
   docker-compose restart dotnet-app
   ```

5. **Verify Connection**
   ```bash
   # Check application logs
   docker-compose logs dotnet-app | grep "RabbitMQ"
   
   # Should see: "✅ Successfully connected to RabbitMQ"
   ```

---

## Development Workflow

### Starting Development

```bash
# 1. Clone project
git clone <repository-url>
cd attempt-3.2

# 2. Copy environment template
cp .env.example .env

# 3. Start development environment
docker-compose up -d

# 4. View real-time logs
docker-compose logs -f dotnet-app
```

### Making Code Changes

The development environment supports **live code reloading**:

```bash
# Edit files in src/ directory
vim src/MqttRabbitMqBridge/Program.cs

# Changes are automatically detected and rebuilt
# Check logs: docker-compose logs -f dotnet-app
```

### Testing the Bridge

```bash
# 1. Check service status
curl http://localhost:5000/health
curl http://localhost:5000/api/status

# 2. Send test MQTT message
curl -X POST "http://localhost:5000/api/mqtt/publish" \
  -H "Content-Type: application/json" \
  -d '{
    "topic": "sensors/temp01/temperature",
    "payload": {"value": 23.5, "unit": "C"}
  }'

# 3. Send test RabbitMQ message
curl -X POST "http://localhost:5000/api/rabbitmq/publish" \
  -H "Content-Type: application/json" \
  -d '{
    "exchange": "mqtt_bridge_exchange",
    "routingKey": "test.message",
    "message": {"source": "api", "data": "test"}
  }'

# 4. View bridge statistics
curl http://localhost:5000/api/statistics
```

---

## API Endpoints

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/` | GET | Service information |
| `/health` | GET | Health check status |
| `/swagger` | GET | API documentation |
| `/api/status` | GET | Connection status |
| `/api/mqtt/publish` | POST | Publish MQTT message |
| `/api/rabbitmq/publish` | POST | Publish RabbitMQ message |

### Example API Usage

```bash
# Health Check
curl http://localhost:5000/health

# Publish to MQTT
curl -X POST http://localhost:5000/api/mqtt/publish \
  -H "Content-Type: application/json" \
  -d '{"topic":"test/message","payload":{"hello":"world"}}'

# Check Connection Status
curl http://localhost:5000/api/status
```

---

## Monitoring & Troubleshooting

### Access Points

- **Application**: http://localhost:5000
- **RabbitMQ Management**: http://localhost:15672 (guest/guest)
- **Swagger Documentation**: http://localhost:5000/swagger
- **Health Checks**: http://localhost:5000/health

### Common Issues

#### 1. RabbitMQ Connection Failed
```bash
# Check if RabbitMQ container is running
docker-compose ps rabbitmq

# View RabbitMQ logs
docker-compose logs rabbitmq

# Restart RabbitMQ service
docker-compose restart rabbitmq
```

#### 2. MQTT Connection Failed
```bash
# Check connectivity to HiveMQ
ping broker.hivemq.com

# Test with different MQTT broker
echo "MQTT_BROKER_HOST=test.mosquitto.org" >> .env
docker-compose restart dotnet-app
```

#### 3. Application Won't Start
```bash
# Check build errors
docker-compose logs dotnet-app

# Rebuild container
docker-compose build --no-cache dotnet-app
docker-compose up -d
```

#### 4. Environment Variables Not Loading
```bash
# Verify .env file exists and is readable
cat .env

# Check if variables are loaded in container
docker-compose exec dotnet-app printenv | grep MQTT
```

### Log Analysis

```bash
# View all logs
docker-compose logs

# Follow specific service logs
docker-compose logs -f dotnet-app

# Filter for errors
docker-compose logs dotnet-app | grep "ERROR\|FAIL"

# View bridge statistics in logs
docker-compose logs dotnet-app | grep "Bridge Statistics"
```

---

## Message Flow

### MQTT → RabbitMQ
1. Message received on MQTT topic (e.g., `sensors/temp01/temperature`)
2. Bridge enriches with metadata
3. Converts topic to RabbitMQ routing key (`mqtt.sensors.temp01.temperature`)
4. Publishes to configured exchange

### RabbitMQ → MQTT
1. Message received from RabbitMQ queue
2. Bridge processes and enriches
3. Publishes to MQTT with configured prefix

### Example Flow
```
📡 MQTT: sensors/temp01/temperature
    ↓ (Bridge Processing)
🐰 RabbitMQ: Exchange=mqtt_bridge_exchange, Key=mqtt.sensors.temp01.temperature
    ↓ (Optional Reverse)
📡 MQTT: processed/sensors_temp01_temperature
```

---

## Production Considerations

### Security
- ✅ Use TLS for MQTT connections
- ✅ Configure proper RabbitMQ user credentials
- ✅ Enable authentication for hosted services
- ✅ Use secrets management for credentials

### Scalability
- ✅ Configure connection pooling
- ✅ Implement message batching
- ✅ Monitor memory usage
- ✅ Set up horizontal scaling

### Reliability
- ✅ Enable persistent messages
- ✅ Configure dead letter queues
- ✅ Implement circuit breakers
- ✅ Set up monitoring and alerts

### Environment Variables for Production
```bash
# Security
MQTT_USE_TLS=true
MQTT_USERNAME=prod-client
MQTT_PASSWORD=secure-password

# Performance
MESSAGE_RETRY_COUNT=5
BATCH_SIZE=500
LOG_LEVEL=Warning

# Reliability
RABBITMQ_CONNECTION_STRING=amqps://prod-user:secure-pass@prod-instance.cloudamqp.com/prod
```

---

## Development Commands

### Docker Commands
```bash
# Start all services
docker-compose up -d

# View logs
docker-compose logs -f [service-name]

# Rebuild containers
docker-compose build [service-name]

# Stop services
docker-compose down

# Clean up volumes
docker-compose down -v
```

### .NET Commands (inside container)
```bash
# Execute in running container
docker-compose exec dotnet-app bash

# Then inside container:
dotnet build
dotnet test
dotnet run --project src/MqttRabbitMqBridge
```

---

## Support & Resources

### Official Documentation
- **RabbitMQ**: https://www.rabbitmq.com/documentation.html
- **MQTT**: http://mqtt.org/
- **MQTTnet**: https://github.com/dotnet/MQTTnet
- **CloudAMQP**: https://www.cloudamqp.com/docs/

### Community Resources
- **HiveMQ MQTT Client**: https://www.hivemq.com/mqtt/mqtt-toolbox/
- **RabbitMQ Tutorials**: https://www.rabbitmq.com/getstarted.html
- **MQTT Essentials**: https://www.hivemq.com/mqtt-essentials/

### Troubleshooting
- Check Docker logs: `docker-compose logs`
- Verify network connectivity: `ping broker.hivemq.com`
- Test RabbitMQ: http://localhost:15672
- Review configuration: `cat .env`

---

**🎉 You're all set! Happy coding with your MQTT-RabbitMQ bridge!**
