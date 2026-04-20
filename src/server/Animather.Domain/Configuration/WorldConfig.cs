namespace Animather.Domain.Configuration;

public static class WorldConfig
{
    // Map
    public const int MapWidth = 200;
    public const int MapHeight = 200;
    public const int ChunkSize = 32;

    // Agent stats
    public const int DefaultAgentHp = 100;
    public const int MaxAgentHp = 100;
    public const int DefaultAgentAttack = 10;
    public const int DefaultVisionRadius = 5;
    public const int HpRegenPerTick = 1;

    // Structures
    public const int DefaultStructureHp = 50;

    // Loot
    public const double InitialLootSpawnChance = 0.30;
    public const double TickLootSpawnChance = 0.05;
    public const int MaxLootPerTile = 3;

    // Economy (BCores)
    public const double StartingWallet = 100.0;
    public const double BaseTileIncomePerTick = 5.0;
    public const double OwnedTileIncomePerTick = 0.1;
    public const int SpawnCostMultiplier = 10;
    public const int UpkeepIntervalTicks = 10;
    public const int UpkeepCostPerAgent = 1;
    public const double SalvagePercent = 0.5;
    public const int SalvageEvaporateTicks = 30;

    // Slots
    public const int BaseSlotCount = 5;
    public const int TilesPerExtraSlot = 50;
    public const int MaxSlots = 50;

    // Spawn rules
    public const int SpawnCooldownTicks = 5;
    public const int SpawnProtectionTicks = 10;

    // Territory
    public const int MinTileStrength = 1;
    public const int MaxTileStrength = 10;
    public const int BaseLockedStrength = 10;
    public const int TileDecayWindowTicks = 100;
}
