# 01 — Architecture

Four .NET projects, Onion style. Dependencies point **inward** only.
Any outward reference is a bug.

```
┌───────────────────────────────────────────────────────┐
│  Api          (HTTP, SignalR, DI composition root)    │
│   └─▶ Infrastructure                                  │
│         └─▶ Application                               │
│                └─▶ Domain   (no references)           │
└───────────────────────────────────────────────────────┘
```

## What lives where

| Project | Purpose | Reference rule |
|---|---|---|
| **Animather.Domain** | Entities (`Agent`, `Player`, `Tile`, `LootItem`, `Structure`, `SalvageMarker`), enums, value objects, repository *interfaces*, `WorldConfig` constants. | References nothing. |
| **Animather.Application** | Use cases (`PlayerService`, `AgentService`, `GameTickService`, `WorldQueryService`), DTOs, ports (`IGameBroadcaster`, `IMapGenerator`). | References Domain only. |
| **Animather.Infrastructure** | In-memory repositories, `AtomicTickClock`, `InMemoryUnitOfWork`, `ValueNoiseMapGenerator`, `GameLoopHostedService`. | References Domain + Application. |
| **Animather.Api** | Controllers, `GameHub`, `SignalRGameBroadcaster`, `ApiKeyMiddleware`, request DTOs, `Program.cs`. | References all three. |

The rule is enforced by project references in the csproj files and by the
presence of shared [`Directory.Build.props`](../src/server/Directory.Build.props)
which sets `TargetFramework=net10.0`, `Nullable=enable`, `ImplicitUsings=enable`
for every project.

## The composition root

[`Program.cs`](../src/server/Animather.Api/Program.cs) wires everything
together. Two extension methods do the heavy lifting:

- [`AddAnimatherApplication()`](../src/server/Animather.Application/DependencyInjection/ApplicationServiceCollectionExtensions.cs) — registers the four use-case services as singletons.
- [`AddAnimatherInfrastructure()`](../src/server/Animather.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs) — registers repositories, the tick clock, the map generator, and the `GameLoopHostedService` that drives the tick.

`Program.cs` itself registers the transport bits (CORS, SignalR, controllers)
and binds `IGameBroadcaster` to `SignalRGameBroadcaster` as a singleton
because it forwards tick results to all connected clients.

## Why Onion here?

Swapping in Postgres or Redis later means writing new implementations of
`IPlayerRepository`, `IAgentRepository`, `IWorldRepository`, `IActionQueue<T>`,
`IUnitOfWork` — *and nothing else*. Gameplay rules never touch persistence or
transport, so they can't accidentally depend on them.

If you ever find yourself wanting to use `HttpContext` or `Microsoft.AspNetCore.*`
from inside Application or Domain, stop. That's the signal you're putting
logic in the wrong layer.

## Key abstractions you'll see everywhere

- **`IUnitOfWork`** — wraps a block of work in a lock. Every mutation goes
  through `_unitOfWork.Execute(() => ...)`. See [13 — Persistence](13-persistence.md).
- **`ITickClock`** — monotonic tick counter. `CurrentTick` reads, `Advance()`
  bumps. Backed by `Interlocked.Increment`.
- **`IActionQueue<ActionCommand>`** — FIFO queue the API pushes into and the
  tick loop drains. See [06 — Actions](06-actions.md).
- **`IGameBroadcaster`** — one method, `BroadcastTickAsync`. Implemented by
  SignalR. See [12 — Broadcasting](12-broadcasting.md).
- **`IMapGenerator`** — generates the map once on startup and spawns loot
  every tick. See [03 — World & map](03-world-and-map.md).
