using Animather.Application.Dto;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Animather.Domain.Enums;
using Animather.Domain.Repositories;
using Animather.Domain.ValueObjects;

namespace Animather.Application.Services;

public class PlayerService : IPlayerService
{
    private static readonly (int dx, int dy)[] BaseZoneOffsets =
    {
        (0, 0), (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1)
    };

    private const int BasePlacementSampleSize = 200;

    private readonly IPlayerRepository _players;
    private readonly IWorldRepository _world;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITickClock _clock;
    private readonly Random _random = new();

    public PlayerService(
        IPlayerRepository players,
        IWorldRepository world,
        IUnitOfWork unitOfWork,
        ITickClock clock)
    {
        _players = players;
        _world = world;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public Result<Player> Register(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result<Player>.Failure("Name is required");

        return _unitOfWork.Execute(() =>
        {
            if (!_world.IsGenerated)
                return Result<Player>.Failure("World not ready");

            var candidates = _world.AllTiles()
                .Where(t => t.Terrain == TerrainType.Plains
                    && _world.InBounds(new Position(t.X - 1, t.Y - 1))
                    && _world.InBounds(new Position(t.X + 1, t.Y + 1)))
                .ToList();

            if (candidates.Count == 0)
                return Result<Player>.Failure("No valid base location");

            var existing = _players.All();
            var sampleCount = Math.Min(BasePlacementSampleSize, candidates.Count);

            Tile? best = null;
            var bestScore = double.NegativeInfinity;

            for (var i = 0; i < sampleCount; i++)
            {
                var idx = _random.Next(candidates.Count);
                var candidate = candidates[idx];

                double score;
                if (existing.Count == 0)
                {
                    score = double.MaxValue;
                }
                else
                {
                    score = double.MaxValue;
                    foreach (var p in existing)
                    {
                        var dist = Math.Abs(candidate.X - p.BaseX) + Math.Abs(candidate.Y - p.BaseY);
                        var weighted = dist / (1.0 + Math.Sqrt(p.Score));
                        if (weighted < score) score = weighted;
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best is null)
                return Result<Player>.Failure("No valid base location");

            var player = new Player
            {
                Name = name,
                WalletBalance = WorldConfig.StartingWallet,
                BaseX = best.X,
                BaseY = best.Y
            };

            foreach (var (dx, dy) in BaseZoneOffsets)
            {
                var tile = _world.GetTile(new Position(best.X + dx, best.Y + dy));
                if (tile is null) continue;
                tile.OwnerId = player.Id;
                tile.Strength = WorldConfig.BaseLockedStrength;
                tile.IsBaseLocked = true;
                tile.LastFriendlyVisitTick = _clock.CurrentTick;
            }

            _players.Add(player);
            return Result<Player>.Success(player);
        });
    }
}
