using Animather.Domain.Repositories;

namespace Animather.Application.Abstractions;

public interface IMapGenerator
{
    /// <summary>Idempotent — does nothing if the world is already generated.</summary>
    void Generate(IWorldRepository world);

    /// <summary>Spawns loot on resource-node tiles per the configured probability.</summary>
    void SpawnLoot(IWorldRepository world, bool initialSpawn = false);
}
