using Animather.Domain.Repositories;

namespace Animather.Infrastructure.Persistence;

public sealed class AtomicTickClock : ITickClock
{
    private int _tick;

    public int CurrentTick => Volatile.Read(ref _tick);

    public int Advance() => Interlocked.Increment(ref _tick);
}
