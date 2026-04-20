using Animather.Application.Dto;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Enums;
using Animather.Domain.Repositories;
using Animather.Domain.ValueObjects;

namespace Animather.Application.Services;

public class AgentService : IAgentService
{
    private static readonly (int dx, int dy)[] SpawnOrder =
    {
        (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, 0)
    };

    private readonly IPlayerRepository _players;
    private readonly IAgentRepository _agents;
    private readonly IWorldRepository _world;
    private readonly IActionQueue<ActionCommand> _actions;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITickClock _clock;

    public AgentService(
        IPlayerRepository players,
        IAgentRepository agents,
        IWorldRepository world,
        IActionQueue<ActionCommand> actions,
        IUnitOfWork unitOfWork,
        ITickClock clock)
    {
        _players = players;
        _agents = agents;
        _world = world;
        _actions = actions;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public Result<Agent> RegisterAgent(string playerId, string name) =>
        _unitOfWork.Execute(() =>
        {
            var player = _players.GetById(playerId);
            if (player is null) return Result<Agent>.Failure("Player not found");

            var aliveCount = _agents.ByOwner(playerId).Count(a => a.Status != AgentStatus.Dead);

            var slotCap = Math.Min(
                WorldConfig.BaseSlotCount + player.OwnedTileCount / WorldConfig.TilesPerExtraSlot,
                WorldConfig.MaxSlots);

            if (aliveCount >= slotCap)
                return Result<Agent>.Failure($"Slot cap reached ({aliveCount}/{slotCap})");

            if (_clock.CurrentTick < player.SpawnCooldownEndsAtTick)
                return Result<Agent>.Failure($"Spawn cooldown active until tick {player.SpawnCooldownEndsAtTick}");

            var cost = WorldConfig.SpawnCostMultiplier * aliveCount;
            if (Math.Floor(player.WalletBalance) < cost)
                return Result<Agent>.Failure($"Insufficient BCores (need {cost}, have {(int)Math.Floor(player.WalletBalance)})");

            Tile? spawnTile = null;
            foreach (var (dx, dy) in SpawnOrder)
            {
                var candidate = _world.GetTile(new Position(player.BaseX + dx, player.BaseY + dy));
                if (candidate is null) continue;
                if (candidate.Terrain == TerrainType.Mountain) continue;
                if (candidate.AgentId is not null) continue;
                spawnTile = candidate;
                break;
            }

            if (spawnTile is null)
                return Result<Agent>.Failure("Base zone full");

            player.WalletBalance -= cost;
            player.SpawnCooldownEndsAtTick = _clock.CurrentTick + WorldConfig.SpawnCooldownTicks;

            var agent = new Agent
            {
                OwnerId = playerId,
                Name = name,
                X = spawnTile.X,
                Y = spawnTile.Y,
                SpawnX = spawnTile.X,
                SpawnY = spawnTile.Y,
                Status = AgentStatus.Active,
                SpawnTick = _clock.CurrentTick,
                SpawnCost = cost
            };

            _agents.Add(agent);
            player.AgentIds.Add(agent.Id);
            spawnTile.AgentId = agent.Id;
            return Result<Agent>.Success(agent);
        });

    public AgentView? GetAgentView(string agentId) =>
        _unitOfWork.Execute(() =>
        {
            var agent = _agents.GetById(agentId);
            if (agent is null || agent.Status == AgentStatus.Dead)
                return null;

            var tiles = new List<Tile>();
            var nearbyAgents = new List<Agent>();
            var seen = new HashSet<string>();
            var radius = agent.VisionRadius;
            var radiusSq = radius * radius;
            var halfRadiusSq = (radius / 2) * (radius / 2);

            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    var distSq = dx * dx + dy * dy;
                    if (distSq > radiusSq) continue;

                    var pos = new Position(agent.X + dx, agent.Y + dy);
                    var tile = _world.GetTile(pos);
                    if (tile is null) continue;

                    if (tile.Terrain == TerrainType.Forest && distSq > halfRadiusSq)
                        continue;

                    tiles.Add(tile);

                    if (tile.AgentId is not null && tile.AgentId != agentId && seen.Add(tile.AgentId))
                    {
                        var nearby = _agents.GetById(tile.AgentId);
                        if (nearby is not null) nearbyAgents.Add(nearby);
                    }
                }
            }

            return new AgentView(agent, tiles, nearbyAgents);
        });

    public string? QueueAction(string agentId, string playerId, ActionCommand command)
    {
        var agent = _agents.GetById(agentId);
        if (agent is null) return "Agent not found";
        if (agent.OwnerId != playerId) return "Not your agent";
        if (agent.Status == AgentStatus.Dead) return "Agent is dead";

        _actions.Enqueue(agentId, command);
        return null;
    }

    public Result<bool> Deploy(string agentId, string playerId, string? version) =>
        _unitOfWork.Execute(() =>
        {
            var agent = _agents.GetById(agentId);
            if (agent is null) return Result<bool>.Failure("Agent not found");
            if (agent.OwnerId != playerId) return Result<bool>.Failure("Not your agent");
            if (agent.Status == AgentStatus.Dead) return Result<bool>.Failure("Agent is dead");

            var current = _world.GetTile(new Position(agent.X, agent.Y));
            if (current is not null) current.AgentId = null;

            var spawn = _world.GetTile(new Position(agent.SpawnX, agent.SpawnY));
            if (spawn is not null)
            {
                if (spawn.AgentId is not null && spawn.AgentId != agentId)
                    return Result<bool>.Failure("Spawn point is occupied");

                spawn.AgentId = agent.Id;
            }

            agent.X = agent.SpawnX;
            agent.Y = agent.SpawnY;
            agent.Hp = WorldConfig.DefaultAgentHp;
            agent.Status = AgentStatus.Active;
            agent.Inventory.Clear();
            if (version is not null) agent.Version = version;

            return Result<bool>.Success(true);
        });
}
