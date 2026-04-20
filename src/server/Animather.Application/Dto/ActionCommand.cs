using Animather.Domain.Enums;

namespace Animather.Application.Dto;

public class ActionCommand
{
    public ActionType Type { get; set; }
    public string? Direction { get; set; }
    public string? TargetId { get; set; }
    public string? ItemId { get; set; }
    public StructureType? StructureType { get; set; }
    public string? TargetAgentId { get; set; }
    public string? Payload { get; set; }
}
