# 04 — Players & bases

## The `Player` entity

[`Player.cs`](../src/server/Animather.Domain/Entities/Player.cs) holds all
persistent per-player state. Fields you'll see a lot:

| Field | Meaning |
|---|---|
| `Id` | 12-char hex string, generated at registration. |
| `Name` | Display name; must be non-whitespace. |
| `ApiKey` | `Guid.NewGuid().ToString("N")`. Used for auth. |
| `WalletBalance` | Double (BCores). Fractional income accumulates here; spending uses `floor(...)`. |
| `BaseX, BaseY` | Center of the player's base zone. Assigned on registration. |
| `AgentIds` | The player's agent roster (including dead agents). |
| `OwnedTileCount` | Recomputed every tick in `ComputeOwnershipStats`. |
| `Score` | `strengthSum + floor(WalletBalance)`, updated every tick. |
| `SpawnCooldownEndsAtTick` | Spawns blocked until `CurrentTick ≥ this`. |

## Registration: `POST /api/register`

Input: `{ "name": "..." }`. No auth required.

The real work is in
[`PlayerService.Register`](../src/server/Animather.Application/Services/PlayerService.cs) —
the part that matters is the **base zone placement algorithm**.

### Base zone placement

For each new player the server:

1. Samples up to **200 random Plains tiles** (with a 3-tile margin from
   the map edge so the 9-tile zone fits).
2. Scores each candidate by *minimum Manhattan distance to existing
   bases*, weighted by `sqrt(num_existing_bases)` — i.e. the first few
   players get placed more loosely; later players are tolerated closer
   together so we don't fail to place them.
3. Picks the highest-scoring candidate as the new `BaseX, BaseY`.

Then it locks down the **9-tile base zone** defined by
`BaseZoneOffsets`:

```
(-1,-1) (0,-1) (1,-1)
(-1, 0) (0, 0) (1, 0)
(-1, 1) (0, 1) (1, 1)
```

For each of those 9 tiles:

- `OwnerId` = the new player.
- `Strength` = `BaseLockedStrength` (10).
- `IsBaseLocked` = `true`.

Base-locked tiles **cannot** be flipped by enemies and **do not** decay.
That's the permanent home that guarantees you a spawn location even after
the rest of your territory collapses.

## Starting wallet

Each new player starts with `WorldConfig.StartingWallet = 100.0` BCores.
That's enough to spawn several agents before the per-spawn cost ramps up
(see [05 — Agent lifecycle](05-agents-lifecycle.md)).

## Slot cap — how many agents a player can have alive

`BaseSlotCount = 5`, plus one extra slot per 50 owned tiles, capped at
`MaxSlots = 50`. So:

```
slotCap = min(5 + OwnedTileCount / 50, 50)
```

The cap is enforced by `AgentService.RegisterAgent` before any BCores are
charged — over-cap spawns are rejected with a `Result<T>.Failure` that
surfaces as HTTP 400.

## Reading your own state: `GET /api/me`

Requires API key. Returns `PlayerStateDto`:

- Wallet balance, score, base coords.
- `OwnedTileCount`, `AliveAgentCount`, `SlotCap`.
- `IncomePerTick` (next tick's income, precomputed).
- `SpawnCooldownRemainingTicks`.

Bots call this to decide whether a spawn will even go through. The
feature-test bot and swarm runner both use it.
