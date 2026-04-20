# 12 — Broadcasting (SignalR)

The spectator client doesn't poll — it subscribes to a SignalR hub and
receives tick diffs as they happen.

## The pipeline

```
 GameTickService.ProcessTick   produces  GameTickResult
         │
         ▼
 GameLoopHostedService         calls     IGameBroadcaster.BroadcastTickAsync
         │
         ▼
 SignalRGameBroadcaster        sends     "TickResult" to spectator group
         │
         ▼
 GameHub clients               receive   TickResult event
         │
         ▼
 client gameConnection.ts      forwards  to App + MapRenderer.applyTick
```

The Application layer never sees SignalR — it only knows
`IGameBroadcaster`. The implementation is Api-side because SignalR is a
transport concern.

## The hub

[`GameHub`](../src/server/Animather.Api/Hubs/GameHub.cs) is a very thin
wrapper:

- Mapped at `/hubs/game` in `Program.cs`.
- Exposes three RPC-style methods the client can call:
  - `JoinSpectator()` / `JoinSpectators()` — adds the connection to a
    group named `"spectator"`.
  - `LeaveSpectator()` — removes it.
- No server→client method declarations; we just push `"TickResult"`
  events to the group.

## The broadcaster

[`SignalRGameBroadcaster`](../src/server/Animather.Api/Hubs/SignalRGameBroadcaster.cs)
implements `IGameBroadcaster`. Its only method:

```csharp
public Task BroadcastTickAsync(GameTickResult result) =>
    _hubContext.Clients
        .Group(GameHub.SpectatorGroup)
        .SendAsync("TickResult", result);
```

Registered as a **singleton** in `Program.cs` so it shares one
`IHubContext<GameHub>` and broadcasts survive across ticks.

## What gets sent each tick

`GameTickResult` has:

- `TickNumber` — monotonic.
- `ChangedTiles` — only tiles mutated this tick. Empty on a quiet tick.
- `Agents` — full live-agent snapshot. Not a diff; the client
  recomputes its agent layer from this.
- `Events` — log lines.

Because `ChangedTiles` is a diff and `Agents` is a full snapshot, payload
size stays reasonable even after hours of play — the 40 000-tile map is
never re-sent on tick, only at initial load via `/api/world`.

## Client side — joining

[`services/gameConnection.ts`](../src/client/src/services/gameConnection.ts)
handles the connection lifecycle:

1. Builds a `HubConnectionBuilder` against `/hubs/game` (Vite proxies
   `/hubs` → `:5000` in dev).
2. On `start()`, invokes `JoinSpectators`.
3. Registers a handler on `"TickResult"` that fans out to the app-level
   callback.

`App.tsx` calls `onTickResult((tick) => mapHandleRef.current?.applyTick(tick))`
to push updates into the renderer.

## Auth — or the lack of it

Spectating is open. The middleware whitelists `/hubs/` (see
[11 — API & auth](11-api-and-auth.md)), so anyone who can reach the
hub can watch the game. This is intentional — the server is supposed
to be a public spectator surface.

If you ever need private hubs (e.g., per-player command streams), that's
where you'd bolt on auth: either accept the API key via query string on
the hub URL, or validate it inside a hub filter and scope the group name
to the player ID.

## Gotchas

- **Don't call `BroadcastTickAsync` from anywhere except the tick loop.**
  The payload is a snapshot of tick state; sending it mid-mutation would
  serialize partially-updated tiles.
- Broadcast runs *after* the `UnitOfWork` lock releases. That means by
  the time the payload is over the wire, the server is happy to start
  the next tick — broadcasts never gate gameplay.
- SignalR retries dropped connections automatically; the client
  `gameConnection` logs reconnect state and flips the UI indicator.
  A `applyTick` that arrives for a tick the client has already seen
  (from a reconnect re-send) is idempotent — tiles get overwritten,
  agents get re-set.
