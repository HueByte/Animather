using Animather.Application.Dto;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Enums;
using Animather.Domain.Repositories;
using Animather.Domain.ValueObjects;

namespace Animather.Application.Services;

public class WorldQueryService : IWorldQueryService
{
    private readonly IPlayerRepository _players;
    private readonly IAgentRepository _agents;
    private readonly IWorldRepository _world;
    private readonly ITickClock _clock;

    public WorldQueryService(
        IPlayerRepository players,
        IAgentRepository agents,
        IWorldRepository world,
        ITickClock clock)
    {
        _players = players;
        _agents = agents;
        _world = world;
        _clock = clock;
    }

    public int CurrentTick => _clock.CurrentTick;
    public int PlayerCount => _players.All().Count;
    public int AgentCount => _agents.All().Count;
    public bool MapGenerated => _world.IsGenerated;

    public int MapWidth => WorldConfig.MapWidth;
    public int MapHeight => WorldConfig.MapHeight;

    public IReadOnlyList<Tile> GetChunk(int chunkX, int chunkY) =>
        _world.Chunk(chunkX, chunkY, WorldConfig.ChunkSize).ToList();

    public IEnumerable<Tile> AllTiles() => _world.AllTiles();

    public IReadOnlyList<LeaderboardEntry> GetLeaderboard() => _players.All()
        .OrderByDescending(p => p.Score)
        .Select(p => new LeaderboardEntry(p.Id, p.Name, p.Score, p.AgentIds.Count))
        .ToList();

    public PlayerStateDto? GetPlayerState(string playerId)
    {
        var player = _players.GetById(playerId);
        if (player is null) return null;

        var aliveCount = _agents.ByOwner(playerId).Count(a => a.Status != AgentStatus.Dead);
        var slotCap = Math.Min(
            WorldConfig.BaseSlotCount + player.OwnedTileCount / WorldConfig.TilesPerExtraSlot,
            WorldConfig.MaxSlots);

        var baseTile = _world.GetTile(new Position(player.BaseX, player.BaseY));
        var ownsBase = baseTile?.OwnerId == player.Id;
        var incomePerTick = (ownsBase ? WorldConfig.BaseTileIncomePerTick : 0)
            + player.OwnedTileCount * WorldConfig.OwnedTileIncomePerTick;

        var spawnCooldownRemaining = Math.Max(0, player.SpawnCooldownEndsAtTick - _clock.CurrentTick);

        return new PlayerStateDto(
            player.Id,
            player.Name,
            player.WalletBalance,
            player.Score,
            player.BaseX,
            player.BaseY,
            player.OwnedTileCount,
            aliveCount,
            slotCap,
            player.SpawnCooldownEndsAtTick,
            spawnCooldownRemaining,
            incomePerTick,
            player.AgentIds.ToList());
    }
}
