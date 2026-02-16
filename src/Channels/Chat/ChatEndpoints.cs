namespace DummyAgent.Channels.Chat;

using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using DummyAgent.Core.Orchestration;

public static class ChatEndpoints
{
    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/chat", async (ChatRequest request, IOrchestrator orchestrator) =>
        {
            var adapter = new ChatAdapter();
            var canonical = adapter.ToCanonicalMessage(request);
            var response = await orchestrator.ProcessAsync(canonical);
            return Results.Ok(adapter.FromCanonicalResponse(response));
        })
        .WithName("Chat");

        app.MapPost("/api/chat/stream", async (ChatRequest request, IOrchestrator orchestrator, HttpContext context) =>
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-cache";
            context.Response.Headers.Connection = "keep-alive";

            var adapter = new ChatAdapter();
            var canonical = adapter.ToCanonicalMessage(request);

            await foreach (var update in orchestrator.ProcessStreamingAsync(canonical, context.RequestAborted))
            {
                if (update.IsDone)
                {
                    await context.Response.WriteAsync($"data: {JsonSerializer.Serialize(new { done = true, suggestions = update.Suggestions })}\n\n");
                }
                else if (update.Text is not null)
                {
                    var agentName = update.AgentId is not null ? ChatAdapter.MapAgentName(update.AgentId) : null;
                    await context.Response.WriteAsync($"data: {JsonSerializer.Serialize(new { text = update.Text, agentName })}\n\n");
                }
                await context.Response.Body.FlushAsync();
            }
        })
        .WithName("ChatStream");

        return app;
    }
}
