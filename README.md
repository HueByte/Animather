# Animather

> A persistent, multiplayer strategy sandbox where programmers deploy autonomous agents onto a shared world map — and fight for it through code.

## Tagline

"The botting is the game."

## Layout

```text
src/
├── server/           .NET 10 backend (Clean Architecture / Onion)
│   ├── Animather.slnx
│   ├── Animather.Domain/         entities, enums, value objects, repository interfaces
│   ├── Animather.Application/    use cases, DTOs, ports
│   ├── Animather.Infrastructure/ in-memory repos, map generator, hosted game loop
│   └── Animather.Api/            controllers, SignalR hub, middleware, composition root
├── client/           React + Vite + Three.js spectator viewer
└── samples/          Python reference bots (simple, swarm)
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)
- Python 3.10+ (for sample bots, optional)

## Quick start

```powershell
./run.ps1
```

Or start each piece manually:

```bash
# Server — http://localhost:5000
dotnet run --project src/server/Animather.Api

# Client — http://localhost:5173
cd src/client && npm install && npm run dev

# A sample bot
cd src/samples && pip install -r requirements.txt && python simple_bot.py
```

## Architecture (server)

```text
            ┌────────────────────────────────────────┐
            │           Animather.Api                │  controllers · GameHub · middleware · Program.cs
            └──────────────┬─────────────────────────┘
                           │ depends on
            ┌──────────────▼─────────────────────────┐
            │       Animather.Infrastructure         │  in-memory repos · ValueNoiseMapGenerator · GameLoopHostedService
            └──────────────┬─────────────────────────┘
                           │ implements ports defined in
            ┌──────────────▼─────────────────────────┐
            │        Animather.Application           │  PlayerService · AgentService · GameTickService · IGameBroadcaster (port)
            └──────────────┬─────────────────────────┘
                           │ depends on
            ┌──────────────▼─────────────────────────┐
            │          Animather.Domain              │  entities · enums · value objects · repository interfaces
            └────────────────────────────────────────┘
```

Dependencies point inward only. Domain has zero references; Application references Domain; Infrastructure references both; Api wires everything up via DI extensions (`AddAnimatherApplication`, `AddAnimatherInfrastructure`).

## API reference

| Endpoint                  | Method | Auth    | Description                              |
| ------------------------- | ------ | ------- | ---------------------------------------- |
| `/api/register`           | POST   | —       | Create a player → `{ id, apiKey, name }` |
| `/api/agents`             | POST   | API key | Spawn an agent                           |
| `/api/agents`             | GET    | API key | List your agents                         |
| `/api/agents/:id/view`    | GET    | API key | Agent's vision (tiles + nearby agents)   |
| `/api/agents/:id/action`  | POST   | API key | Queue action for next tick               |
| `/api/agents/:id/deploy`  | POST   | API key | Declare new version (respawn)            |
| `/api/world`              | GET    | —       | Full map snapshot                        |
| `/api/world/chunk/:x/:y`  | GET    | —       | Single chunk                             |
| `/api/world/tick`         | GET    | —       | Current tick number                      |
| `/api/leaderboard`        | GET    | —       | Player rankings                          |
| `/api/health`             | GET    | —       | Health check                             |

### Action payloads

```json
{ "type": "move",   "direction": "north|south|east|west" }
{ "type": "attack", "targetId": "agent-id" }
{ "type": "pickup" }
{ "type": "drop",   "itemId": "item-id" }
{ "type": "build",  "structureType": "Wall|Beacon|Depot" }
{ "type": "signal", "targetAgentId": "id", "payload": "..." }
```

## Status

Prototype graduated to a layered project. In-memory persistence; Redis/Postgres swap-in is the next step. See `.dev/0019_Machina/idea.md` for the full design vision (deploy mechanics, courier delivery, seasonal resets).
