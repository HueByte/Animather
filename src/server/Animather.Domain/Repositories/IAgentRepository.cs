using Animather.Domain.Entities;

namespace Animather.Domain.Repositories;

public interface IAgentRepository
{
    void Add(Agent agent);
    Agent? GetById(string id);
    IReadOnlyCollection<Agent> All();
    IReadOnlyCollection<Agent> ByOwner(string ownerId);
}
