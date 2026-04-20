# 02 — Tick loop

**The tick loop is the spine of the whole server.** Every gameplay rule is
either enqueued and processed inside it, or runs as one of its phases.

## Who drives it

[`GameLoopHostedService`](../src/server/Animather.Infrastructure/Hosting/GameLoopHostedService.cs)
is a hosted `BackgroundService`. On startup it generates the map once,
then opens a `PeriodicTimer` at the configured interval (default 1000 ms,
override via `Animather:Tick:IntervalMs`). On each tick it:

1. Calls `_tickService.ProcessTick()`.
2. Hands the resulting `GameTickResult` to `_broadcaster.BroadcastTickAsync(result)`.
3. Logs `tick=N agents=A changed=C events=E elapsed=Xms`.

Nothing else drives ticks. HTTP requests never call `ProcessTick` — they
only enqueue actions for the *next* tick to pick up.

## The big picture

```
 ┌────────────────────────────────────────────────────────┐
 │  ProcessTick (inside UnitOfWork lock)                  │
 │                                                        │
 │  1. Advance clock, drain queued actions                │
 │  2. ProcessMove      (every queued move)               │
 │  3. ProcessAttack    (every queued attack)             │
 │  4. ProcessPickup/Drop/Build/Signal (remaining types)  │
 │  5. CollectSalvage   — living agent on salvage tile    │
 │  6. RegenerateHp     — friendly tile, idle last tick   │
 │  7. EvaporateSalvage — drop ≥ 30 ticks old disappears  │
 │  8. DecayTiles       — no friendly visit for 100 ticks │
 │  9. ComputeOwnership — counts per player               │
 │ 10. ApplyIncome      — per-player BCores               │
 │ 11. ApplyUpkeep      — every 10 ticks, charge agents   │
 │ 12. SpawnLoot        — on ResourceNode tiles           │
 │ 13. UpdateScores     — strengthSum + floor(wallet)     │
 │ 14. BuildResultPayload — changed tiles + live agents   │
 └────────────────────────────────────────────────────────┘
```

All of this lives in [`GameTickService.cs`](../src/server/Animather.Application/Services/GameTickService.cs)
starting at [line 39](../src/server/Animather.Application/Services/GameTickService.cs#L39).

## Why the ordering matters

Actions are processed in **three waves** intentionally:

1. **Moves first** — by the time we resolve attacks, everyone is at their
   new position. This avoids "I attacked where you *were*" races.
2. **Attacks second** — now every attacker checks range against the
   just-updated positions.
3. **Pickup/Drop/Build/Signal last** — these don't care about positions
   beyond "my own tile", so they can safely come after.

After the three waves, the **maintenance phases** run in a fixed order
because each depends on the last:

- `CollectSalvage` before `ComputeOwnership` — picking up salvage doesn't
  change tile ownership but it does change wallets, which `ApplyIncome`
  will read.
- `DecayTiles` before `ComputeOwnership` — decay can flip a tile back to
  neutral, which changes the per-player tile count.
- `ApplyUpkeep` can kill agents. Those deaths drop salvage (which won't
  be collected until *next* tick's `CollectSalvage`).
- `UpdateScores` runs after income and upkeep so the broadcast payload
  reflects the current wallet.

## Everything runs under a single lock

The entire `ProcessTick` body is wrapped in
`_unitOfWork.Execute(() => { ... })`, which takes a process-wide lock.
That means:

- Two ticks **cannot** run concurrently.
- A tick and an HTTP mutation (spawn, queue action) **cannot** run
  concurrently.

HTTP reads (view, leaderboard) don't grab the lock, so they can observe a
half-updated tick. That's fine for a spectator — the next broadcast
patches up the UI.

See [13 — Persistence](13-persistence.md) for the locking mechanics.

## What `GameTickResult` carries out

[`GameTickResult`](../src/server/Animather.Application/Dto/GameTickResult.cs):

- `TickNumber`
- `ChangedTiles` — only tiles that mutated this tick (added to a `HashSet`
  by every phase that touches a tile, then materialized in
  `BuildResultPayload`).
- `Agents` — snapshot of every live agent (not just changed — the client
  rebuilds its agent layer from this list each tick).
- `Events` — human-readable log lines. Populated by every phase that
  cares. Drives the sidebar scroll-back.

This payload is what SignalR broadcasts. The client's `MapRenderer.applyTick`
is the consumer — see [14 — Client rendering](14-client-rendering.md).
