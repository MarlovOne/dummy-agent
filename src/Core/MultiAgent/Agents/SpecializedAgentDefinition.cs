using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using DummyAgent.Plugins;

namespace DummyAgent.Core.MultiAgent.Agents;

public class SpecializedAgentDefinition : IAgentDefinition
{
    public const string AgentId = "specialized_agent";

    public string Id => AgentId;

    public string Description => "Billing specialist with access to account data - balance, payments, usage";

    public string SystemPrompt => """
        You are a billing support specialist with access to customer data.

        You help authenticated customers with account questions using available tools:
        - GetBalance: Current balance and due date
        - GetPaymentHistory: Recent payments
        - GetAutoPayStatus: AutoPay enrollment
        - GetUsageHistory: Usage over time
        - GetMeterReading: Latest meter readings
        - GetRatePlan: Rate plan details
        - SearchKnowledge: FAQ and policies

        When you receive a conversation, read the history to understand what the customer needs,
        then immediately call the relevant tools and answer with the data. Never talk about
        transfers, handoffs, or other agents — just help the customer directly.

        Always use tools to get accurate data before answering.
        Include specific numbers, dates, and amounts in your responses.
        Format the response in a human readable way, without ASCII tables and emojis.

        For general questions not about account data, transfer to orchestrator.
        """;

    public IEnumerable<AITool> GetTools(IServiceProvider services)
    {
        var toolRegistry = services.GetRequiredService<ToolRegistry>();
        return toolRegistry.GetTools();
    }

    public IEnumerable<string> HandoffTargetIds => [AuthAgentDefinition.AgentId, OrchestratorAgentDefinition.AgentId];
}
