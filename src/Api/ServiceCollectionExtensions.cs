using DummyAgent.Core;

namespace DummyAgent.Api;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDummyAgent(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Core services (includes plugins via ToolRegistry)
        services.AddDummyAgentCore();

        // Enable multi-agent orchestration (Orchestrator, Auth, Specialized agents)
        services.AddMultiAgentOrchestration();

        return services;
    }
}
