using System.Collections.Concurrent;
using Animather.Domain.Entities;
using Animather.Domain.Repositories;

namespace Animather.Infrastructure.Persistence;

public sealed class InMemoryAgentRepository : IAgentRepository
{
    private readonly ConcurrentDictionary<string, Agent> _agents = new();

    public void Add(Agent agent) => _agents[agent.Id] = agent;

    public Agent? GetById(string id) => _agents.TryGetValue(id, out var a) ? a : null;

    public IReadOnlyCollection<Agent> All() => _agents.Values.ToList();

    public IReadOnlyCollection<Agent> ByOwner(string ownerId) =>
        _agents.Values.Where(a => a.OwnerId == ownerId).ToList();
}
