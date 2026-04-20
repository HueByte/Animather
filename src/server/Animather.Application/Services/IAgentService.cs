using Animather.Application.Dto;
using Animather.Domain.Entities;

namespace Animather.Application.Services;

public interface IAgentService
{
    Result<Agent> RegisterAgent(string playerId, string name);
    AgentView? GetAgentView(string agentId);
    string? QueueAction(string agentId, string playerId, ActionCommand command);
    Result<bool> Deploy(string agentId, string playerId, string? version);
}
