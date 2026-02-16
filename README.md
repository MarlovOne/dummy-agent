# DummyAgent

A multi-channel AI agent for utility billing support, built on .NET 8 with Microsoft Agent Framework. Uses a multi-agent handoff workflow where an orchestrator, authentication agent, and billing specialist automatically route conversations between each other.

## Getting Started

```bash
dotnet build DummyAgent.sln
dotnet run --project src/Api/DummyAgent.Api.csproj
dotnet test DummyAgent.sln
```

Configure your LLM provider in `appsettings.json` under the `LLM` section (supports AzureOpenAI, OpenAI, HuggingFace).

## Folder Structure

### API
- ASP.NET Web API entrypoint with Razor Pages chat UI
- Endpoints: `/api/chat`, `/api/chat/stream`, `/api/voice`

### Channels
- Transforms requests/responses using channel-specific adapters
- Chat (with SSE streaming), Voice

### Core
- Multi-agent orchestration with Microsoft Agent Framework handoff workflows
- Three agents: Orchestrator (FAQ/routing), Auth (identity verification), Specialized (account data)
- PII filtering, intent resolution against verified question set

### Plugins
- RAG: Knowledge base search
- CustomerData: Balance, payment history, autopay
- CIS: Usage, meter readings, rate plans

### Infrastructure
- Azure clients, external service integration

### Domain
- DTOs, records, contracts shared across layers
