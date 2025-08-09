#!/bin/bash
set -e

echo "🚀 Starting MQTT-RabbitMQ Bridge Development Environment"
echo "================================================"

# Function to check if file exists
file_exists() {
    [ -f "$1" ]
}

# Function to check if solution contains project
solution_contains_project() {
    local sln_file="$1"
    local csproj_file="$2"
    
    if file_exists "$sln_file"; then
        dotnet sln "$sln_file" list | grep -q "$(basename "$csproj_file")"
    else
        return 1
    fi
}

# Navigate to app directory
cd /app

echo "📁 Checking project structure..."

# Check if solution file exists, create if not
SLN_FILE=$(find . -maxdepth 1 -name "*.sln" | head -1)
if [ -z "$SLN_FILE" ]; then
    echo "❌ No .sln file found. Creating MqttRabbitMqBridge.sln..."
    dotnet new sln --name MqttRabbitMqBridge
    SLN_FILE="MqttRabbitMqBridge.sln"
    echo "✅ Created solution file: $SLN_FILE"
else
    echo "✅ Found solution file: $SLN_FILE"
fi

# Check if project file exists, create if not
CSPROJ_FILE="./src/MqttRabbitMqBridge/MqttRabbitMqBridge.csproj"
if [ ! -f "$CSPROJ_FILE" ]; then
    echo "❌ Project file not found. Creating project structure..."
    
    # Create directory structure
    mkdir -p ./src/MqttRabbitMqBridge
    
    # Create project file
    dotnet new webapi --output ./src/MqttRabbitMqBridge --name MqttRabbitMqBridge --framework net8.0
    
    # Add required packages
    dotnet add "$CSPROJ_FILE" package MQTTnet --version 4.3.4.1084
    dotnet add "$CSPROJ_FILE" package MQTTnet.Extensions.ManagedClient --version 4.3.4.1084
    dotnet add "$CSPROJ_FILE" package RabbitMQ.Client --version 6.8.1
    dotnet add "$CSPROJ_FILE" package DotNetEnv --version 3.0.0
    dotnet add "$CSPROJ_FILE" package Serilog.Extensions.Hosting --version 8.0.0
    dotnet add "$CSPROJ_FILE" package Serilog.Sinks.Console --version 5.0.1
    dotnet add "$CSPROJ_FILE" package Serilog.Sinks.File --version 5.0.0
    
    echo "✅ Created project: $CSPROJ_FILE"
else
    echo "✅ Found project file: $CSPROJ_FILE"
fi

# Check if project is added to solution
if ! solution_contains_project "$SLN_FILE" "$CSPROJ_FILE"; then
    echo "❌ Project not linked to solution. Adding..."
    dotnet sln "$SLN_FILE" add "$CSPROJ_FILE"
    echo "✅ Added project to solution"
else
    echo "✅ Project is already linked to solution"
fi

# Check if .env file exists and load it for configuration info
if [ -f ".env" ]; then
    echo "📄 Found .env file - configuration will be loaded from environment"
    # Don't source it here as it might contain special characters
    # The .NET app will handle loading it
else
    echo "📄 No .env file found - using appsettings.json defaults"
fi

echo ""
echo "🔧 Restoring NuGet packages..."
dotnet restore "$SLN_FILE" --verbosity quiet --ignore-failed-sources || {
    echo "⚠️  Some package sources failed, but continuing with available packages..."
}

echo ""
echo "🔨 Building the solution..."
dotnet build "$SLN_FILE" --no-restore --verbosity quiet

if [ $? -eq 0 ]; then
    echo "✅ Build successful!"
else
    echo "❌ Build failed! Check the code for errors."
    exit 1
fi

echo ""
echo "🌐 Configuration Summary:"
echo "  - MQTT Broker: ${MQTT_BROKER_HOST:-broker.hivemq.com}:${MQTT_BROKER_PORT:-1883}"
echo "  - RabbitMQ Mode: ${USE_LOCAL_RABBITMQ:-true}"
if [ "${USE_LOCAL_RABBITMQ:-true}" = "true" ]; then
    echo "  - RabbitMQ Host: ${RABBITMQ_HOST:-rabbitmq}:${RABBITMQ_PORT:-5672}"
    echo "  - RabbitMQ Management UI: http://localhost:15672"
else
    echo "  - RabbitMQ: Using hosted connection string"
fi

echo ""
echo "🚀 Starting the application..."
echo "================================================"

# Execute the command passed to the container
exec "$@"
