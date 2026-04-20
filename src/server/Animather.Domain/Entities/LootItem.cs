namespace Animather.Domain.Entities;

public class LootItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = string.Empty;
    public int Value { get; set; }
}
