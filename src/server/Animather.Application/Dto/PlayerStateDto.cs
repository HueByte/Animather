namespace Animather.Application.Dto;

public sealed record PlayerStateDto(
    string Id,
    string Name,
    double WalletBalance,
    int Score,
    int BaseX,
    int BaseY,
    int OwnedTileCount,
    int AliveAgentCount,
    int SlotCap,
    int SpawnCooldownEndsAtTick,
    int SpawnCooldownRemainingTicks,
    double IncomePerTick,
    IReadOnlyList<string> AgentIds);
