using Microsoft.Extensions.AI;

namespace DummyAgent.Core.MultiAgent.Agents;

/// <summary>
/// Self-contained definition of a multi-agent workflow participant.
/// Each agent declares its identity, prompt, tools, and handoff targets.
/// </summary>
public interface IAgentDefinition
{
    string Id { get; }
    string Description { get; }
    string SystemPrompt { get; }
    IEnumerable<AITool> GetTools(IServiceProvider services);
    IEnumerable<string> HandoffTargetIds { get; }
}
