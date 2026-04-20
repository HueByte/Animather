# 13 — Persistence

Today everything lives in process memory. The important thing is that
it lives behind the *right interfaces*, so swapping in Redis / Postgres
later means writing new implementations and nothing else changes.

## The repositories

All implementations sit under
[`Animather.Infrastructure/Persistence/`](../src/server/Animather.Infrastructure/Persistence)
and satisfy interfaces declared in `Animather.Domain/Repositories/`.

| Repository | Interface | Backing store |
|---|---|---|
| Players | `IPlayerRepository` | `ConcurrentDictionary<string, Player>` |
| Agents | `IAgentRepository` | `ConcurrentDictionary<string, Agent>` |
| World | `IWorldRepository` | `ConcurrentDictionary<(int X, int Y), Tile>` |
| Action queue | `IActionQueue<ActionCommand>` | `ConcurrentQueue<(AgentId, ActionCommand)>` |

Each repository offers the minimum API the services need — no LINQ
escape hatches, no broad `Query()` methods. If you need something new,
add it to the interface so that every future backend has to implement
it too.

## Why `Concurrent*` *and* a UnitOfWork?

The concurrent collections make read-only access from HTTP handlers
(`/api/world/chunk`, `/api/me`) safe without coordination. They do
**not** make multi-step mutations safe. That's what `InMemoryUnitOfWork`
is for.

## `InMemoryUnitOfWork` — the big lock

[`InMemoryUnitOfWork.cs`](../src/server/Animather.Infrastructure/Persistence/InMemoryUnitOfWork.cs):

```csharp
private readonly Lock _lock = new();

public void Execute(Action work)
{
    lock (_lock) { work(); }
}

public T Execute<T>(Func<T> work)
{
    lock (_lock) { return work(); }
}
```

A single process-wide `Lock` (C# 13's `System.Threading.Lock`). Every
mutating service wraps its body in `_unitOfWork.Execute(() => ...)`:

- `GameTickService.ProcessTick` — the whole tick.
- `PlayerService.Register` — reserving a base zone.
- `AgentService.RegisterAgent` / `Deploy` / `QueueAction` — spawning,
  respawning, queueing.

Because the tick and player mutations share the same lock, they cannot
interleave. A player cannot queue an action partway through tick
processing; a tick cannot observe a half-registered player.

Reads (chunks, leaderboard, `/api/me`) do **not** take the lock. They
may observe a tile mid-tick. That's acceptable — spectator UX doesn't
care about strict snapshots, and the next broadcast fixes it.

## `AtomicTickClock`

[`AtomicTickClock.cs`](../src/server/Animather.Infrastructure/Persistence/AtomicTickClock.cs)
is the single source of truth for the current tick number:

- `CurrentTick` → `Volatile.Read(ref _tick)` — safe lockless read.
- `Advance()` → `Interlocked.Increment(ref _tick)` — atomic bump,
  returns new value.

`GameTickService.ProcessTick` calls `Advance()` first thing inside the
unit-of-work block, so tick numbers are consistent with the state they
describe.

## The action queue

[`InMemoryActionQueue<T>`](../src/server/Animather.Infrastructure/Persistence/InMemoryActionQueue.cs):

- `Enqueue(agentId, command)` — called by `AgentService.QueueAction`
  after validation.
- `DrainAll()` — yields every queued `(agentId, command)` and empties the
  queue. Called once per tick at the top of `ProcessTick`.

FIFO order. No per-agent dedup — if a bot submits three moves between
ticks, all three execute this tick (but agents only get one position
update per action; subsequent moves still roll through the rules).

## `GameLoopHostedService`

[`GameLoopHostedService.cs`](../src/server/Animather.Infrastructure/Hosting/GameLoopHostedService.cs)
is the thing that actually *makes time pass*:

- Resolves the configured interval from appsettings:
  `Animather:Tick:IntervalMs` (default 1000 ms).
- In `StartAsync`, generates the initial map via `IMapGenerator.Generate`
  once, then records `mapGenerated = true` (surfaces on `/api/health`).
- In `ExecuteAsync`, opens a `PeriodicTimer` and loops:
  1. `result = _tick.ProcessTick()`.
  2. `await _broadcaster.BroadcastTickAsync(result)`.
  3. Log tick metrics.

On shutdown it disposes the timer — ticks stop, but in-memory state
vanishes with the process. Bot players and agents are cleared on every
restart. That's by design for now.

## How to swap in Redis/Postgres

The hard migration is not "implement four interfaces". The hard part
is:

- Replacing `InMemoryUnitOfWork` with **transactional semantics** in the
  new store. A Postgres-backed version would use a transaction; a Redis
  one would use `MULTI`/`EXEC` plus optimistic lock keys.
- Deciding whether the world is stored **row-per-tile** (good for chunk
  queries, bad for full-map reads) or as a **compressed blob** (opposite
  trade-off).
- Serializing `Tile.Salvage` and `Tile.Structure` cleanly since both are
  optional nested types.

That's a real project; it's not on today's roadmap. The important thing
is the surface — as long as the interfaces don't leak transport or
storage specifics, the migration is mechanical.
