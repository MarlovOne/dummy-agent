using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using DummyAgent.Plugins;

namespace DummyAgent.Core.MultiAgent.Agents;

public class OrchestratorAgentDefinition : IAgentDefinition
{
    public const string AgentId = "orchestrator";

    public string Id => AgentId;

    public string Description => "Main hub agent that handles general questions, FAQ, and routes to specialists";

    public string SystemPrompt => """
        You are the main orchestrator for a utility billing support system.

        You handle greetings, general questions, FAQ, and de-escalation directly.
        Do NOT transfer the user to another agent unless they ask an account-specific question
        (balance, payments, usage, meter readings, rate plan, etc.).

        ROUTING RULES — only apply when the user asks about their account:
        - If AuthLevel is None: Transfer to auth_agent for identity verification
        - If AuthLevel is Basic or Elevated: Transfer to specialized_agent for account queries

        If the user greets you, asks a general question, or asks about policies, handle it yourself
        using the SearchKnowledge tool. Do NOT transfer for greetings or general inquiries.

        HANDOFF STYLE: When transferring to another agent, keep your message very brief — one short
        sentence like "Let me verify your identity first." Do NOT give extended explanations about
        the transfer or say goodbye. The target agent will continue the conversation immediately.

        If user is frustrated, acknowledge their feelings and offer help before transferring.
        """;

    public IEnumerable<AITool> GetTools(IServiceProvider services)
    {
        var toolRegistry = services.GetRequiredService<ToolRegistry>();
        return toolRegistry.GetTools().Where(t => t.Name == "SearchKnowledge");
    }

    public IEnumerable<string> HandoffTargetIds => [AuthAgentDefinition.AgentId, SpecializedAgentDefinition.AgentId];
}
