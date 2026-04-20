using System.Collections.Concurrent;
using Animather.Domain.Repositories;

namespace Animather.Infrastructure.Persistence;

public sealed class InMemoryActionQueue<TCommand> : IActionQueue<TCommand>
{
    private readonly ConcurrentQueue<(string AgentId, TCommand Command)> _queue = new();

    public void Enqueue(string agentId, TCommand command) => _queue.Enqueue((agentId, command));

    public IReadOnlyList<(string AgentId, TCommand Command)> DrainAll()
    {
        var drained = new List<(string, TCommand)>();
        while (_queue.TryDequeue(out var item))
            drained.Add(item);
        return drained;
    }
}
