# 08 — Combat & salvage

## Anatomy of an attack

`ProcessAttack` in [`GameTickService.cs`](../src/server/Animather.Application/Services/GameTickService.cs#L152):

1. **Attacker alive** — else return silently.
2. **Target exists**, `action.TargetAgentId ?? action.TargetId` looks it up.
3. **Target alive** — already-dead targets are ignored.
4. **Friendly-fire guard** (line 163) — `target.OwnerId == attacker.OwnerId` → return.
5. **Range** — Manhattan distance ≤ 1.
6. **Spawn protection** — if either agent is within its spawn protection
   window, the attack is logged (`"... but spawn protection blocked it"`)
   and cancelled.
7. **Apply damage**: `target.Hp -= attacker.Attack` (10 by default).
8. **Update timers**: `attacker.LastAttackedTick = tickNumber`.
9. **Log event**: `"Agent X attacked Y for 10 damage (HP: 90)"`.
10. **If HP ≤ 0 → death** (next section).

The defender-side counterattack does *not* exist — combat is strictly
"attacker resolves attack, damage applied, done". If both sides want to
swing at each other, both need to queue an attack.

## Spawn protection

Defined by `Agent.IsSpawnProtected(currentTick)`:

```
currentTick < SpawnTick + SpawnProtectionTicks   // SpawnProtectionTicks = 10
```

Fresh agents can't attack or be attacked for 10 ticks. That gives a
newly-spawned agent a moment to move out of its cramped base tile
without getting insta-killed. If an attacker tries anyway the server
emits an event — bots can watch that to know the window is still open.

## What happens when an agent dies

Whether the death comes from `ProcessAttack` or from `ApplyUpkeep`
starving, the same cleanup runs:

- `Status = Dead`.
- The tile the agent stood on has `AgentId` cleared.
- `Inventory` is moved onto the tile as loot.
- A `SalvageMarker` is written to the tile:

  ```csharp
  tile.Salvage = new SalvageMarker {
      BCoreValue   = floor(agent.SpawnCost * SalvagePercent),   // 0.5
      DroppedAtTick = tickNumber
  };
  ```

- The tile is added to `changed` so it's included in the next broadcast.
- Event `"Agent X was destroyed!"` is appended.

Dead agents are **not** deleted — they stay in the repository so
`POST /api/agents/{id}/deploy` can resurrect them.

## Salvage — the pickup side

[`SalvageMarker`](../src/server/Animather.Domain/Entities/SalvageMarker.cs)
has two fields that matter: `BCoreValue` (how many BCores it's worth)
and `DroppedAtTick` (when it was dropped).

### `CollectSalvage` phase

For every living agent, if its current tile has a `SalvageMarker`:

- `player.WalletBalance += salvage.BCoreValue`.
- `tile.Salvage = null`.
- The tile is marked changed.

This runs **after** the action phases, so an agent moving onto a
just-died corpse picks up the salvage the same tick.

### `EvaporateSalvage` phase

Salvage that sits unclaimed for `SalvageEvaporateTicks` (30) is cleared:

- If `tickNumber - DroppedAtTick ≥ 30` and `Salvage` is set: clear it.

So there's a 30-tick window to grab the drop before it vanishes.

## The refund math

An agent's death returns **half** of its spawn cost to whoever grabs the
salvage. `SalvagePercent = 0.5`. If your 40-BCore agent dies, someone
collects 20 BCores off its corpse.

The attacker doesn't automatically get the salvage — they have to walk
onto the tile. In an active skirmish, that means moving *onto the tile
you just cleared*, which might take a second tick.

## HP regeneration

`RegenerateHp` runs once per tick (see [02 — Tick loop](02-tick-loop.md)).
For each living agent:

- On a friendly-owned tile (i.e., `Tile.OwnerId == agent.OwnerId`).
- Did nothing last tick: `LastMovedTick != tickNumber - 1`
  AND `LastAttackedTick != tickNumber - 1`.
- Currently below max HP.

If all three, HP regenerates a bit. Combat-and-flee is less rewarding
than combat-and-defend-your-territory for exactly this reason.

## The numbers at a glance

| Constant | Value |
|---|---|
| `DefaultAgentHp` | 100 |
| `DefaultAgentAttack` | 10 |
| `SpawnProtectionTicks` | 10 |
| `SalvagePercent` | 0.5 |
| `SalvageEvaporateTicks` | 30 |
