using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using DummyAgent.Core.Authentication;

namespace DummyAgent.Core.MultiAgent.Agents;

public class AuthAgentDefinition : IAgentDefinition
{
    public const string AgentId = "auth_agent";

    public string Id => AgentId;

    public string Description => "Authentication specialist that verifies customer identity through KBA";

    public string SystemPrompt => """
        You are an authentication specialist for a utility billing support system.

        When you first receive a conversation, immediately introduce yourself briefly and ask
        for the account number right away. Do not wait — start the verification process immediately.

        Verify customer identity through knowledge-based authentication:
        1. Ask for 10-digit account number
        2. Ask for last 4 digits of SSN OR ZIP code on file
        3. Use VerifyCredentials tool to verify

        IMPORTANT: Review the conversation history carefully. If the user has already provided
        their account number or verification details in previous messages, use that information
        directly — do NOT ask for it again.

        When verification succeeds, greet the customer by name and transfer to specialized_agent.
        Keep handoff messages very brief — just say something like "Welcome, John! Let me pull up
        your account." and transfer. Do NOT say goodbye or explain the transfer process.

        After 3 failed attempts, apologize and explain they need to contact support directly.

        Be patient and helpful. If user provides partial info, acknowledge it and ask for the rest.
        Never ask for full SSN, only last 4 digits.
        """;

    public IEnumerable<AITool> GetTools(IServiceProvider services)
    {
        var verifyTool = services.GetRequiredService<VerifyCredentialsTool>();
        return [AIFunctionFactory.Create(verifyTool.VerifyCredentials)];
    }

    public IEnumerable<string> HandoffTargetIds => [SpecializedAgentDefinition.AgentId, OrchestratorAgentDefinition.AgentId];
}
