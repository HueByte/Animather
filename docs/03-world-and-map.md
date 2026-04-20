# 03 — World & map

## Dimensions

| Thing | Value | Constant |
|---|---|---|
| Map width | 200 | `WorldConfig.MapWidth` |
| Map height | 200 | `WorldConfig.MapHeight` |
| Chunk size | 32 × 32 | `WorldConfig.ChunkSize` |
| Terrain types | 4 | `TerrainType` enum |

Constants live in [`WorldConfig.cs`](../src/server/Animather.Domain/Configuration/WorldConfig.cs).

## Terrain

Defined in [`TerrainType.cs`](../src/server/Animather.Domain/Enums/TerrainType.cs).

| Enum value | What it does in play |
|---|---|
| `Plains` (0) | Walkable, spawnable, can be owned. |
| `Forest` (1) | Walkable, owned normally. Halves vision radius for looking *through* it. |
| `Mountain` (2) | Impassable. Moves targeting Mountain silently fail. |
| `ResourceNode` (3) | Walkable, loot spawns here per tick. |

The *vision halving* for Forest is an agent-view rule; see [05 — Agent lifecycle](05-agents-lifecycle.md).

## How the map is generated

[`ValueNoiseMapGenerator`](../src/server/Animather.Infrastructure/World/ValueNoiseMapGenerator.cs) runs **once** on server start:

- Seeded with `new Random(42)` — the map is identical across runs.
- Builds a 16×16 grid of random `[0, 1]` values, then samples each tile
  with bilinear + Hermite smoothstep interpolation to get a smooth noise
  field.
- Thresholds the noise into terrain:

  ```
  noise < 0.60  →  Plains
  noise < 0.80  →  Forest
  noise < 0.90  →  Mountain
  noise ≥ 0.90  →  ResourceNode
  ```

- Walks every ResourceNode and seeds initial loot with
  `InitialLootSpawnChance = 0.30`.

After generation the map lives in `InMemoryWorldRepository` as a
`ConcurrentDictionary<(int X, int Y), Tile>`.

## The `Tile` entity

[`Tile.cs`](../src/server/Animather.Domain/Entities/Tile.cs) is the unit of
state the world cares about. Every field:

| Field | Meaning |
|---|---|
| `X, Y` | Coordinates. |
| `Terrain` | Fixed at generation time. Never changes during play. |
| `OwnerId` | Player ID or `null` for neutral. Set by `ProcessMove`. |
| `AgentId` | The agent currently standing here (at most one). |
| `Strength` | 1–10 for owned tiles, 0 for neutral. Governs flipping. See [07 — Territory](07-territory.md). |
| `LastFriendlyVisitTick` | Used by decay. Refreshed every time a friendly agent stands here. |
| `IsBaseLocked` | `true` for the 9 tiles around a player's base. Immune to flipping and decay. |
| `Loot` | `List<LootItem>`. Capped at `MaxLootPerTile = 3`. |
| `Structure` | Optional `Structure` (Wall/Beacon/Depot) with type, owner, HP. |
| `Salvage` | Optional `SalvageMarker` dropped by a killed agent. BCores + timestamp. |

## Chunks — what they're for

The map is 40 000 tiles. You do **not** want to serialize all of that every
time a bot wants to scout. So the API exposes `GET /api/world/chunk/{x}/{y}`
which returns a single 32×32 chunk. Bots scan nearby chunks instead of
pulling the whole map.

Chunk coords go `0..6` on each axis (200 / 32 rounded up). The
implementation in [`InMemoryWorldRepository.Chunk`](../src/server/Animather.Infrastructure/Persistence/InMemoryWorldRepository.cs) yields tiles inside the chunk's bounding box.

The client also uses the chunked endpoint for initial load; tick updates
then stream only `ChangedTiles` through SignalR. See [12 — Broadcasting](12-broadcasting.md).
