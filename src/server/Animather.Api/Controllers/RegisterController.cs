using Animather.Api.Requests;
using Animather.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Animather.Api.Controllers;

[ApiController]
[Route("api/register")]
public class RegisterController : ControllerBase
{
    private readonly IPlayerService _players;

    public RegisterController(IPlayerService players)
    {
        _players = players;
    }

    [HttpPost]
    public IActionResult Register([FromBody] RegisterRequest request)
    {
        var result = _players.Register(request.Name);
        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error });

        var player = result.Value!;
        return Ok(new RegisterResponse(player.Id, player.ApiKey, player.Name));
    }
}
