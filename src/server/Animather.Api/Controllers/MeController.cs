using Animather.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Animather.Api.Controllers;

[ApiController]
[Route("api/me")]
public class MeController : AnimatherControllerBase
{
    private readonly IWorldQueryService _world;

    public MeController(IWorldQueryService world) => _world = world;

    [HttpGet]
    public IActionResult GetMe()
    {
        var state = _world.GetPlayerState(PlayerId);
        if (state is null) return NotFound(new { error = "Player not found" });
        return Ok(state);
    }
}
