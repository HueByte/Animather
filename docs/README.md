# Animather — developer docs

You got lost because the server grew a lot of moving parts in a hurry.
These docs re-ground you. Each one is short: what a system does, where
the code lives, the numbers that matter, and the gotchas.

## Read in this order

1. [Architecture](01-architecture.md) — the four projects and the rule that
   keeps them clean.
2. [Tick loop](02-tick-loop.md) — the heart. Everything below is a phase of
   this loop. If you understand this one, nothing else surprises you.
3. [World & map](03-world-and-map.md) — tiles, terrain, chunks, how the map
   is generated.
4. [Players & bases](04-players-and-bases.md) — what a player is, how they
   get a base zone, what starts in the wallet.
5. [Agent lifecycle](05-agents-lifecycle.md) — spawn cost, spawn cooldown,
   spawn protection, deploy, death.
6. [Actions](06-actions.md) — every action type, validation, effects.
7. [Territory](07-territory.md) — tile strength, flipping, base locks, decay.
8. [Combat & salvage](08-combat-and-salvage.md) — attack flow, friendly-fire
   guard, death drops, BCore salvage.
9. [Economy](09-economy.md) — BCores wallet, income, upkeep, spawn cost.
10. [Loot](10-loot.md) — ResourceNode spawns, pickup/drop.
11. [API & auth](11-api-and-auth.md) — endpoints, API key middleware.
12. [Broadcasting](12-broadcasting.md) — SignalR hub, spectator flow.
13. [Persistence](13-persistence.md) — in-memory repos, UnitOfWork lock.
14. [Client rendering](14-client-rendering.md) — Three.js layers, label
    overlays, per-player colour.

## Where to look first when something breaks

| Symptom | Read |
|---|---|
| "Bot can't spawn" | [05](05-agents-lifecycle.md), [09](09-economy.md) |
| "Bot's attacks do nothing" | [06](06-actions.md), [08](08-combat-and-salvage.md) |
| "Score doesn't match tiles I own" | [07](07-territory.md), [09](09-economy.md) |
| "My tile keeps changing owner" | [07](07-territory.md) |
| "API returns 401" | [11](11-api-and-auth.md) |
| "Spectator shows nothing / stale" | [12](12-broadcasting.md), [14](14-client-rendering.md) |
| "Tick loop hangs" | [02](02-tick-loop.md), [13](13-persistence.md) |

## Conventions used in these docs

- File references look like [`GameTickService.cs:40`](../src/server/Animather.Application/Services/GameTickService.cs#L40) and should be clickable in your IDE.
- Numbers (HP, costs, intervals) always cite the constant that defines them.
- "Tick" means one execution of `GameTickService.ProcessTick()`. Default cadence is 1000 ms, configurable via `Animather:Tick:IntervalMs` in appsettings.
- "Owner" means a player ID. Tiles, agents, structures, and salvage all have an owner.
