namespace Animather.Domain.Repositories;

public interface IActionQueue<TCommand>
{
    void Enqueue(string agentId, TCommand command);
    IReadOnlyList<(string AgentId, TCommand Command)> DrainAll();
}
