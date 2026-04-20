using System.Collections.Concurrent;
using Animather.Domain.Entities;
using Animather.Domain.Repositories;

namespace Animather.Infrastructure.Persistence;

public sealed class InMemoryPlayerRepository : IPlayerRepository
{
    private readonly ConcurrentDictionary<string, Player> _players = new();

    public void Add(Player player) => _players[player.Id] = player;

    public Player? GetById(string id) => _players.TryGetValue(id, out var p) ? p : null;

    public Player? GetByApiKey(string apiKey) =>
        _players.Values.FirstOrDefault(p => p.ApiKey == apiKey);

    public IReadOnlyCollection<Player> All() => _players.Values.ToList();
}
