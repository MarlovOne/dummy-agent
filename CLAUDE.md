# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build and Test Commands

```bash
# Build entire solution
dotnet build DummyAgent.sln

# Run the API
dotnet run --project src/Api/DummyAgent.Api.csproj

# Run all tests
dotnet test DummyAgent.sln

# Run unit tests only
dotnet test tests/Unit/DummyAgent.Tests.Unit.csproj

# Run integration tests only
dotnet test tests/Integration/DummyAgent.Tests.Integration.csproj

# Run a specific test by name
dotnet test --filter "FullyQualifiedName~TestMethodName"
```

## Architecture Overview

DummyAgent is a multi-channel AI agent for utility billing support, built on .NET 8 with **Microsoft Agent Framework**. It uses a multi-agent handoff workflow where specialized agents (orchestrator, auth, billing specialist) automatically route conversations between each other.

### Project Dependencies

```
DummyAgent.Api
    ├── DummyAgent.Core
    ├── DummyAgent.Channels
    └── DummyAgent.Plugins

DummyAgent.Core
    ├── DummyAgent.Domain
    └── DummyAgent.Plugins       # For ToolRegistry

DummyAgent.Channels
    └── DummyAgent.Domain

DummyAgent.Plugins
    └── DummyAgent.Domain

DummyAgent.Infrastructure
    └── DummyAgent.Domain
```

### Two Orchestration Modes

The system has two orchestration modes behind the `IOrchestrator` interface:

1. **`AgentOrchestrator`** (single-agent) — Registered by `AddDummyAgentCore()`. Uses one `AIAgent` with intent matching, auth handling in code, and `CustomerMemory` context provider.

2. **`MultiAgentOrchestrator`** (multi-agent) — Registered by `AddMultiAgentOrchestration()`, which **replaces** the single-agent orchestrator. Uses Microsoft Agent Framework handoff workflows with three `ChatClientAgent` instances that route between each other.

Both implement `IOrchestrator.ProcessAsync()` and `ProcessStreamingAsync()`.

### Multi-Agent Handoff System

The active orchestration mode. Three agents with bidirectional handoff routing:

```
Orchestrator ←→ AuthAgent ←→ SpecializedAgent
     ↕                              ↕
     └──────────────────────────────┘
```

- **Orchestrator** (`orchestrator`) — Hub agent. Handles FAQ/general questions via `SearchKnowledge` tool. Routes unauthenticated users to auth, authenticated users to specialist.
- **Auth Agent** (`auth_agent`) — Collects account number + SSN/ZIP, calls `VerifyCredentials` tool. On success, hands off to specialist.
- **Specialized Agent** (`specialized_agent`) — Has all data tools (balance, payments, usage, etc.). Serves authenticated customers.

**Key files:**
- `src/Core/MultiAgent/AgentPrompts.cs` — System prompts and agent IDs. All dialog logic lives here.
- `src/Core/MultiAgent/MultiAgentWorkflowFactory.cs` — Builds the handoff workflow graph.
- `src/Core/MultiAgent/Executors/` — Per-agent executors that inject state context and run agents.
- `src/Core/Orchestration/MultiAgentOrchestrator.cs` — Drives workflow execution, persists state and history.

**State management across handoffs:**
- `ConversationContext` in `InMemoryConversationStore` — Session metadata (auth level, account ID, `LastActiveAgentId` for resuming correct agent on next message).
- `ChatHistoryStore` — Raw conversation history replayed into each workflow execution.
- `WorkflowState` in `IWorkflowContext` — Shared state within a single workflow run (auth level, verification attempts).

**Agent routing on new messages** (`MultiAgentOrchestrator.ResolveInitialAgent`):
1. If authenticated → `specialized_agent`
2. If awaiting credentials → `auth_agent`
3. If last active was `auth_agent` → `auth_agent` (resume auth flow)
4. Default → `orchestrator`

### Core Flow (Multi-Agent)

1. **Channel** receives request → adapter transforms to `CanonicalMessage`
2. **MultiAgentOrchestrator** resolves starting agent from session state
3. **Handoff workflow** executes — agents may hand off to each other within one turn
4. **Executors** inject state context, run their `ChatClientAgent`, mask PII
5. **Response** parsed from JSON format, suggestions extracted
6. **State persisted** — last active agent, conversation history, auth context

### Channel Architecture

Channels are vertical slices under `src/Channels/`. Each has: Request DTO, Response DTO, Adapter (implements `IChannelAdapter<TReq, TRes>`), and Endpoints.

- **Chat** (`/api/chat`, `/api/chat/stream`) — Supports SSE streaming. `ChatAdapter.MapAgentName()` maps agent IDs to display names.
- **Voice** (`/api/voice`) — Non-streaming only. Uses last response from orchestrator.

### Plugin / Tool System

Plugins under `src/Plugins/` provide AI-callable tools. `ToolRegistry` aggregates all plugin methods as `AITool` instances.

In multi-agent mode, tools are selectively assigned:
- Orchestrator: only `SearchKnowledge`
- Auth Agent: only `VerifyCredentials` (from `VerifyCredentialsTool`)
- Specialized Agent: all tools from `ToolRegistry`

### Agent Response Format

All agents return structured JSON: `{"response": "...", "suggestions": ["...", "..."]}`. Both orchestrators parse this via `ParseJsonResponse()` with fallback to plain text. `JsonResponseStreamParser` extracts the `response` field incrementally during streaming.

## Extensibility

### Adding a New Plugin

1. Create class in `src/Plugins/NewFeature/NewFeaturePlugin.cs` with `[Description]`-annotated methods
2. Register as singleton in `src/Plugins/ServiceCollectionExtensions.cs`
3. Add tools in `src/Plugins/ToolRegistry.cs` via `AIFunctionFactory.Create()`
4. For multi-agent: assign tools to appropriate agent in `src/Core/ServiceCollectionExtensions.cs` (`AddMultiAgentOrchestration`)

### Adding a New Channel

1. Create vertical slice folder in `src/Channels/NewChannel/` with Request, Response, Adapter, Endpoints
2. Adapter implements `IChannelAdapter<TReq, TRes>` with `ToCanonicalMessage` and `FromCanonicalResponse`
3. Register endpoint in `src/Channels/ServiceCollectionExtensions.cs`

## Configuration

**appsettings.json** — LLM provider config:
```json
{
  "LLM": {
    "Provider": "AzureOpenAI",  // or "OpenAI" or "HuggingFace"
    "AzureOpenAI": { "Endpoint": "...", "ApiKey": "...", "DeploymentName": "gpt-4" },
    "OpenAI": { "ApiKey": "...", "Model": "gpt-4" },
    "HuggingFace": { "ApiKey": "...", "Model": "...", "Endpoint": "..." }
  },
  "VerifiedQuestions": { "Path": "config/verified-questions.json" }
}
```

## MVP Decisions

- CSR Handoff: Log and return static escalation message
- Verified Questions: JSON file at `config/verified-questions.json` (no database)
- RAGPlugin / CustomerDataPlugin / CISPlugin: Stubbed with mock data
- Authentication: In-memory `InMemoryAuthenticationService` with hardcoded test accounts
- Conversation storage: All in-memory (`InMemoryConversationStore`, `ChatHistoryStore`)
