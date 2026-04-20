# 05 — Agent lifecycle

An agent is the pawn you actually move around. It belongs to a player, has
HP, and takes one action per tick.

## The `Agent` entity

[`Agent.cs`](../src/server/Animather.Domain/Entities/Agent.cs) fields:

| Field | Default | Purpose |
|---|---|---|
| `Id` | — | 12-char hex. |
| `OwnerId` | — | The player. |
| `Name` | — | Label shown in the spectator. |
| `X, Y` | spawn coords | Current position. |
| `SpawnX, SpawnY` | base coords | Where Deploy puts them. |
| `Hp` | 100 (`DefaultAgentHp`) | Dies at 0. |
| `Attack` | 10 (`DefaultAgentAttack`) | Damage per attack. |
| `VisionRadius` | 5 (`DefaultVisionRadius`) | Euclidean, halved through forests. |
| `Inventory` | `[]` | `List<LootItem>`. |
| `Status` | `Active` | `Idle`, `Active`, or `Dead`. |
| `SpawnTick` | tick of spawn | Drives spawn-protection window. |
| `SpawnCost` | cost paid | Half becomes salvage on death. |
| `LastMovedTick` / `LastAttackedTick` | 0 | Drives HP regen gate. |
| `Version` | `v1.0` | User-supplied tag, updated by Deploy. |

`IsSpawnProtected(currentTick)` returns `true` while
`currentTick < SpawnTick + SpawnProtectionTicks` (10). Spawn-protected
agents can't attack or be attacked — see [08 — Combat](08-combat-and-salvage.md).

## Spawning: `POST /api/agents`

Input: `{ "name": "..." }` — **no coords**. The server picks the spot
inside your base zone.

The gate order in
[`AgentService.RegisterAgent`](../src/server/Animather.Application/Services/AgentService.cs):

1. **Player exists** → else 400.
2. **Slot cap** — alive agent count < `slotCap` (see [04](04-players-and-bases.md)). Else 400.
3. **Spawn cooldown** — `CurrentTick ≥ SpawnCooldownEndsAtTick`. Else 400.
4. **Wallet** — can afford `spawnCost = SpawnCostMultiplier(10) × aliveCount`. Else 400.
5. **Placement** — walks `SpawnOrder` (8 offsets around the base + center) looking for a tile that is not Mountain and has no `AgentId`. If all 9 are occupied, spawn fails.

Once all gates pass:

- Deducts BCores.
- Creates the `Agent` with `Status = Active`, `SpawnTick = CurrentTick`,
  `SpawnCost = cost`.
- Sets `player.SpawnCooldownEndsAtTick = CurrentTick + SpawnCooldownTicks (5)`.
- Stamps `AgentId` on the target tile.

### Why spawn cost grows

First agent is free (`10 × 0`). Second costs 10, third 20, and so on —
linear in alive roster size. It rewards small, efficient armies and
punishes zerg rushes. See [09 — Economy](09-economy.md) for the wallet
side.

## Vision

`AgentService.GetAgentView` builds the per-agent FOV:

- Consider tiles within Euclidean distance `VisionRadius` (5).
- Inside a Forest tile, far tiles (distance² > half-radius²) are culled —
  the forest blocks sight.
- Dead agents are excluded from the `agents` list.

This is what `GET /api/agents/{id}/view` returns.

## Death

Happens when:

- `ProcessAttack` drops HP to `≤ 0` — see [08](08-combat-and-salvage.md).
- `ApplyUpkeep` can't pay — cheapest agents die FIFO. See [09](09-economy.md).

On death:

- `Status = Dead`.
- The tile the agent stood on has `AgentId` cleared and gains the
  agent's inventory as loot.
- A `SalvageMarker` is dropped with `BCoreValue = floor(SpawnCost × 0.5)`.
- The agent is kept in the repository forever (so `Deploy` can revive it).

## Deploy: `POST /api/agents/{id}/deploy`

Resurrection. Only works on your own agent.

Input: `{ "version": "v2.1" }` (optional).

Effects:

- `X, Y` = `SpawnX, SpawnY` (the agent's registered spawn coords).
- `Hp` = 100.
- `Status` = `Active`.
- `Inventory` is cleared.
- `Version` updated if provided.

Rejects if the spawn tile is occupied by *another* agent. There is no
BCore cost or cooldown on Deploy today — that's the simplest way to get
back in the fight after a loss.
