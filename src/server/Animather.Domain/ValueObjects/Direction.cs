namespace Animather.Domain.ValueObjects;

public static class Direction
{
    public static (int Dx, int Dy) Parse(string? direction) => direction?.ToLowerInvariant() switch
    {
        "north" or "up" => (0, -1),
        "south" or "down" => (0, 1),
        "east" or "right" => (1, 0),
        "west" or "left" => (-1, 0),
        _ => (0, 0)
    };
}
