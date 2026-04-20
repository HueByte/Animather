using Animather.Domain.Entities;

namespace Animather.Domain.Repositories;

public interface IPlayerRepository
{
    void Add(Player player);
    Player? GetById(string id);
    Player? GetByApiKey(string apiKey);
    IReadOnlyCollection<Player> All();
}
