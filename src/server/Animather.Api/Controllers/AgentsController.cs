using Animather.Api.Requests;
using Animather.Application.Dto;
using Animather.Application.Services;
using Animather.Domain.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Animather.Api.Controllers;

[ApiController]
[Route("api/agents")]
public class AgentsController : AnimatherControllerBase
{
    private readonly IAgentService _agents;
    private readonly IAgentRepository _agentRepo;
    private readonly ITickClock _clock;

    public AgentsController(IAgentService agents, IAgentRepository agentRepo, ITickClock clock)
    {
        _agents = agents;
        _agentRepo = agentRepo;
        _clock = clock;
    }

    [HttpPost]
    public IActionResult CreateAgent([FromBody] CreateAgentRequest request)
    {
        var result = _agents.RegisterAgent(PlayerId, request.Name);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error });
        return Ok(result.Value);
    }

    [HttpGet]
    public IActionResult ListAgents() => Ok(_agentRepo.ByOwner(PlayerId));

    [HttpGet("{id}/view")]
    public IActionResult GetAgentView(string id)
    {
        var agent = _agentRepo.GetById(id);
        if (agent is null) return NotFound(new { error = "Agent not found" });
        if (agent.OwnerId != PlayerId) return Forbid();

        var view = _agents.GetAgentView(id);
        if (view is null) return Ok(new { agent, tiles = Array.Empty<object>(), agents = Array.Empty<object>() });

        return Ok(new { agent = view.Agent, tiles = view.Tiles, agents = view.Agents });
    }

    [HttpPost("{id}/action")]
    public IActionResult SubmitAction(string id, [FromBody] ActionCommand command)
    {
        var error = _agents.QueueAction(id, PlayerId, command);
        if (error is not null) return BadRequest(new { error });
        return Ok(new { queued = true, tick = _clock.CurrentTick + 1 });
    }

    [HttpPost("{id}/deploy")]
    public IActionResult Deploy(string id, [FromBody] DeployRequest request)
    {
        var result = _agents.Deploy(id, PlayerId, request.Version);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error });
        return Ok(new { deployed = true });
    }
}
