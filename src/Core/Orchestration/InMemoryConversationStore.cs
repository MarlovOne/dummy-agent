using System.Collections.Concurrent;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.Orchestration;

public class InMemoryConversationStore
{
    private readonly ConcurrentDictionary<string, ConversationContext> _store = new();

    public ConversationContext GetOrCreate(string sessionId)
    {
        return _store.GetOrAdd(sessionId, id => new ConversationContext(id));
    }

    public void Update(string sessionId, ConversationContext context)
    {
        _store[sessionId] = context;
    }
}
