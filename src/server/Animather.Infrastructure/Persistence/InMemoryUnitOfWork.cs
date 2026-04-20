using Animather.Domain.Repositories;

namespace Animather.Infrastructure.Persistence;

public sealed class InMemoryUnitOfWork : IUnitOfWork
{
    private readonly Lock _lock = new();

    public void Execute(Action work)
    {
        lock (_lock)
        {
            work();
        }
    }

    public T Execute<T>(Func<T> work)
    {
        lock (_lock)
        {
            return work();
        }
    }
}
