using Animather.Application.Dto;
using Animather.Domain.Entities;

namespace Animather.Application.Services;

public interface IWorldQueryService
{
    int CurrentTick { get; }
    int PlayerCount { get; }
    int AgentCount { get; }
    bool MapGenerated { get; }

    int MapWidth { get; }
    int MapHeight { get; }

    IReadOnlyList<Tile> GetChunk(int chunkX, int chunkY);
    IEnumerable<Tile> AllTiles();
    IReadOnlyList<LeaderboardEntry> GetLeaderboard();
    PlayerStateDto? GetPlayerState(string playerId);
}
