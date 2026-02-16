using System.Runtime.CompilerServices;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace DummyAgent.Core.AgentFramework;

public class LoggingMiddleware(ILogger<LoggingMiddleware> logger)
{
    public async Task<AgentResponse> AgentRunMiddleware(
        IEnumerable<ChatMessage> messages,
        AgentSession? thread,
        AgentRunOptions? options,
        AIAgent innerAgent,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Agent invoked with {MessageCount} messages", messages.Count());

        var response = await innerAgent.RunAsync(messages, thread, options, cancellationToken);

        logger.LogInformation("Agent responded with {ResponseCount} messages", response.Messages.Count);
        return response;
    }

    public async ValueTask<object?> FunctionCallMiddleware(
        AIAgent _,
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Calling function: {FunctionName}", context.Function.Name);

        var result = await next(context, cancellationToken);

        logger.LogInformation("Function {FunctionName} returned: {Result}",
            context.Function.Name, result?.ToString() ?? "null");
        return result;
    }

    public async IAsyncEnumerable<AgentResponseUpdate> AgentRunStreamingMiddleware(
        IEnumerable<ChatMessage> messages,
        AgentSession? thread,
        AgentRunOptions? options,
        AIAgent innerAgent,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        logger.LogInformation("Agent streaming invoked with {MessageCount} messages", messages.Count());

        await foreach (var update in innerAgent.RunStreamingAsync(messages, thread, options, cancellationToken))
        {
            yield return update;
        }

        logger.LogInformation("Agent streaming completed");
    }
}
