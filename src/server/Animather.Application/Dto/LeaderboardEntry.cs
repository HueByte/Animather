namespace Animather.Application.Dto;

public sealed record LeaderboardEntry(string PlayerId, string PlayerName, int Score, int Agents);
