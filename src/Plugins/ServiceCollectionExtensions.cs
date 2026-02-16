using Microsoft.Extensions.DependencyInjection;
using DummyAgent.Plugins.RAG;
using DummyAgent.Plugins.CustomerData;
using DummyAgent.Plugins.CIS;

namespace DummyAgent.Plugins;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDummyAgentPlugins(this IServiceCollection services)
    {
        // Register plugin instances (stateless singletons)
        services.AddSingleton<RAGPlugin>();
        services.AddSingleton<CustomerDataPlugin>();
        services.AddSingleton<CISPlugin>();

        return services;
    }
}
