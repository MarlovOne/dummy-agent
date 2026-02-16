# DummyAgent Architecture

## Project Dependencies

```mermaid
graph TD
    Api[DummyAgent.Api]
    Core[DummyAgent.Core]
    Channels[DummyAgent.Channels]
    Plugins[DummyAgent.Plugins]
    Infrastructure[DummyAgent.Infrastructure]
    Domain[DummyAgent.Domain]

    Api --> Core
    Api --> Channels
    Api --> Plugins

    Core --> Domain

    Channels --> Domain

    Plugins --> Domain

    Infrastructure --> Domain
```

### Dependency Summary

| Project | Direct Dependencies | Transitive |
|---------|---------------------|------------|
| **Domain** | None | - |
| **Infrastructure** | Domain | - |
| **Channels** | Domain | - |
| **Plugins** | Domain | - |
| **Core** | Domain | - |
| **Api** | Core, Channels, Plugins | Domain |

**Key Design Decisions:**
- Api does NOT directly reference Domain or Infrastructure - it gets Domain types transitively through Core
- Core does NOT reference Plugins - it uses `IPluginHandler` interface from Domain (plugin implementations are injected via DI)
- Plugins does NOT reference Infrastructure - plugins are self-contained
- All projects depend on Domain as the shared contract layer

## Request Flow

```mermaid
sequenceDiagram
    participant Client
    participant ChatEndpoints
    participant AgentOrchestrator
    participant IntentResolver
    participant PluginExecutor
    participant PluginHandler
    participant PiiFilter
    participant HandoffService
    participant Kernel as Semantic Kernel

    Client->>ChatEndpoints: POST /api/chat
    ChatEndpoints->>ChatEndpoints: ToCanonicalMessage()
    ChatEndpoints->>AgentOrchestrator: ProcessAsync(CanonicalMessage)
    AgentOrchestrator->>PiiFilter: Mask(input)
    AgentOrchestrator->>IntentResolver: Resolve(text)

    alt No Match
        IntentResolver-->>AgentOrchestrator: IntentResult(null)
        AgentOrchestrator->>HandoffService: CreateHandoff()
        HandoffService-->>AgentOrchestrator: CanonicalResponse
    else Match Found
        IntentResolver-->>AgentOrchestrator: IntentResult(VerifiedQuestion)
        AgentOrchestrator->>PluginExecutor: ExecuteAsync(question, context)
        PluginExecutor->>PluginHandler: ExecuteAsync(context)
        PluginHandler->>Kernel: InvokeAsync()
        Kernel-->>PluginHandler: result
        PluginHandler-->>PluginExecutor: data
        PluginExecutor-->>AgentOrchestrator: PluginExecutionResult
        AgentOrchestrator->>Kernel: InvokePromptAsync()
        Kernel-->>AgentOrchestrator: response
    end

    AgentOrchestrator->>PiiFilter: Mask(response)
    AgentOrchestrator-->>ChatEndpoints: CanonicalResponse
    ChatEndpoints->>ChatEndpoints: FromCanonicalResponse()
    ChatEndpoints-->>Client: ChatResponse
```

## Data Structures

**Namespace Organization:**
- `DummyAgent.Domain.Interfaces` - Service contracts (IAgentOrchestrator, IPluginHandler, etc.)
- `DummyAgent.Domain.Models` - DTOs and records (CanonicalMessage, IntentResult, etc.)

```mermaid
classDiagram
    class CanonicalMessage {
        +string Text
        +string Channel
        +string SessionId
        +Dictionary Metadata
    }

    class CanonicalResponse {
        +string Text
        +List~string~ Suggestions
    }

    class ConversationContext {
        +string SessionId
        +string BillerId
        +string AccountId
        +bool IsAuthenticated
        +List~ChatTurn~ History
    }

    class VerifiedQuestion {
        +string Id
        +string Description
        +List~string~ Patterns
        +List~string~ RequiredPlugins
        +bool RequiresAuth
        +string FallbackMessage
    }

    class IntentResult {
        +VerifiedQuestion MatchedQuestion
        +bool IsMatch
        +double Confidence
    }

    class PluginExecutionResult {
        +bool Success
        +Dictionary Data
        +string ErrorMessage
    }

    class HandoffPacket {
        +string ConversationId
        +string CustomerId
        +string AccountNumber
        +string Intent
        +string Sentiment
        +string MatchedQuestion
        +string CustomerContext
        +string EscalationReason
    }

    class EscalationReason {
        <<enumeration>>
        NoIntentMatch
        PluginFailure
        AuthenticationRequired
        CustomerRequest
        SentimentDetected
    }

    CanonicalMessage --> ConversationContext : stored in
    IntentResult --> VerifiedQuestion : contains
    AgentOrchestrator --> CanonicalMessage : receives
    AgentOrchestrator --> CanonicalResponse : returns
    AgentOrchestrator --> IntentResult : uses
    AgentOrchestrator --> PluginExecutionResult : uses
    HandoffService --> HandoffPacket : creates
```

## Plugin Architecture

```mermaid
graph LR
    subgraph Plugins Project
        subgraph RAG
            RAGPlugin[RAGPlugin.cs]
            RAGHandler[RAGPluginHandler.cs]
        end
        subgraph CustomerData
            CDPlugin[CustomerDataPlugin.cs]
            CDHandler[CustomerDataPluginHandler.cs]
        end
        subgraph CIS
            CISPlugin[CISPlugin.cs]
            CISHandler[CISPluginHandler.cs]
        end
        Registration[ServiceCollectionExtensions.cs]
    end

    PluginExecutor --> RAGHandler
    PluginExecutor --> CDHandler
    PluginExecutor --> CISHandler

    RAGHandler --> RAGPlugin
    CDHandler --> CDPlugin
    CISHandler --> CISPlugin

    Registration --> RAGHandler
    Registration --> CDHandler
    Registration --> CISHandler
```

## Channel Architecture

```mermaid
graph LR
    subgraph Channels Project
        subgraph Chat
            ChatReq[ChatRequest.cs]
            ChatRes[ChatResponse.cs]
            ChatAdapter[ChatAdapter.cs]
            ChatEndpoints[ChatEndpoints.cs]
        end
        subgraph Voice
            VoiceReq[VoiceRequest.cs]
            VoiceRes[VoiceResponse.cs]
            VoiceAdapter[VoiceAdapter.cs]
            VoiceEndpoints[VoiceEndpoints.cs]
        end
        ChRegistration[ServiceCollectionExtensions.cs]
    end

    Client --> ChatEndpoints
    Client --> VoiceEndpoints

    ChatEndpoints --> ChatAdapter
    VoiceEndpoints --> VoiceAdapter

    ChatAdapter --> IAgentOrchestrator
    VoiceAdapter --> IAgentOrchestrator

    ChRegistration --> ChatEndpoints
    ChRegistration --> VoiceEndpoints
```
