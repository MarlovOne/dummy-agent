using Microsoft.AspNetCore.Routing;
using DummyAgent.Channels.Chat;
using DummyAgent.Channels.Voice;

namespace DummyAgent.Channels;

public static class ServiceCollectionExtensions
{
    public static IEndpointRouteBuilder MapDummyAgentChannels(this IEndpointRouteBuilder app)
    {
        app.MapChatEndpoints();
        app.MapVoiceEndpoints();

        return app;
    }
}
