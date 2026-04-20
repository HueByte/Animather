using System.Collections.Concurrent;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Repositories;
using Animather.Domain.ValueObjects;

namespace Animather.Infrastructure.Persistence;

public sealed class InMemoryWorldRepository : IWorldRepository
{
    private readonly ConcurrentDictionary<(int X, int Y), Tile> _tiles = new();
    private bool _generated;

    public bool IsGenerated => _generated;
    public void MarkGenerated() => _generated = true;

    public void SetTile(Tile tile) => _tiles[(tile.X, tile.Y)] = tile;

    public Tile? GetTile(Position position) =>
        _tiles.TryGetValue((position.X, position.Y), out var tile) ? tile : null;

    public bool TryGetTile(Position position, out Tile? tile)
    {
        var found = _tiles.TryGetValue((position.X, position.Y), out var t);
        tile = t;
        return found;
    }

    public IEnumerable<Tile> AllTiles() => _tiles.Values;

    public IEnumerable<Tile> Chunk(int chunkX, int chunkY, int size)
    {
        var startX = chunkX * size;
        var startY = chunkY * size;
        var endX = Math.Min(startX + size, WorldConfig.MapWidth);
        var endY = Math.Min(startY + size, WorldConfig.MapHeight);

        for (var y = startY; y < endY; y++)
        {
            for (var x = startX; x < endX; x++)
            {
                if (_tiles.TryGetValue((x, y), out var tile))
                    yield return tile;
            }
        }
    }

    public bool InBounds(Position position) =>
        position.X >= 0 && position.X < WorldConfig.MapWidth &&
        position.Y >= 0 && position.Y < WorldConfig.MapHeight;
}
