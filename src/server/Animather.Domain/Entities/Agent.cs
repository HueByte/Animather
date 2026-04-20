using Animather.Domain.Configuration;
using Animather.Domain.Enums;

namespace Animather.Domain.Entities;

public class Agent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string OwnerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; } = WorldConfig.DefaultAgentHp;
    public int Attack { get; set; } = WorldConfig.DefaultAgentAttack;
    public int VisionRadius { get; set; } = WorldConfig.DefaultVisionRadius;
    public List<LootItem> Inventory { get; set; } = new();
    public string Version { get; set; } = "1.0";
    public AgentStatus Status { get; set; } = AgentStatus.Idle;
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }

    public int SpawnTick { get; set; }
    public int LastMovedTick { get; set; } = -1;
    public int LastAttackedTick { get; set; } = -1;

    /// <summary>BCores paid to spawn this agent. Half is dropped as salvage on death.</summary>
    public int SpawnCost { get; set; }

    public int SpawnProtectionEndsAtTick => SpawnTick + WorldConfig.SpawnProtectionTicks;

    public bool IsSpawnProtected(int currentTick) => currentTick < SpawnProtectionEndsAtTick;
}
