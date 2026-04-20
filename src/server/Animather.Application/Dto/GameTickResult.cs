using Animather.Domain.Entities;

namespace Animather.Application.Dto;

public class GameTickResult
{
    public int TickNumber { get; set; }
    public List<string> Events { get; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public List<TickTile> ChangedTiles { get; } = new();
    public List<TickAgent> Agents { get; } = new();
}

/// <summary>Tile snapshot sent in tick results — terrain serialized as int for the renderer.</summary>
public class TickTile
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Terrain { get; set; }
    public string? OwnerId { get; set; }
    public string? AgentId { get; set; }
    public int Strength { get; set; }
    public bool IsBaseLocked { get; set; }
    public List<LootItem> Loot { get; set; } = new();
    public Structure? Structure { get; set; }
    public TickSalvage? Salvage { get; set; }
}

public sealed record TickSalvage(int BCoreValue, int DroppedAtTick, int EvaporatesAtTick);

public class TickAgent
{
    public string Id { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; }
    public string Version { get; set; } = "v1";
    public string Status { get; set; } = "Active";
    public bool SpawnProtected { get; set; }
    public int SpawnProtectionEndsAtTick { get; set; }
}
