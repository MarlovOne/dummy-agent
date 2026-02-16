# Multi-Agent Orchestrator Implementation

## Overview

This document details the implementation of a dynamic multi-agent conversation system using Microsoft Agent Framework's workflow patterns. The system coordinates three LLM-driven agents (Orchestrator, AuthAgent, SpecializedAgent) through handoff transitions with shared state management.

## Problems Addressed

### 1. Single-Agent Limitations

**Problem:** The original `AgentOrchestrator` used a single AI agent to handle all conversation types. This created several issues:

- **Prompt bloat**: One system prompt had to cover authentication, general inquiries, and specialized data access, making it unwieldy and hard to maintain
- **Context confusion**: The agent struggled to maintain appropriate behavior boundaries (e.g., not accessing customer data before authentication)
- **No separation of concerns**: Authentication logic, routing logic, and data access were all mixed in one agent

**Solution:** Split responsibilities across three specialized agents, each with focused system prompts and appropriate tool access.

### 2. Hard-Coded Conversation Logic

**Problem:** Previous attempts at multi-turn flows (like authentication) required hard-coded state machines in the orchestrator code:

```csharp
// Old approach - brittle state machine
if (context.AwaitingCredentials && !context.HasAccountNumber)
    return "Please provide your account number";
else if (context.AwaitingCredentials && !context.HasSsn)
    return "Please provide the last 4 digits of your SSN";
// ... endless edge cases
```

This approach:
- Required code changes for every conversation flow modification
- Couldn't handle natural conversation variations
- Created maintenance nightmares as edge cases multiplied

**Solution:** Let LLMs handle dialog naturally through system prompts. The `AuthAgentExecutor` doesn't contain any conversation logic - the `AuthAgent` LLM handles multi-turn credential collection conversationally based on its instructions.

### 3. Inflexible Agent Routing

**Problem:** Determining which "mode" or agent should handle a message required complex intent classification and rigid routing rules.

**Solution:** Agents route themselves using the `HandoffTool`. Each agent's system prompt includes clear guidelines for when to hand off:

```
Route to `auth_agent` when:
- User asks about THEIR account (balance, payments, usage)
- User wants to make changes (AutoPay, payment plans)
```

The LLM decides routing based on conversational context, not keyword matching.

### 4. State Management Across Agents

**Problem:** When multiple agents are involved, sharing state (authentication level, customer info, etc.) becomes complex. Each agent needs awareness of what previous agents established.

**Solution:** `IWorkflowContext` provides shared state via `WorkflowState` record:

```csharp
public record WorkflowState(
    AuthenticationLevel AuthLevel = AuthenticationLevel.None,
    string? AccountId = null,
    string? CustomerName = null,
    string? LastActiveAgentId = null,
    AuthenticationLevel RequiredAuthLevel = AuthenticationLevel.None,
    int VerificationAttempts = 0
);
```

All executors can read and update this shared state, ensuring continuity across handoffs.

### 5. Session Continuity

**Problem:** When a user returns to a conversation, the system needed to resume with the appropriate agent based on previous context.

**Solution:** `MultiAgentOrchestrator.ResolveInitialExecutorAsync()` examines session state to route incoming messages:

```csharp
// Priority 1: If user is authenticated, route to specialized agent
if (context.AuthLevel > AuthenticationLevel.None)
    return AgentPrompts.SpecializedAgentId;

// Priority 2: If awaiting credentials, continue with auth agent
if (context.AwaitingCredentials)
    return AgentPrompts.AuthAgentId;

// Default: Start with orchestrator
return AgentPrompts.OrchestratorAgentId;
```

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                    MultiAgentOrchestrator                       │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │              WorkflowState (Shared State)               │   │
│  │  AuthLevel, AccountId, CustomerName, LastActiveAgentId  │   │
│  └─────────────────────────────────────────────────────────┘   │
│                                                                 │
│  ┌──────────────┐    ┌──────────────┐    ┌──────────────┐     │
│  │ Orchestrator │◄──►│  AuthAgent   │◄──►│ Specialized  │     │
│  │   (Hub)      │    │  (Auth Flow) │    │   Agent      │     │
│  │              │    │              │    │              │     │
│  │ Tools:       │    │ Tools:       │    │ Tools:       │     │
│  │ - SearchKnow │    │ - VerifyCred │    │ - GetBalance │     │
│  │ - Handoff    │    │ - Handoff    │    │ - GetPayment │     │
│  │              │    │              │    │ - GetUsage   │     │
│  │              │    │              │    │ - Handoff    │     │
│  └──────────────┘    └──────────────┘    └──────────────┘     │
└─────────────────────────────────────────────────────────────────┘
```

### Agent Responsibilities

| Agent | Role | Tools | Hands Off To |
|-------|------|-------|--------------|
| **Orchestrator** | Hub/Router - handles general questions, FAQ, de-escalation | SearchKnowledge, RequestHandoff | AuthAgent, SpecializedAgent, CSR |
| **AuthAgent** | Authentication specialist - collects and verifies credentials | VerifyCredentials, RequestHandoff | SpecializedAgent, Orchestrator, CSR |
| **SpecializedAgent** | Data access - answers account-specific questions | All data tools, RequestHandoff | AuthAgent, Orchestrator, CSR |

---

## New Components

### Domain Layer

#### `WorkflowState.cs`
Immutable record holding shared workflow state across all agents.

```csharp
public record WorkflowState(
    AuthenticationLevel AuthLevel = AuthenticationLevel.None,
    string? AccountId = null,
    string? CustomerName = null,
    string? LastActiveAgentId = null,
    AuthenticationLevel RequiredAuthLevel = AuthenticationLevel.None,
    int VerificationAttempts = 0
);
```

### Core Layer - MultiAgent

#### `AgentPrompts.cs`
Contains all system prompts and agent IDs. Key design principle: **all dialog logic lives in prompts, not code**.

Example (AuthAgent prompt excerpt):
```
## AUTHENTICATION REQUIREMENTS

### For BASIC access (view account info):
1. Ask for 10-digit account number
2. Ask for EITHER:
   - Last 4 digits of SSN, OR
   - ZIP code on file

### For ELEVATED access (make changes):
1. Complete BASIC authentication first
2. Then ask for 4-digit account PIN
```

#### `DummyAgentAgentExecutor<T>.cs`
Base class for all executors. Provides:
- State reading/writing helpers
- Response tagging for debugging
- Common message handling patterns

#### `OrchestratorExecutor.cs`, `AuthAgentExecutor.cs`, `SpecializedAgentExecutor.cs`
Concrete executors that:
1. Read current workflow state
2. Inject state context into the agent prompt
3. Run the ChatClientAgent
4. Update workflow state with `LastActiveAgentId`

**Key insight:** Executors don't contain conversation logic - they just manage state and run agents.

#### `HandoffTool.cs`
Enables agents to request routing to another agent:

```csharp
[Description("Request a handoff to another agent.")]
public HandoffResult RequestHandoff(
    [Description("Target agent: 'orchestrator', 'auth_agent', 'specialized_agent', or 'csr'")]
    string targetAgent,
    [Description("Brief reason for the handoff")]
    string reason)
```

#### `VerifyCredentialsTool.cs`
Called by AuthAgent to verify customer credentials:

```csharp
[Description("Verify customer credentials.")]
public async Task<VerifyCredentialsResult> VerifyCredentials(
    string accountNumber,
    string? last4Ssn = null,
    string? zipCode = null,
    string? pin = null)
```

On success, updates shared workflow state with authentication level and customer info.

#### `MultiAgentWorkflowFactory.cs`
Creates workflow graphs with handoff edges between agents:

```csharp
var builder = new WorkflowBuilder(startExecutor);
builder.AddEdge(orchestratorExecutor, authAgentExecutor);
builder.AddEdge(orchestratorExecutor, specializedAgentExecutor);
builder.AddEdge(authAgentExecutor, specializedAgentExecutor);
// ... bidirectional edges for all agent pairs
return builder.Build();
```

### Core Layer - Orchestration

#### `MultiAgentOrchestrator.cs`
Implements `IOrchestrator` using the multi-agent workflow:

1. Resolves which agent should start based on session state
2. Creates workflow with appropriate starting executor
3. Executes workflow via `InProcessExecution.StreamAsync()`
4. Handles both streaming and non-streaming responses

---

## Modified Components

### API Changes (AgentThread → AgentSession)

The Microsoft.Agents.AI package renamed core types:

| Old Name | New Name |
|----------|----------|
| `AgentThread` | `AgentSession` |
| `GetNewThreadAsync()` | `GetNewSessionAsync()` |
| `ChatClientAgentThread` | `ChatClientAgentSession` |
| `storeState` (serialization) | `chatHistoryProviderState` |

**Files updated:**
- `ThreadManager.cs`
- `LoggingMiddleware.cs`
- `AgentOrchestrator.cs`
- `HandoffService.cs`
- `HandoffIntegrationTests.cs`

### DI Registration

`ServiceCollectionExtensions.cs` now includes `AddMultiAgentOrchestration()`:

```csharp
public static IServiceCollection AddMultiAgentOrchestration(this IServiceCollection services)
{
    // Register tools
    services.AddSingleton<HandoffTool>();
    services.AddSingleton<VerifyCredentialsTool>();

    // Register ChatClientAgent instances (keyed for multiple agents)
    services.AddSingleton<ChatClientAgent>(/* Orchestrator config */);
    services.AddKeyedSingleton<ChatClientAgent>("AuthAgent", /* Auth config */);
    services.AddKeyedSingleton<ChatClientAgent>("SpecializedAgent", /* Specialized config */);

    // Register executors
    services.AddSingleton<OrchestratorExecutor>();
    services.AddSingleton<AuthAgentExecutor>();
    services.AddSingleton<SpecializedAgentExecutor>();

    // Register workflow factory and orchestrator
    services.AddSingleton<MultiAgentWorkflowFactory>();
    services.AddScoped<IOrchestrator, MultiAgentOrchestrator>();

    return services;
}
```

---

## Usage

### Enabling Multi-Agent Mode

```csharp
// In Program.cs or startup
services.AddDummyAgentCore();
services.AddMultiAgentOrchestration(); // Replaces single-agent with multi-agent
```

### Conversation Flow Example

1. **User:** "What's my account balance?"
2. **Orchestrator:** Recognizes account-specific question → hands off to AuthAgent
3. **AuthAgent:** "I'd be happy to help with your balance. First, could you please provide your 10-digit account number?"
4. **User:** "1234567890"
5. **AuthAgent:** "Thank you. For security, please provide either the last 4 digits of your SSN or the ZIP code on your account."
6. **User:** "1234"
7. **AuthAgent:** Calls `VerifyCredentials(accountNumber: "1234567890", last4Ssn: "1234")` → Success
8. **AuthAgent:** "Thank you, John! I've verified your identity." → hands off to SpecializedAgent
9. **SpecializedAgent:** Calls `GetBalance()` → "Your current balance is $150.00, due February 15th."

---

## Design Decisions

| Decision | Rationale |
|----------|-----------|
| Dialog in prompts, not code | LLM handles conversational nuance; easier to tune; no edge case explosion |
| Executors only manage state | Single responsibility; simple to test; no business logic leakage |
| Tools update shared state | Authentication results flow automatically to all agents |
| Context injection | Agents receive state awareness without needing memory of previous turns |
| Bidirectional handoffs | Any agent can route to any other based on conversation needs |

---

## File Summary

### New Files

| File | Purpose |
|------|---------|
| `src/Domain/Models/WorkflowState.cs` | Shared state record |
| `src/Core/MultiAgent/AgentPrompts.cs` | System prompts for all agents |
| `src/Core/MultiAgent/Executors/DummyAgentAgentExecutor.cs` | Base executor class |
| `src/Core/MultiAgent/Executors/OrchestratorExecutor.cs` | Hub/router executor |
| `src/Core/MultiAgent/Executors/AuthAgentExecutor.cs` | Authentication executor |
| `src/Core/MultiAgent/Executors/SpecializedAgentExecutor.cs` | Data access executor |
| `src/Core/MultiAgent/Tools/HandoffTool.cs` | Agent routing tool |
| `src/Core/MultiAgent/Tools/VerifyCredentialsTool.cs` | Credential verification tool |
| `src/Core/MultiAgent/MultiAgentWorkflowFactory.cs` | Workflow graph builder |
| `src/Core/Orchestration/MultiAgentOrchestrator.cs` | IOrchestrator implementation |

### Modified Files

| File | Changes |
|------|---------|
| `src/Core/DummyAgent.Core.csproj` | Added `Microsoft.Agents.AI.Workflows` package |
| `src/Core/ServiceCollectionExtensions.cs` | Added `AddMultiAgentOrchestration()` method |
| `src/Core/AgentFramework/ThreadManager.cs` | AgentThread → AgentSession |
| `src/Core/AgentFramework/LoggingMiddleware.cs` | AgentThread → AgentSession |
| `src/Core/Orchestration/AgentOrchestrator.cs` | AgentThread → AgentSession |
| `src/Core/Orchestration/HandoffService.cs` | AgentThread → AgentSession, serialization property |
| `tests/Integration/HandoffIntegrationTests.cs` | API updates |

---

## Testing

All existing tests pass with the new implementation:

- **Unit tests:** 26/26 passed
- **Integration tests:** 3/3 passed

The multi-agent system is opt-in via `AddMultiAgentOrchestration()`, so existing single-agent behavior is preserved by default.
