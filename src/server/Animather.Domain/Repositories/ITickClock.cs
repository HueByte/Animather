namespace Animather.Domain.Repositories;

public interface ITickClock
{
    int CurrentTick { get; }
    int Advance();
}
