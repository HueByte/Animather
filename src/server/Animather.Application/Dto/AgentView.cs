using Animather.Domain.Entities;

namespace Animather.Application.Dto;

public sealed record AgentView(
    Agent Agent,
    IReadOnlyList<Tile> Tiles,
    IReadOnlyList<Agent> Agents);
