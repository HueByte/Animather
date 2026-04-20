namespace Animather.Domain.Repositories;

/// <summary>
/// Serializes mutating work against the in-memory world so tick processing and
/// player-driven mutations cannot interleave.
/// </summary>
public interface IUnitOfWork
{
    void Execute(Action work);
    T Execute<T>(Func<T> work);
}
