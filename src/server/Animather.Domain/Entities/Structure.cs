using Animather.Domain.Configuration;
using Animather.Domain.Enums;

namespace Animather.Domain.Entities;

public class Structure
{
    public StructureType Type { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public int Hp { get; set; } = WorldConfig.DefaultStructureHp;
}
