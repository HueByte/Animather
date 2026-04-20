# 11 — API & auth

All HTTP lives under [`Animather.Api/Controllers/`](../src/server/Animather.Api/Controllers).
JSON is CamelCase; enums serialize as strings (set in `Program.cs`). Tick
integer on responses is the tick the action *will land on*, not the
current one.

## Endpoints

| Endpoint | Auth | Method | Body | Returns |
|---|---|---|---|---|
| `/api/register` | no | POST | `{ name }` | `{ id, apiKey, name, baseX, baseY }` |
| `/api/me` | yes | GET | — | `PlayerStateDto` |
| `/api/health` | no | GET | — | `{ status, tick, players, agents, mapGenerated }` |
| `/api/world` | no | GET | — | `{ width, height, tiles[] }` (full map) |
| `/api/world/state` | no | GET | — | Alias for `/api/world`. |
| `/api/world/chunk/{x}/{y}` | no | GET | — | `Tile[]` |
| `/api/world/tick` | no | GET | — | `{ tick }` |
| `/api/leaderboard` | no | GET | — | `LeaderboardEntry[]` |
| `/api/agents` | yes | POST | `{ name }` | `Agent` |
| `/api/agents` | yes | GET | — | `Agent[]` (your own) |
| `/api/agents/{id}/view` | yes | GET | — | `{ agent, tiles[], agents[] }` |
| `/api/agents/{id}/action` | yes | POST | `ActionCommand` | `{ queued: true, tick }` |
| `/api/agents/{id}/deploy` | yes | POST | `{ version? }` | `{ deployed: true }` |

Anonymous endpoints are explicitly whitelisted in the middleware — see below.

## Where each route lives

- [`RegisterController.cs`](../src/server/Animather.Api/Controllers/RegisterController.cs) — `/api/register`.
- [`MeController.cs`](../src/server/Animather.Api/Controllers/MeController.cs) — `/api/me`.
- [`WorldController.cs`](../src/server/Animather.Api/Controllers/WorldController.cs) — world/chunk/tick/leaderboard/health.
- [`AgentsController.cs`](../src/server/Animather.Api/Controllers/AgentsController.cs) — everything under `/api/agents`.

Each controller is a thin shell: pull the caller's `PlayerId` off the
base class, forward to the appropriate service, return `Ok` or
`BadRequest` based on the `Result<T>` pattern.

## Authentication: the API key

Every mutating endpoint expects a header:

```
X-API-Key: <32-hex-char GUID from /api/register>
```

The key is created once at registration:
`Player.ApiKey = Guid.NewGuid().ToString("N")`. It is not rotated. Losing
it locks you out of that player.

## The middleware pipeline

[`ApiKeyMiddleware`](../src/server/Animather.Api/Middleware/ApiKeyMiddleware.cs)
sits ahead of controllers. Logic:

1. If the request path matches an **anonymous** prefix, pass through.
   - `/api/register`
   - `/api/health`
   - `/api/world`
   - `/api/leaderboard`
   - `/hubs/`
2. Otherwise read `X-API-Key`:
   - Missing → `401 { error: "Missing X-API-Key header" }`.
   - Not found in repository → `401 { error: "Invalid API key" }`.
3. Stash the matching `Player.Id` in `HttpContext.Items["PlayerId"]` and continue.

Controllers reach it via [`AnimatherControllerBase.PlayerId`](../src/server/Animather.Api/Controllers/AnimatherControllerBase.cs):

```csharp
protected string PlayerId => (string)HttpContext.Items["PlayerId"]!;
```

## The `Result<T>` pattern at the API edge

Services return `Result<T>` (success value + optional error string).
Controllers convert:

```csharp
if (!result.IsSuccess) return BadRequest(new { error = result.Error });
return Ok(result.Value);
```

That means every 400 you see from a controller traces directly to a
service-layer failure with a human-readable message (e.g., `"Slot cap
reached"`, `"Spawn cooldown not met"`, `"Insufficient BCores"`).

## Tips for debugging

- Easy smoke: `curl http://localhost:5000/api/health`. No auth.
- Want to see a player's current state without touching code?
  `curl -H "X-API-Key: $KEY" http://localhost:5000/api/me`.
- Looking at *why* a spawn failed? The 400 body has `{ error: "..." }`.
  Tail your bot logs — they echo that string.
- Want to trace what a tick did? Watch `/api/world/tick` or the event
  stream from SignalR (see [12 — Broadcasting](12-broadcasting.md)).
