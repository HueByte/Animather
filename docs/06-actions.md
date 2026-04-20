# 06 — Actions

An **action** is something one agent wants to do on a given tick.

## How actions flow

```
POST /api/agents/{id}/action   ──►  QueueAction (validation only)
                                        │
                                        ▼
                            IActionQueue<ActionCommand>  (in-memory FIFO)
                                        │
                                        ▼    every tick
                          GameTickService.ProcessTick
                                        │
                                        ▼
                          DrainAll → iterate in phases (Move, Attack, rest)
```

Queueing is cheap and synchronous — HTTP returns `{ queued: true, tick: N+1 }`
immediately. The actual effect lands *next tick*.

## Validation at queue time

[`AgentService.QueueAction`](../src/server/Animather.Application/Services/AgentService.cs)
enforces:

- Agent exists.
- Agent belongs to the caller.
- Agent is not `Dead`.

That's it. Range checks, cooldowns, tile ownership — all of that happens
in the tick itself. This lets you queue "attack X" before you're in range,
and if you do get adjacent by the time the tick runs, it lands.

## The six action types

From [`ActionType.cs`](../src/server/Animather.Domain/Enums/ActionType.cs):
`Move`, `Attack`, `Pickup`, `Drop`, `Build`, `Signal`.

`ActionCommand` ([`ActionCommand.cs`](../src/server/Animather.Application/Dto/ActionCommand.cs))
is polymorphic — all fields optional, only those relevant to `Type` are read.

### Move

| Field | Example |
|---|---|
| `Type` | `"move"` |
| `Direction` | `"north"`, `"south"`, `"east"`, `"west"` (also single-letter forms) |

Effects in `ProcessMove`:

1. Parse direction → `(dx, dy)`. Zero-delta is a no-op.
2. Target tile must be in bounds.
3. Target tile must not be Mountain.
4. Target tile must not have an `AgentId` already.
5. Clear the old tile's `AgentId`, stamp the new one.
6. Apply territory rules — see [07 — Territory](07-territory.md).
7. `LastMovedTick = tickNumber`.

### Attack

| Field | Example |
|---|---|
| `Type` | `"attack"` |
| `TargetAgentId` | Target's ID. (`TargetId` is accepted as a legacy alias.) |

Effects in `ProcessAttack` (file:line [~152-197](../src/server/Animather.Application/Services/GameTickService.cs#L152)):

1. Attacker alive, target exists and alive.
2. **Friendly-fire guard** at line 163 — `if (target.OwnerId == attacker.OwnerId) return;` — silently dropped.
3. Manhattan distance ≤ 1.
4. **Spawn protection** — either agent protected → log event, no damage.
5. `target.Hp -= attacker.Attack`.
6. `attacker.LastAttackedTick = tickNumber`.
7. If `Hp ≤ 0`: drop salvage, clear tile, mark dead.

See [08 — Combat & salvage](08-combat-and-salvage.md) for the full combat
picture.

### Pickup

| Field | Value |
|---|---|
| `Type` | `"pickup"` |

Takes the **first** loot item off the tile the agent stands on, appends
it to `Agent.Inventory`. No-op if the tile has no loot.

### Drop

| Field | Example |
|---|---|
| `Type` | `"drop"` |
| `ItemId` | Optional — if omitted, drops the first inventory item. |

Moves the selected item from `Inventory` onto the agent's tile. No-op if
inventory is empty.

### Build

| Field | Example |
|---|---|
| `Type` | `"build"` |
| `StructureType` | `"Wall"` (default), `"Beacon"`, `"Depot"` |

Effects:

- Agent's tile must have no existing structure.
- Creates a `Structure` owned by the player with HP 50
  (`DefaultStructureHp`).
- Walls, Beacons, Depots share HP but have no distinct gameplay effect today.

### Signal

| Field | Example |
|---|---|
| `Type` | `"signal"` |
| `Payload` | Arbitrary string. |

Pure observability: emits an event `"Agent X signals: <payload>"` into the
tick event log. Useful for bot debugging.

## One action per agent per tick?

There is **no hard limit** on how many actions a single agent can enqueue
between ticks. `DrainAll` pulls them in FIFO order and each action runs.

In practice bots tick slightly slower than the server (1.1s vs 1.0s) so
they queue at most one per tick, but nothing stops a misbehaving bot from
flooding the queue. If that becomes a problem, rate-limiting would go in
`QueueAction`.

## The friendly-fire guard

Worth calling out separately because it's easy to miss — one line in
`ProcessAttack`:

```csharp
if (target.OwnerId == attacker.OwnerId) return;
```

Silent return, matching the existing convention that rejected actions
don't emit events. This means you can safely write swarm bots that look
for *any* adjacent agent without carefully filtering teammates — the
server will just drop same-owner attacks. Bots still should filter
client-side so they don't waste a tick, but correctness is the server's
job.
