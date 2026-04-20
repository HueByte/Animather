using Animather.Application.Abstractions;
using Animather.Application.Dto;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Enums;
using Animather.Domain.Repositories;
using Animather.Domain.ValueObjects;

namespace Animather.Application.Services;

public class GameTickService : IGameTickService
{
    private readonly IPlayerRepository _players;
    private readonly IAgentRepository _agents;
    private readonly IWorldRepository _world;
    private readonly IActionQueue<ActionCommand> _actions;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITickClock _clock;
    private readonly IMapGenerator _mapGenerator;

    public GameTickService(
        IPlayerRepository players,
        IAgentRepository agents,
        IWorldRepository world,
        IActionQueue<ActionCommand> actions,
        IUnitOfWork unitOfWork,
        ITickClock clock,
        IMapGenerator mapGenerator)
    {
        _players = players;
        _agents = agents;
        _world = world;
        _actions = actions;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _mapGenerator = mapGenerator;
    }

    public GameTickResult ProcessTick() =>
        _unitOfWork.Execute(() =>
        {
            var tickNumber = _clock.Advance();
            var result = new GameTickResult { TickNumber = tickNumber };
            var changed = new HashSet<Position>();

            var actions = _actions.DrainAll();

            foreach (var (agentId, action) in actions)
                if (action.Type == ActionType.Move)
                    ProcessMove(agentId, action, tickNumber, result, changed);

            foreach (var (agentId, action) in actions)
                if (action.Type == ActionType.Attack)
                    ProcessAttack(agentId, action, tickNumber, result, changed);

            foreach (var (agentId, action) in actions)
            {
                switch (action.Type)
                {
                    case ActionType.Pickup:
                        ProcessPickup(agentId, result, changed);
                        break;
                    case ActionType.Drop:
                        ProcessDrop(agentId, action, result, changed);
                        break;
                    case ActionType.Build:
                        ProcessBuild(agentId, action, result, changed);
                        break;
                    case ActionType.Signal:
                        result.Events.Add($"Agent {agentId} signals: {action.Payload}");
                        break;
                }
            }

            CollectSalvage(result, changed);
            RegenerateHp(tickNumber);
            EvaporateSalvage(tickNumber, changed);
            DecayTiles(tickNumber, changed);

            var ownership = ComputeOwnershipStats();

            ApplyIncome(ownership);
            ApplyUpkeep(tickNumber, result, changed);

            _mapGenerator.SpawnLoot(_world);

            UpdateScores(ownership);
            BuildResultPayload(result, changed, tickNumber);

            return result;
        });

    private void ProcessMove(string agentId, ActionCommand action, int tickNumber, GameTickResult result, HashSet<Position> changed)
    {
        var agent = _agents.GetById(agentId);
        if (agent is null || agent.Status == AgentStatus.Dead) return;

        var (dx, dy) = Direction.Parse(action.Direction);
        if (dx == 0 && dy == 0) return;

        var target = new Position(agent.X + dx, agent.Y + dy);
        if (!_world.InBounds(target)) return;

        var targetTile = _world.GetTile(target);
        if (targetTile is null) return;
        if (targetTile.Terrain == TerrainType.Mountain || targetTile.AgentId is not null) return;

        var oldPos = new Position(agent.X, agent.Y);
        var oldTile = _world.GetTile(oldPos);
        if (oldTile is not null)
        {
            oldTile.AgentId = null;
            changed.Add(oldPos);
        }

        agent.X = target.X;
        agent.Y = target.Y;
        targetTile.AgentId = agentId;

        if (targetTile.OwnerId is null)
        {
            targetTile.OwnerId = agent.OwnerId;
            targetTile.Strength = WorldConfig.MinTileStrength;
        }
        else if (targetTile.OwnerId == agent.OwnerId)
        {
            if (!targetTile.IsBaseLocked && targetTile.Strength < WorldConfig.MaxTileStrength)
                targetTile.Strength = Math.Min(WorldConfig.MaxTileStrength, targetTile.Strength + 1);
        }
        else
        {
            if (!targetTile.IsBaseLocked)
            {
                targetTile.Strength -= 1;
                if (targetTile.Strength <= 0)
                {
                    targetTile.OwnerId = agent.OwnerId;
                    targetTile.Strength = WorldConfig.MinTileStrength;
                }
            }
        }

        if (targetTile.OwnerId == agent.OwnerId)
            targetTile.LastFriendlyVisitTick = tickNumber;

        agent.LastMovedTick = tickNumber;
        changed.Add(target);

        result.Events.Add($"Agent {agentId} moved to ({target.X},{target.Y})");
    }

    private void ProcessAttack(string agentId, ActionCommand action, int tickNumber, GameTickResult result, HashSet<Position> changed)
    {
        var attacker = _agents.GetById(agentId);
        if (attacker is null || attacker.Status == AgentStatus.Dead) return;

        var targetId = action.TargetAgentId ?? action.TargetId;
        if (targetId is null) return;

        var target = _agents.GetById(targetId);
        if (target is null || target.Status == AgentStatus.Dead) return;

        if (target.OwnerId == attacker.OwnerId) return;

        var dist = new Position(attacker.X, attacker.Y).ManhattanDistanceTo(new Position(target.X, target.Y));
        if (dist > 1) return;

        if (attacker.IsSpawnProtected(tickNumber) || target.IsSpawnProtected(tickNumber))
        {
            result.Events.Add($"Agent {agentId} tried to attack {targetId} but spawn protection blocked it");
            return;
        }

        target.Hp -= attacker.Attack;
        attacker.LastAttackedTick = tickNumber;
        result.Events.Add($"Agent {agentId} attacked {targetId} for {attacker.Attack} damage (HP: {target.Hp})");

        if (target.Hp <= 0)
        {
            target.Status = AgentStatus.Dead;
            var pos = new Position(target.X, target.Y);
            var tile = _world.GetTile(pos);
            if (tile is not null)
            {
                tile.AgentId = null;
                tile.Loot.AddRange(target.Inventory);
                target.Inventory.Clear();
                tile.Salvage = new SalvageMarker
                {
                    BCoreValue = (int)Math.Floor(target.SpawnCost * WorldConfig.SalvagePercent),
                    DroppedAtTick = tickNumber
                };
                changed.Add(pos);
            }
            result.Events.Add($"Agent {targetId} was destroyed!");
        }
    }

    private void ProcessPickup(string agentId, GameTickResult result, HashSet<Position> changed)
    {
        var agent = _agents.GetById(agentId);
        if (agent is null || agent.Status == AgentStatus.Dead) return;

        var pos = new Position(agent.X, agent.Y);
        var tile = _world.GetTile(pos);
        if (tile is null || tile.Loot.Count == 0) return;

        var item = tile.Loot[0];
        tile.Loot.RemoveAt(0);
        agent.Inventory.Add(item);
        changed.Add(pos);
        result.Events.Add($"Agent {agentId} picked up {item.Name}");
    }

    private void ProcessDrop(string agentId, ActionCommand action, GameTickResult result, HashSet<Position> changed)
    {
        var agent = _agents.GetById(agentId);
        if (agent is null || agent.Status == AgentStatus.Dead) return;

        var item = action.ItemId is not null
            ? agent.Inventory.FirstOrDefault(i => i.Id == action.ItemId)
            : agent.Inventory.FirstOrDefault();
        if (item is null) return;

        agent.Inventory.Remove(item);
        var pos = new Position(agent.X, agent.Y);
        var tile = _world.GetTile(pos);
        if (tile is not null)
        {
            tile.Loot.Add(item);
            changed.Add(pos);
        }
        result.Events.Add($"Agent {agentId} dropped {item.Name}");
    }

    private void ProcessBuild(string agentId, ActionCommand action, GameTickResult result, HashSet<Position> changed)
    {
        var agent = _agents.GetById(agentId);
        if (agent is null || agent.Status == AgentStatus.Dead) return;

        var pos = new Position(agent.X, agent.Y);
        var tile = _world.GetTile(pos);
        if (tile is null || tile.Structure is not null) return;

        var structureType = action.StructureType ?? StructureType.Wall;
        tile.Structure = new Structure
        {
            Type = structureType,
            OwnerId = agent.OwnerId
        };
        changed.Add(pos);
        result.Events.Add($"Agent {agentId} built {structureType} at ({pos.X},{pos.Y})");
    }

    private void CollectSalvage(GameTickResult result, HashSet<Position> changed)
    {
        foreach (var agent in _agents.All())
        {
            if (agent.Status == AgentStatus.Dead) continue;

            var pos = new Position(agent.X, agent.Y);
            var tile = _world.GetTile(pos);
            if (tile?.Salvage is null) continue;

            var owner = _players.GetById(agent.OwnerId);
            if (owner is null) continue;

            var value = tile.Salvage.BCoreValue;
            owner.WalletBalance += value;
            tile.Salvage = null;
            changed.Add(pos);
            result.Events.Add($"Agent {agent.Id} collected {value} BCores salvage");
        }
    }

    private void RegenerateHp(int tickNumber)
    {
        foreach (var agent in _agents.All())
        {
            if (agent.Status == AgentStatus.Dead) continue;
            if (agent.LastMovedTick == tickNumber || agent.LastAttackedTick == tickNumber) continue;
            if (agent.Hp >= WorldConfig.MaxAgentHp) continue;

            var tile = _world.GetTile(new Position(agent.X, agent.Y));
            if (tile is null || tile.OwnerId != agent.OwnerId) continue;

            agent.Hp = Math.Min(WorldConfig.MaxAgentHp, agent.Hp + WorldConfig.HpRegenPerTick);
        }
    }

    private void EvaporateSalvage(int tickNumber, HashSet<Position> changed)
    {
        foreach (var tile in _world.AllTiles())
        {
            if (tile.Salvage is null) continue;
            if (tickNumber - tile.Salvage.DroppedAtTick < WorldConfig.SalvageEvaporateTicks) continue;

            tile.Salvage = null;
            changed.Add(new Position(tile.X, tile.Y));
        }
    }

    private void DecayTiles(int tickNumber, HashSet<Position> changed)
    {
        foreach (var tile in _world.AllTiles())
        {
            if (tile.OwnerId is null) continue;
            if (tile.IsBaseLocked) continue;
            if (tile.Strength <= WorldConfig.MinTileStrength) continue;
            if (tickNumber - tile.LastFriendlyVisitTick < WorldConfig.TileDecayWindowTicks) continue;

            tile.Strength -= 1;
            tile.LastFriendlyVisitTick = tickNumber;
            changed.Add(new Position(tile.X, tile.Y));
        }
    }

    private sealed class OwnershipStat
    {
        public int Count;
        public int StrengthSum;
        public bool OwnsBase;
    }

    private Dictionary<string, OwnershipStat> ComputeOwnershipStats()
    {
        var stats = new Dictionary<string, OwnershipStat>();
        var bases = new Dictionary<(int X, int Y), string>();
        foreach (var p in _players.All())
            bases[(p.BaseX, p.BaseY)] = p.Id;

        foreach (var tile in _world.AllTiles())
        {
            if (tile.OwnerId is null) continue;

            if (!stats.TryGetValue(tile.OwnerId, out var stat))
            {
                stat = new OwnershipStat();
                stats[tile.OwnerId] = stat;
            }

            stat.Count++;
            stat.StrengthSum += tile.Strength;

            if (bases.TryGetValue((tile.X, tile.Y), out var baseOwner) && baseOwner == tile.OwnerId)
                stat.OwnsBase = true;
        }

        return stats;
    }

    private void ApplyIncome(Dictionary<string, OwnershipStat> ownership)
    {
        foreach (var player in _players.All())
        {
            ownership.TryGetValue(player.Id, out var stat);
            var count = stat?.Count ?? 0;
            var hasBase = stat?.OwnsBase ?? false;

            var income = (hasBase ? WorldConfig.BaseTileIncomePerTick : 0)
                + count * WorldConfig.OwnedTileIncomePerTick;
            player.WalletBalance += income;
        }
    }

    private void ApplyUpkeep(int tickNumber, GameTickResult result, HashSet<Position> changed)
    {
        if (tickNumber <= 0) return;
        if (tickNumber % WorldConfig.UpkeepIntervalTicks != 0) return;

        foreach (var player in _players.All())
        {
            var aliveAgents = _agents.ByOwner(player.Id)
                .Where(a => a.Status != AgentStatus.Dead)
                .OrderBy(a => a.SpawnTick)
                .ToList();

            var debit = aliveAgents.Count * WorldConfig.UpkeepCostPerAgent;

            while (debit > 0 && aliveAgents.Count > 0 && Math.Floor(player.WalletBalance) < debit)
            {
                var victim = aliveAgents[0];
                victim.Status = AgentStatus.Dead;

                var pos = new Position(victim.X, victim.Y);
                var tile = _world.GetTile(pos);
                if (tile is not null && tile.AgentId == victim.Id)
                {
                    tile.AgentId = null;
                    changed.Add(pos);
                }

                result.Events.Add($"Agent {victim.Id} self-destructed: upkeep");
                aliveAgents.RemoveAt(0);
                debit = aliveAgents.Count * WorldConfig.UpkeepCostPerAgent;
            }

            player.WalletBalance -= debit;
        }
    }

    private void UpdateScores(Dictionary<string, OwnershipStat> ownership)
    {
        foreach (var player in _players.All())
        {
            ownership.TryGetValue(player.Id, out var stat);
            var count = stat?.Count ?? 0;
            var strengthSum = stat?.StrengthSum ?? 0;

            player.OwnedTileCount = count;
            player.Score = strengthSum + (int)Math.Floor(player.WalletBalance);
        }
    }

    private void BuildResultPayload(GameTickResult result, HashSet<Position> changed, int tickNumber)
    {
        foreach (var pos in changed)
        {
            var tile = _world.GetTile(pos);
            if (tile is null) continue;

            result.ChangedTiles.Add(new TickTile
            {
                X = pos.X,
                Y = pos.Y,
                Terrain = (int)tile.Terrain,
                OwnerId = tile.OwnerId,
                AgentId = tile.AgentId,
                Strength = tile.Strength,
                IsBaseLocked = tile.IsBaseLocked,
                Loot = tile.Loot,
                Structure = tile.Structure,
                Salvage = tile.Salvage is null
                    ? null
                    : new TickSalvage(
                        tile.Salvage.BCoreValue,
                        tile.Salvage.DroppedAtTick,
                        tile.Salvage.DroppedAtTick + WorldConfig.SalvageEvaporateTicks)
            });
        }

        foreach (var agent in _agents.All())
        {
            if (agent.Status == AgentStatus.Dead) continue;

            result.Agents.Add(new TickAgent
            {
                Id = agent.Id,
                OwnerId = agent.OwnerId,
                Name = agent.Name,
                X = agent.X,
                Y = agent.Y,
                Hp = agent.Hp,
                Version = agent.Version,
                Status = agent.Status.ToString(),
                SpawnProtected = agent.IsSpawnProtected(tickNumber),
                SpawnProtectionEndsAtTick = agent.SpawnProtectionEndsAtTick
            });
        }
    }
}
