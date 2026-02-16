# Microsoft Agent Framework - Additional Features

This document outlines Agent Framework features that DummyAgent could leverage beyond current usage.

## Current Implementation

| Feature | Status | Location |
|---------|--------|----------|
| `AIAgent` with `.AsAIAgent()` | ✅ Using | `src/Core/AgentFramework/ChatClientFactory.cs` |
| `AgentThread` for conversation history | ✅ Using | `src/Core/AgentFramework/ThreadManager.cs` |
| Function tools with `AIFunctionFactory.Create()` | ✅ Using | `src/Plugins/ToolRegistry.cs` |
| Agent Run Middleware | ✅ Using | `src/Core/AgentFramework/LoggingMiddleware.cs` |
| Function Call Middleware | ✅ Using | `src/Core/AgentFramework/LoggingMiddleware.cs` |

---

## 1. Streaming Responses

**Current:** `agent.RunAsync()` waits for the complete response before returning.

**Opportunity:** Use `RunStreamingAsync()` for incremental response delivery, improving perceived latency on chat and voice channels.

### Implementation

```csharp
// In AgentOrchestrator or a new streaming endpoint
public async IAsyncEnumerable<string> ProcessStreamingAsync(
    CanonicalMessage message,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    var thread = threadManager.Get(message.SessionId)
        ?? await agent.GetNewThreadAsync();

    await foreach (var update in agent.RunStreamingAsync(message.Text, thread, cancellationToken: cancellationToken))
    {
        if (!string.IsNullOrEmpty(update.Text))
        {
            yield return update.Text;
        }
    }
}
```

### Channel Integration

```csharp
// ChatEndpoints.cs - SSE streaming endpoint
app.MapGet("/api/chat/stream", async (
    [FromQuery] string sessionId,
    [FromQuery] string message,
    AgentOrchestrator orchestrator,
    HttpContext context) =>
{
    context.Response.ContentType = "text/event-stream";

    await foreach (var chunk in orchestrator.ProcessStreamingAsync(
        new CanonicalMessage(sessionId, message, "chat")))
    {
        await context.Response.WriteAsync($"data: {chunk}\n\n");
        await context.Response.Body.FlushAsync();
    }
});
```

---

## 2. Context Providers (Memory)

**Current:** Customer context is manually injected into prompts in `AgentOrchestrator`.

**Opportunity:** Use `IContextProvider` to automatically inject and extract context, separating concerns and enabling memory patterns.

### Implementation

```csharp
// src/Core/AgentFramework/CustomerContextProvider.cs
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

public class CustomerContextProvider(
    InMemoryConversationStore conversationStore) : IContextProvider
{
    public Task<Context> InvokingAsync(
        IEnumerable<ChatMessage> messages,
        AgentThread? thread,
        AgentRunOptions? options,
        CancellationToken cancellationToken)
    {
        // Extract session ID from thread or options
        var sessionId = ExtractSessionId(thread);
        if (sessionId is null)
            return Task.FromResult(Context.Empty);

        var context = conversationStore.GetOrCreate(sessionId);

        var instructions = new StringBuilder();

        if (context.IsAuthenticated)
        {
            instructions.AppendLine($"Customer is authenticated.");
            if (context.AccountId is not null)
                instructions.AppendLine($"Account ID: {context.AccountId}");
        }

        if (context.BillerId is not null)
            instructions.AppendLine($"Biller: {context.BillerId}");

        return Task.FromResult(new Context(instructions: instructions.ToString()));
    }

    public Task InvokedAsync(
        IEnumerable<ChatMessage> requestMessages,
        IEnumerable<ChatMessage> responseMessages,
        AgentThread? thread,
        AgentRunOptions? options,
        CancellationToken cancellationToken)
    {
        // Extract preferences or facts from conversation for future use
        // Example: detect language preference, save to context
        return Task.CompletedTask;
    }
}
```

### Registration

```csharp
// In ChatClientFactory.CreateAgent()
var contextProviders = new List<IContextProvider> { customerContextProvider };

return chatClient.AsAIAgent(
    instructions: instructions,
    tools: tools.ToList(),
    contextProviders: contextProviders);
```

---

## 3. Workflow Orchestrations

**Current:** Single agent handles all queries. `HandoffService` manually escalates to CSR.

**Opportunity:** Use built-in workflow patterns for multi-agent coordination.

### Available Patterns

| Pattern | Topology | Use Case |
|---------|----------|----------|
| **Concurrent** | Broadcast | Query multiple data sources in parallel |
| **Sequential** | Pipeline | RAG → Validate → Respond chain |
| **Handoff** | Mesh | Triage → Specialist → CSR routing |
| **Group Chat** | Star | Collaborative review/refinement |

### Handoff Workflow Example

Replace custom `HandoffService` with a structured handoff workflow:

```csharp
// src/Core/Orchestration/AgentWorkflow.cs
using Microsoft.Agents.AI.Workflows;

public class AgentWorkflowFactory(
    IChatClient chatClient,
    ToolRegistry toolRegistry)
{
    public HandoffWorkflow CreateHandoffWorkflow()
    {
        // Triage agent - determines routing
        var triageAgent = chatClient.AsAIAgent(
            instructions: """
                You are a triage agent. Analyze the customer question and decide:
                - billing: payment, balance, autopay questions
                - technical: usage, meter, rate plan questions
                - csr: complaints, complex issues, or anything you can't handle

                Use the handoff tool to route to the appropriate agent.
                """);

        // Billing specialist
        var billingAgent = chatClient.AsAIAgent(
            instructions: "You handle billing inquiries: payments, balances, autopay.",
            tools: toolRegistry.GetBillingTools());

        // Technical specialist
        var technicalAgent = chatClient.AsAIAgent(
            instructions: "You handle technical inquiries: usage, meters, rate plans.",
            tools: toolRegistry.GetTechnicalTools());

        // CSR escalation (terminal)
        var csrAgent = chatClient.AsAIAgent(
            instructions: """
                Apologize that you cannot fully resolve the issue.
                Collect relevant information and prepare handoff to human representative.
                """);

        return new HandoffBuilder()
            .WithParticipants([triageAgent, billingAgent, technicalAgent, csrAgent])
            .WithStartAgent(triageAgent)
            .AddHandoff(triageAgent, [billingAgent, technicalAgent, csrAgent])
            .AddHandoff(billingAgent, [triageAgent, csrAgent])
            .AddHandoff(technicalAgent, [triageAgent, csrAgent])
            .Build();
    }
}
```

### Sequential Workflow Example

For multi-step processing with validation:

```csharp
public SequentialWorkflow CreateReviewChain()
{
    var ragAgent = chatClient.AsAIAgent(
        instructions: "Search knowledge base and provide relevant information.",
        tools: [toolRegistry.GetRAGTool()]);

    var validatorAgent = chatClient.AsAIAgent(
        instructions: """
            Review the response for accuracy and compliance.
            Ensure no PII is exposed and response matches verified questions.
            """);

    var formatterAgent = chatClient.AsAIAgent(
        instructions: "Format the response appropriately for the customer channel.");

    return new SequentialBuilder()
        .WithParticipants([ragAgent, validatorAgent, formatterAgent])
        .Build();
}
```

---

## 4. MCP Integration

**Current:** All tools are implemented as C# plugins.

**Opportunity:** Connect to external MCP servers for additional capabilities without writing new plugins.

### Implementation

```csharp
// src/Core/AgentFramework/McpToolProvider.cs
using Microsoft.Agents.AI.MCP;

public class McpToolProvider : IAsyncDisposable
{
    private readonly List<IMcpClient> _clients = [];

    public async Task<IEnumerable<AITool>> GetToolsAsync()
    {
        var tools = new List<AITool>();

        // Connect to CRM MCP server
        var crmClient = await McpClientFactory.CreateAsync(
            new StdioClientTransport(new()
            {
                Name = "CustomerCRM",
                Command = "npx",
                Arguments = ["-y", "@your-org/crm-mcp-server"]
            }));
        _clients.Add(crmClient);
        tools.AddRange((await crmClient.ListToolsAsync()).Cast<AITool>());

        // Connect to billing system MCP server
        var billingClient = await McpClientFactory.CreateAsync(
            new HttpClientTransport(new()
            {
                Name = "BillingSystem",
                Endpoint = new Uri("https://billing-mcp.internal/sse")
            }));
        _clients.Add(billingClient);
        tools.AddRange((await billingClient.ListToolsAsync()).Cast<AITool>());

        return tools;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            if (client is IAsyncDisposable disposable)
                await disposable.DisposeAsync();
        }
    }
}
```

### Configuration-Driven MCP

```json
// appsettings.json
{
  "MCP": {
    "Servers": [
      {
        "Name": "CustomerCRM",
        "Transport": "stdio",
        "Command": "npx",
        "Arguments": ["-y", "@your-org/crm-mcp-server"]
      },
      {
        "Name": "BillingSystem",
        "Transport": "http",
        "Endpoint": "https://billing-mcp.internal/sse"
      }
    ]
  }
}
```

---

## 5. Agent Run Options

**Current:** Default model parameters used for all requests.

**Opportunity:** Configure temperature, max tokens, and other parameters per request type.

### Implementation

```csharp
// src/Core/AgentFramework/AgentOptionsFactory.cs
public class AgentOptionsFactory
{
    public ChatClientAgentRunOptions CreateOptions(VerifiedQuestion? question)
    {
        var chatOptions = new ChatOptions();

        // Factual questions need lower temperature
        if (question?.Id?.Contains("balance") == true ||
            question?.Id?.Contains("usage") == true)
        {
            chatOptions.Temperature = 0.1f;
            chatOptions.MaxOutputTokens = 300;
        }
        // Conversational responses can be more creative
        else if (question is null)
        {
            chatOptions.Temperature = 0.7f;
            chatOptions.MaxOutputTokens = 500;
        }
        // Default for verified questions
        else
        {
            chatOptions.Temperature = 0.3f;
            chatOptions.MaxOutputTokens = 400;
        }

        return new ChatClientAgentRunOptions(chatOptions);
    }
}
```

### Usage in Orchestrator

```csharp
// In AgentOrchestrator.ProcessAsync()
var options = agentOptionsFactory.CreateOptions(question);
var result = await agent.RunAsync(agentInput, thread, options);
```

---

## 6. Chat Client Middleware

**Current:** Middleware applied at agent level only.

**Opportunity:** Add middleware at the chat client level for cross-cutting concerns like telemetry, caching, and rate limiting.

### Implementation

```csharp
// src/Core/AgentFramework/ChatClientFactory.cs
private static AIAgent CreateAzureOpenAIAgent(
    AzureOpenAIOptions options,
    string instructions,
    IEnumerable<AITool> tools)
{
    var client = new AzureOpenAIClient(
        new Uri(options.Endpoint!),
        new ApiKeyCredential(options.ApiKey!));

    var chatClient = client.GetChatClient(options.DeploymentName)
        .AsIChatClient();

    // Add chat client middleware pipeline
    var enhancedClient = new ChatClientBuilder(chatClient)
        .UseLogging()                    // Built-in logging
        .UseOpenTelemetry()              // Distributed tracing
        .Use(new ResponseCachingMiddleware())  // Custom caching
        .Use(new RateLimitingMiddleware())     // Rate limiting
        .Build();

    return enhancedClient.AsAIAgent(
        instructions: instructions,
        tools: tools.ToList());
}
```

### Custom Middleware Example

```csharp
// src/Core/AgentFramework/ResponseCachingMiddleware.cs
public class ResponseCachingMiddleware : IChatClientMiddleware
{
    private readonly IMemoryCache _cache;

    public async Task<ChatResponse> InvokeAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options,
        IChatClient innerClient,
        CancellationToken cancellationToken)
    {
        // Generate cache key from messages
        var cacheKey = GenerateCacheKey(messages);

        if (_cache.TryGetValue(cacheKey, out ChatResponse? cached))
            return cached!;

        var response = await innerClient.GetResponseAsync(messages, options, cancellationToken);

        // Cache for 5 minutes
        _cache.Set(cacheKey, response, TimeSpan.FromMinutes(5));

        return response;
    }
}
```

---

## Implementation Priority

| Priority | Feature | Effort | Impact |
|----------|---------|--------|--------|
| 🔴 High | Streaming Responses | Low | Better UX, reduced perceived latency |
| 🔴 High | Agent Run Options | Low | Better response quality per question type |
| 🟡 Medium | Context Providers | Medium | Cleaner architecture, memory patterns |
| 🟡 Medium | Chat Client Middleware | Medium | Observability, caching, rate limiting |
| 🟢 Low | Handoff Workflow | High | Replace custom HandoffService |
| 🟢 Low | MCP Integration | Medium | Extensibility without code changes |

---

## References

- [Microsoft Agent Framework Documentation](https://learn.microsoft.com/en-us/agent-framework/)
- [Running Agents Guide](https://learn.microsoft.com/en-us/agent-framework/user-guide/agents/running-agents)
- [GitHub Repository](https://github.com/microsoft/agent-framework)
