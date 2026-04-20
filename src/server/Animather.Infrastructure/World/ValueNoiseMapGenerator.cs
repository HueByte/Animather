using Animather.Application.Abstractions;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Enums;
using Animather.Domain.Repositories;

namespace Animather.Infrastructure.World;

/// <summary>
/// Value-noise terrain generator with bilinear smoothstep interpolation.
/// Fixed seed by default so the prototype map is reproducible.
/// </summary>
public sealed class ValueNoiseMapGenerator : IMapGenerator
{
    private const int GridSize = 16;
    private static readonly (string Name, int Value)[] LootTable =
    {
        ("Crystal", 10),
        ("OreChunk", 5),
        ("DataShard", 15),
        ("EnergyCell", 8)
    };

    private readonly Random _rng;

    public ValueNoiseMapGenerator(int seed = 42)
    {
        _rng = new Random(seed);
    }

    public void Generate(IWorldRepository world)
    {
        if (world.IsGenerated) return;

        var noise = GenerateNoiseMap(WorldConfig.MapWidth, WorldConfig.MapHeight);

        for (var y = 0; y < WorldConfig.MapHeight; y++)
        {
            for (var x = 0; x < WorldConfig.MapWidth; x++)
            {
                var terrain = noise[x, y] switch
                {
                    < 0.60 => TerrainType.Plains,
                    < 0.80 => TerrainType.Forest,
                    < 0.90 => TerrainType.Mountain,
                    _ => TerrainType.ResourceNode
                };

                world.SetTile(new Tile { X = x, Y = y, Terrain = terrain });
            }
        }

        SpawnLoot(world, initialSpawn: true);
        world.MarkGenerated();
    }

    public void SpawnLoot(IWorldRepository world, bool initialSpawn = false)
    {
        var chance = initialSpawn ? WorldConfig.InitialLootSpawnChance : WorldConfig.TickLootSpawnChance;

        foreach (var tile in world.AllTiles())
        {
            if (tile.Terrain != TerrainType.ResourceNode) continue;
            if (tile.Loot.Count >= WorldConfig.MaxLootPerTile) continue;
            if (_rng.NextDouble() >= chance) continue;

            var (name, value) = LootTable[_rng.Next(LootTable.Length)];
            tile.Loot.Add(new LootItem { Name = name, Value = value });
        }
    }

    private double[,] GenerateNoiseMap(int width, int height)
    {
        var gridW = (width / GridSize) + 2;
        var gridH = (height / GridSize) + 2;
        var grid = new double[gridW, gridH];

        for (var gy = 0; gy < gridH; gy++)
            for (var gx = 0; gx < gridW; gx++)
                grid[gx, gy] = _rng.NextDouble();

        var result = new double[width, height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var gx = (double)x / GridSize;
                var gy = (double)y / GridSize;
                var gxi = (int)gx;
                var gyi = (int)gy;
                var fx = gx - gxi;
                var fy = gy - gyi;

                fx = fx * fx * (3 - 2 * fx);
                fy = fy * fy * (3 - 2 * fy);

                var v00 = grid[gxi, gyi];
                var v10 = grid[gxi + 1, gyi];
                var v01 = grid[gxi, gyi + 1];
                var v11 = grid[gxi + 1, gyi + 1];

                var top = v00 + (v10 - v00) * fx;
                var bottom = v01 + (v11 - v01) * fx;
                result[x, y] = top + (bottom - top) * fy;
            }
        }

        return result;
    }
}
