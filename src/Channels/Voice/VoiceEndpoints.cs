namespace DummyAgent.Channels.Voice;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using DummyAgent.Core.Orchestration;

public static class VoiceEndpoints
{
    public static IEndpointRouteBuilder MapVoiceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/voice", async (VoiceRequest request, IOrchestrator orchestrator) =>
        {
            var adapter = new VoiceAdapter();
            var canonical = adapter.ToCanonicalMessage(request);
            var response = await orchestrator.ProcessAsync(canonical);
            return Results.Ok(adapter.FromCanonicalResponse(response));
        })
        .WithName("Voice");

        return app;
    }
}
