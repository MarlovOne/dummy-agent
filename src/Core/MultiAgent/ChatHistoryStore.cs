using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace DummyAgent.Core.MultiAgent;

/// <summary>
/// Stores conversation history (List of ChatMessage) per session for the multi-agent orchestrator.
/// Mirrors the ThreadManager pattern but holds raw ChatMessages for handoff workflows.
/// </summary>
public class ChatHistoryStore
{
    private readonly ConcurrentDictionary<string, List<ChatMessage>> _histories = new();

    public List<ChatMessage> GetHistory(string sessionId)
    {
        return _histories.TryGetValue(sessionId, out var history) ? history : [];
    }

    public void Append(string sessionId, ChatMessage message)
    {
        var history = _histories.GetOrAdd(sessionId, _ => []);
        lock (history)
        {
            history.Add(message);
        }
    }
}
