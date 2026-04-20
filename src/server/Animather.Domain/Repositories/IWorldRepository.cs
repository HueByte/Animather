using Animather.Domain.Entities;
using Animather.Domain.ValueObjects;

namespace Animather.Domain.Repositories;

public interface IWorldRepository
{
    bool IsGenerated { get; }
    void MarkGenerated();

    void SetTile(Tile tile);
    Tile? GetTile(Position position);
    bool TryGetTile(Position position, out Tile? tile);

    IEnumerable<Tile> AllTiles();
    IEnumerable<Tile> Chunk(int chunkX, int chunkY, int size);

    bool InBounds(Position position);
}
