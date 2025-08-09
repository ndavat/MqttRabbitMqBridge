# 📁 Project Folder Structure

```
📂 attempt-3.2/                           # Root project directory
│
├── 🐳 Docker & Configuration Files
│   ├── docker-compose.yml                # Multi-service Docker orchestration
│   ├── Dockerfile                        # .NET application container definition
│   ├── entrypoint.sh                     # Container initialization script
│   ├── .env                              # Environment variables (runtime config)
│   ├── .env.example                      # Environment template
│   └── appsettings.json                  # Default application settings
│
├── 📖 Documentation
│   ├── README.md                         # Complete project documentation
│   ├── RUN-INSTRUCTIONS.md              # Step-by-step startup guide
│   └── FOLDER-STRUCTURE.md              # This file
│
└── 📁 src/                               # Source code directory
    └── 📁 MqttRabbitMqBridge/            # Main application project
        │
        ├── 🚀 Program.cs                 # Application entry point & DI setup
        │
        ├── 📁 Configuration/             # Settings & configuration models
        │   └── Settings.cs               # MQTT, RabbitMQ, Bridge config classes
        │
        └── 📁 Services/                  # Business logic & service implementations
            ├── Interfaces.cs             # Service contracts & DTOs
            ├── MqttService.cs            # MQTT client service
            ├── RabbitMqService.cs        # RabbitMQ client service  
            ├── BridgeService.cs          # Message bridging logic
            ├── MqttBridgeHostedService.cs # Background service coordinator
            └── HealthChecks.cs           # Health monitoring implementations
```

## 📋 File Descriptions

### 🐳 **Docker & Infrastructure**

| File | Purpose | Key Features |
|------|---------|-------------|
| `docker-compose.yml` | Orchestrates multi-container setup | RabbitMQ + .NET app, networking, health checks |
| `Dockerfile` | Builds .NET application container | Multi-stage build, development-optimized |
| `entrypoint.sh` | Container startup automation | Auto-creates project structure, builds, runs |

### ⚙️ **Configuration**

| File | Purpose | Priority |
|------|---------|----------|
| `.env` | Runtime environment variables | **Highest** (overrides appsettings.json) |
| `appsettings.json` | Default application settings | **Fallback** (used when .env not available) |
| `.env.example` | Configuration template | **Template** (copy to .env) |

### 🚀 **Application Core**

| File | Responsibility |
|------|---------------|
| `Program.cs` | Startup, DI container, middleware pipeline, API endpoints |
| `Settings.cs` | Configuration models for MQTT, RabbitMQ, Bridge settings |

### 🔧 **Services Architecture**

| Service | Purpose | Dependencies |
|---------|---------|-------------|
| `MqttService` | MQTT broker connectivity | MQTTnet, configuration |
| `RabbitMqService` | RabbitMQ management | RabbitMQ.Client, configuration |
| `BridgeService` | Message routing logic | Both MQTT & RabbitMQ services |
| `MqttBridgeHostedService` | Service coordination | All services, lifecycle management |
| `HealthChecks` | Service monitoring | Individual services |

## 🎯 **Key Design Patterns**

### **1. Service Layer Architecture**
```
🌐 API Layer (Program.cs)
    ↓
🔧 Service Layer (Services/)
    ↓  
⚙️ Configuration Layer (Configuration/)
```

### **2. Dependency Injection**
- All services registered as singletons
- Configuration injected via `IOptions<T>`
- Proper service lifetimes managed

### **3. Background Processing**
- `MqttBridgeHostedService` coordinates all services
- Automatic startup/shutdown sequencing
- Health monitoring and recovery

### **4. Configuration Hierarchy**
```
Environment Variables (.env)     [Highest Priority]
    ↓ (overrides)
appsettings.json                [Default Fallback]
    ↓ (provides)
Strongly-typed Settings Classes [Runtime Usage]
```

## 🔄 **Service Interactions**

```mermaid
graph TB
    A[MqttBridgeHostedService] --> B[MqttService]
    A --> C[RabbitMqService]
    A --> D[BridgeService]
    
    D --> B
    D --> C
    
    E[Program.cs] --> A
    F[HealthChecks] --> B
    F --> C
    
    B --> G[broker.hivemq.com]
    C --> H[Local RabbitMQ / CloudAMQP]
```

## 📦 **Container Structure**

When running in Docker:

```
📂 /app/                          # Container working directory
├── src/MqttRabbitMqBridge/       # Source code (mounted from host)
├── appsettings.json              # App settings (mounted from host)  
├── .env                          # Environment config (mounted from host)
├── logs/                         # Application logs
├── MqttRabbitMqBridge.sln        # Auto-created solution file
└── bin/Debug/net8.0/             # Build output
```

## 🌐 **Network Architecture**

```
📊 Host System (Windows)
├── 🌍 Port 5000  → .NET Application
├── 🐰 Port 5672  → RabbitMQ AMQP  
├── 🎛️ Port 15672 → RabbitMQ Management UI
│
🐳 Docker Network: mqtt-rabbitmq-bridge
├── 📦 dotnet-app container
│   └── Internal communication to rabbitmq:5672
├── 📦 rabbitmq container  
│   └── Service name: "rabbitmq"
│
🌐 External Connections
└── 📡 MQTT: broker.hivemq.com:1883
```

## 🔧 **Development Workflow**

1. **Edit Code** → `src/MqttRabbitMqBridge/`
2. **Auto-Build** → Container detects changes
3. **Hot Reload** → Application restarts automatically
4. **Monitor** → `docker-compose logs -f dotnet-app`
5. **Test** → API endpoints at `localhost:5000`

---

**💡 This structure supports rapid development while maintaining production-ready architecture patterns!**
