using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Logging;

namespace DummyAgent.Core.MultiAgent;

/// <summary>
/// Factory for creating the multi-agent handoff workflow.
/// Builds the handoff graph dynamically from each agent's HandoffTargetIds.
/// </summary>
public class MultiAgentWorkflowFactory(
    AgentRegistry registry,
    ILogger<MultiAgentWorkflowFactory> logger)
{
    /// <summary>
    /// Creates a handoff workflow starting with the specified agent.
    /// </summary>
    /// <param name="startAgentId">The ID of the agent to start with</param>
    /// <returns>A workflow configured with handoff relationships</returns>
    public Workflow CreateHandoffWorkflow(string startAgentId)
    {
        var startAgent = registry.GetAgent(startAgentId);

        var builder = AgentWorkflowBuilder.CreateHandoffBuilderWith(startAgent);

        foreach (var entry in registry.GetAll())
        {
            var targets = entry.Definition.HandoffTargetIds
                .Select(registry.GetAgent)
                .ToArray();

            builder.WithHandoffs(entry.Instance, targets);
        }

        logger.LogInformation(
            "[MultiAgentWorkflowFactory] Handoff workflow created with {AgentCount} agents, starting at {StartAgent}",
            registry.GetAll().Count, startAgentId);

        return builder.Build();
    }
}
