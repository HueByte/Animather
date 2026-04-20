using Animather.Domain.Enums;

namespace Animather.Domain.Entities;

public class Tile
{
    public int X { get; set; }
    public int Y { get; set; }
    public TerrainType Terrain { get; set; }
    public string? OwnerId { get; set; }
    public string? AgentId { get; set; }
    public List<LootItem> Loot { get; set; } = new();
    public Structure? Structure { get; set; }

    /// <summary>Garrison strength in [1,10] when owned, 0 when neutral.</summary>
    public int Strength { get; set; }

    /// <summary>Tick of the last time a friendly agent visited (for decay tracking).</summary>
    public int LastFriendlyVisitTick { get; set; }

    /// <summary>True for the owner's base tile and its 8 neighbours — strength locked at 10, immune to enemy reduction.</summary>
    public bool IsBaseLocked { get; set; }

    public SalvageMarker? Salvage { get; set; }
}
