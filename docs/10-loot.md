# 10 — Loot & resources

Loot is the other pickup-economy, separate from BCores. `LootItem`s
spawn on `ResourceNode` tiles, get hoovered up by `Pickup` actions, and
ride around in agent inventories until dropped or the agent dies.

Today loot doesn't convert into BCores anywhere — it's mostly a
gameplay hook for bots to demonstrate move-toward-target behaviour.
But the model is in place for future "turn in at base for X" mechanics.

## Where loot spawns

Only on tiles whose `Terrain == TerrainType.ResourceNode`. The map
generator thresholds noise ≥ 0.90 as ResourceNode at generation time —
see [03 — World & map](03-world-and-map.md).

## When loot spawns

Two moments, both handled by
[`ValueNoiseMapGenerator`](../src/server/Animather.Infrastructure/World/ValueNoiseMapGenerator.cs):

- **Initial seeding**, once, inside `Generate()`:
  `InitialLootSpawnChance = 0.30` — every ResourceNode has a 30%
  chance of starting with one item.
- **Per-tick seeding**, inside `SpawnLoot(IWorldRepository)`, called
  by `GameTickService.ProcessTick` every tick:
  `TickLootSpawnChance = 0.05` — 5% chance per ResourceNode per tick.

Both use `MaxLootPerTile = 3` — tiles that already have 3 items are
skipped. Good loot clusters therefore top out at 3 items, making them
worth defending but not infinite.

## The loot table

From [`ValueNoiseMapGenerator.cs`](../src/server/Animather.Infrastructure/World/ValueNoiseMapGenerator.cs#L16):

| Name | Value |
|---|---|
| Crystal | 10 |
| OreChunk | 5 |
| DataShard | 15 |
| EnergyCell | 8 |

`LootItem` has `Id` (8-char GUID), `Name`, `Value`. `Value` isn't spent
anywhere yet — it's what a future delivery / turn-in mechanic would
read.

## Pickup & drop

See [06 — Actions](06-actions.md) for the action-level view. The tight
summary:

- **Pickup** (`{ type: "pickup" }`) — takes the first item on the
  agent's current tile, appends to `Agent.Inventory`. No-op if nothing
  is there.
- **Drop** (`{ type: "drop", itemId? }`) — moves a specific item (or
  the first, if no id) from `Inventory` to the tile's loot list.

Inventory is uncapped today. Dropping is how you'd hand off loot to a
teammate or cache it on a tile for a future run.

## What happens when a carrier dies

An agent's full `Inventory` is dumped onto its death tile as loot (see
[08 — Combat & salvage](08-combat-and-salvage.md)). Anyone walking onto
that tile can `pickup`. Unlike salvage, loot dropped this way does **not**
evaporate — only salvage has the 30-tick window.

## What you see as a spectator

Loot shows up as a gold octahedron gem, bobbing and spinning above the
tile (see [14 — Client rendering](14-client-rendering.md)). The client
pulls loot positions from tile state — a tile with a non-empty
`LootItem[]` gets one marker regardless of how many items it holds.
