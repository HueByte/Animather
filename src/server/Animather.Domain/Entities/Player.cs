using Animather.Domain.Configuration;

namespace Animather.Domain.Entities;

public class Player
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = string.Empty;
    public string ApiKey { get; set; } = Guid.NewGuid().ToString("N");
    public List<string> AgentIds { get; set; } = new();
    public int Score { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    /// <summary>BCores wallet — fractional balance accumulates; spending sees the integer floor.</summary>
    public double WalletBalance { get; set; } = WorldConfig.StartingWallet;

    public int BaseX { get; set; }
    public int BaseY { get; set; }

    /// <summary>Tick on/after which this player can spawn another agent.</summary>
    public int SpawnCooldownEndsAtTick { get; set; }

    /// <summary>Cached count of tiles this player owns. Recomputed each tick by the scoring pass.</summary>
    public int OwnedTileCount { get; set; }
}
