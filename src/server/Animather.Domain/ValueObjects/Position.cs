namespace Animather.Domain.ValueObjects;

public readonly record struct Position(int X, int Y)
{
    public int ManhattanDistanceTo(Position other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public Position Offset(int dx, int dy) => new(X + dx, Y + dy);
}
