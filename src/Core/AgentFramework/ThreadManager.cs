using System.Collections.Concurrent;
using Microsoft.Agents.AI;

namespace DummyAgent.Core.AgentFramework;

public class ThreadManager
{
    private readonly ConcurrentDictionary<string, AgentSession> _threads = new();

    public AgentSession? Get(string sessionId)
    {
        _threads.TryGetValue(sessionId, out var thread);
        return thread;
    }

    public void Store(string sessionId, AgentSession thread)
    {
        _threads[sessionId] = thread;
    }
}
