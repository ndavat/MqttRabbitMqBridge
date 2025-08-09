# Step-by-Step Run Instructions

## Prerequisites

Before running the MQTT-RabbitMQ Bridge, ensure you have:

- ✅ **Docker Desktop** installed and running
- ✅ **Git** (if cloning from repository)
- ✅ **Windows PowerShell** or **Command Prompt**

---

## Option 1: Local RabbitMQ Development (Recommended for Testing)

### Step 1: Prepare the Environment

```powershell
# Navigate to project directory
cd E:\code\azure-func\attempt-3.2

# Verify files are present
dir
# Should see: docker-compose.yml, Dockerfile, .env, etc.
```

### Step 2: Start the Development Environment

```powershell
# Start all services (RabbitMQ + .NET App)
docker-compose up -d

# Verify services are running
docker-compose ps
```

**Expected Output:**
```
NAME                        COMMAND                  SERVICE       STATUS
dev-rabbitmq               "docker-entrypoint.s…"   rabbitmq      Up
mqtt-rabbitmq-bridge-app   "/usr/local/bin/entr…"   dotnet-app    Up
```

### Step 3: Monitor Application Startup

```powershell
# Follow application logs
docker-compose logs -f dotnet-app
```

**Look for these success messages:**
- 🚀 Starting MQTT-RabbitMQ Bridge Development Environment
- ✅ Created solution file / Found solution file
- ✅ Build successful!
- 🌐 Configuration Summary
- 📡 MQTT Broker: broker.hivemq.com:1883
- 🐰 RabbitMQ Host: rabbitmq:5672
- 🚀 Starting the application...

### Step 4: Verify Services

```powershell
# Test health endpoint
curl http://localhost:5000/health

# Check connection status
curl http://localhost:5000/api/status

# Access RabbitMQ Management UI
# Open browser: http://localhost:15672
# Login: guest / guest
```

### Step 5: Test the Bridge

```powershell
# Send test MQTT message
curl -X POST "http://localhost:5000/api/mqtt/publish" `
  -H "Content-Type: application/json" `
  -d '{"topic":"test/temperature","payload":{"value":25.5,"sensor":"test01"}}'

# Expected Response: {"success":true,"message":"Published to MQTT topic: test/temperature"}
```

---

## Option 2: Hosted RabbitMQ (CloudAMQP)

### Step 1: Setup CloudAMQP Account

1. **Visit CloudAMQP**: https://www.cloudamqp.com/
2. **Sign up for free** (no credit card required)
3. **Create a new instance**:
   - Plan: "Little Lemur (Free)"
   - Name: `mqtt-bridge-dev`
   - Region: Choose closest to you
4. **Copy the AMQP URL** from instance details

### Step 2: Configure for Hosted RabbitMQ

```powershell
# Update .env file
echo "USE_LOCAL_RABBITMQ=false" >> .env
echo "RABBITMQ_CONNECTION_STRING=amqps://your-url-from-cloudamqp" >> .env

# Verify configuration
type .env
```

### Step 3: Start Application Only

```powershell
# Start only the .NET application (skip local RabbitMQ)
docker-compose up -d dotnet-app

# Monitor logs
docker-compose logs -f dotnet-app
```

**Look for:**
- 🐰 Connecting to hosted RabbitMQ
- ✅ Successfully connected to RabbitMQ

---

## Common Startup Issues & Solutions

### Issue 1: Docker Not Running
**Error:** `error during connect: Get "http://%2F%2F.%2Fpipe%2Fdocker_engine/v1.24/containers/json"`

**Solution:**
```powershell
# Start Docker Desktop
# Wait for "Docker Desktop is running" notification
# Then retry: docker-compose up -d
```

### Issue 2: Port Already in Use
**Error:** `bind: address already in use`

**Solution:**
```powershell
# Check what's using the port
netstat -ano | findstr :5000
netstat -ano | findstr :5672

# Stop conflicting services or change ports in docker-compose.yml
```

### Issue 3: RabbitMQ Container Won't Start
**Error:** `rabbitmq container unhealthy`

**Solution:**
```powershell
# Check RabbitMQ logs
docker-compose logs rabbitmq

# Restart with clean slate
docker-compose down -v
docker-compose up -d
```

### Issue 4: .NET Build Fails
**Error:** `Build FAILED`

**Solution:**
```powershell
# View detailed build logs
docker-compose logs dotnet-app

# Rebuild container
docker-compose build --no-cache dotnet-app
docker-compose up -d
```

### Issue 5: Can't Connect to HiveMQ
**Error:** `MQTT client disconnected`

**Solution:**
```powershell
# Test connectivity
ping broker.hivemq.com

# Try alternative broker
echo "MQTT_BROKER_HOST=test.mosquitto.org" >> .env
docker-compose restart dotnet-app
```

---

## Verification Checklist

### ✅ Services Running
```powershell
docker-compose ps
# All services should show "Up" status
```

### ✅ Application Health
```powershell
curl http://localhost:5000/health
# Should return: {"status":"Healthy"}
```

### ✅ MQTT Connection
```powershell
curl http://localhost:5000/api/status
# Should show: "mqttConnected": true
```

### ✅ RabbitMQ Connection
```powershell
curl http://localhost:5000/api/status
# Should show: "rabbitMqConnected": true
```

### ✅ Message Publishing
```powershell
curl -X POST http://localhost:5000/api/mqtt/publish `
  -H "Content-Type: application/json" `
  -d '{"topic":"test","payload":"hello"}'
# Should return success message
```

---

## Development Workflow

### Making Code Changes
1. Edit files in `src/MqttRabbitMqBridge/`
2. Changes are automatically detected and rebuilt
3. Monitor logs: `docker-compose logs -f dotnet-app`

### Viewing Logs
```powershell
# All services
docker-compose logs

# Specific service
docker-compose logs -f dotnet-app
docker-compose logs -f rabbitmq

# Follow new logs only
docker-compose logs -f --tail=100 dotnet-app
```

### Stopping Services
```powershell
# Stop all services
docker-compose down

# Stop and remove volumes (clean slate)
docker-compose down -v

# Stop specific service
docker-compose stop dotnet-app
```

---

## Access Points Summary

Once running, access these URLs:

| Service | URL | Credentials |
|---------|-----|-------------|
| **Main Application** | http://localhost:5000 | None |
| **Health Check** | http://localhost:5000/health | None |
| **API Status** | http://localhost:5000/api/status | None |
| **Swagger Docs** | http://localhost:5000/swagger | None |
| **RabbitMQ Management** | http://localhost:15672 | guest/guest |

---

## Next Steps

1. ✅ **Verify everything is running** using the checklist above
2. 🧪 **Test message publishing** using the curl commands
3. 📊 **Monitor logs** for message bridging activity
4. 🛠️ **Make code changes** and observe live reloading
5. 📈 **Scale up** by adding more MQTT topics or RabbitMQ queues

---

**🎉 Congratulations! Your MQTT-RabbitMQ Bridge is now running!**

For detailed documentation, see [README.md](./README.md)
