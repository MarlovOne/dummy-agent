#!/bin/bash
# DummyAgent Project Setup Script
# Short folder names, full namespace project names

set -e

echo "🚀 Setting up DummyAgent project..."

# Create solution
dotnet new sln -n DummyAgent

# =============================================================================
# CREATE PROJECTS
# =============================================================================

# Domain - Shared types, interfaces (no dependencies)
dotnet new classlib -n DummyAgent.Domain -o src/Domain
rm src/Domain/Class1.cs

# Infrastructure - Azure clients, telemetry, config
dotnet new classlib -n DummyAgent.Infrastructure -o src/Infrastructure
rm src/Infrastructure/Class1.cs

# Plugins - Data providers (RAG, CustomerData, CIS)
dotnet new classlib -n DummyAgent.Plugins -o src/Plugins
rm src/Plugins/Class1.cs

# Channels - Channel adapters (Chat, Voice, SMS)
dotnet new classlib -n DummyAgent.Channels -o src/Channels
rm src/Channels/Class1.cs

# Core - Agent loop, intent resolution, memory
dotnet new classlib -n DummyAgent.Core -o src/Core
rm src/Core/Class1.cs

# API - Web API entry point
dotnet new webapi -n DummyAgent.Api -o src/Api --no-openapi

# Tests
dotnet new xunit -n DummyAgent.Tests.Unit -o tests/Unit
dotnet new xunit -n DummyAgent.Tests.Integration -o tests/Integration

# =============================================================================
# ADD TO SOLUTION
# =============================================================================

dotnet sln add src/**/*.csproj
dotnet sln add tests/**/*.csproj

# =============================================================================
# PROJECT REFERENCES (Dependency Graph)
# =============================================================================

# Infrastructure → Domain
dotnet add src/Infrastructure reference src/Domain

# Plugins → Domain, Infrastructure
dotnet add src/Plugins reference src/Domain
dotnet add src/Plugins reference src/Infrastructure

# Channels → Domain
dotnet add src/Channels reference src/Domain

# Core → Domain, Plugins, Infrastructure
dotnet add src/Core reference src/Domain
dotnet add src/Core reference src/Plugins
dotnet add src/Core reference src/Infrastructure

# Api → All
dotnet add src/Api reference src/Domain
dotnet add src/Api reference src/Core
dotnet add src/Api reference src/Plugins
dotnet add src/Api reference src/Channels
dotnet add src/Api reference src/Infrastructure

# Tests
dotnet add tests/Unit reference src/Domain
dotnet add tests/Unit reference src/Core
dotnet add tests/Unit reference src/Plugins
dotnet add tests/Integration reference src/Api

# =============================================================================
# FOLDER STRUCTURE
# =============================================================================

# Domain (shared types)
mkdir -p src/Domain/Messages
mkdir -p src/Domain/Questions
mkdir -p src/Domain/Plugins
mkdir -p src/Domain/Handoff

# Infrastructure
mkdir -p src/Infrastructure/Azure
mkdir -p src/Infrastructure/Telemetry
mkdir -p src/Infrastructure/Configuration

# Plugins
mkdir -p src/Plugins/Base
mkdir -p src/Plugins/Rag
mkdir -p src/Plugins/CustomerData
mkdir -p src/Plugins/Cis

# Channels
mkdir -p src/Channels/Base
mkdir -p src/Channels/Chat
mkdir -p src/Channels/Voice
mkdir -p src/Channels/Sms

# Core
mkdir -p src/Core/Agent
mkdir -p src/Core/Intent
mkdir -p src/Core/Memory
mkdir -p src/Core/Services

# Api
mkdir -p src/Api/Controllers

# Config and docs
mkdir -p config
mkdir -p docs

# =============================================================================
# DONE
# =============================================================================

echo ""
echo "✅ Project structure created!"
echo ""
echo "📁 Projects:"
find src -name "*.csproj" -exec sh -c 'echo "   $(dirname {})/ → $(basename {})"' \;
echo ""
echo "🔗 Dependency graph:"
echo ""
echo "   Domain          (no dependencies)"
echo "      ↑"
echo "   Infrastructure"
echo "      ↑"
echo "   Plugins    Channels"
echo "      ↑          ↑"
echo "      └── Core ──┘"
echo "           ↑"
echo "          Api"
echo ""

dotnet build

echo "✅ Setup complete!"
echo ""
echo "Run:  dotnet run --project src/Api"