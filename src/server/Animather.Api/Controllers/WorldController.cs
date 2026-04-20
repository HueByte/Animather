using Animather.Application.Services;
using Animather.Domain.Configuration;
using Animather.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace Animather.Api.Controllers;

[ApiController]
public class WorldController : ControllerBase
{
    private readonly IWorldQueryService _world;

    public WorldController(IWorldQueryService world)
    {
        _world = world;
    }

    [HttpGet("api/world/chunk/{x:int}/{y:int}")]
    public IActionResult GetChunk(int x, int y) => Ok(_world.GetChunk(x, y).Select(ProjectTile));

    [HttpGet("api/world/state")]
    [HttpGet("api/world")]
    public IActionResult GetWorldState()
    {
        var tiles = _world.AllTiles().Select(ProjectTile);
        return Ok(new { width = _world.MapWidth, height = _world.MapHeight, tiles });
    }

    private static object ProjectTile(Tile t) => new
    {
        t.X,
        t.Y,
        Terrain = (int)t.Terrain,
        t.OwnerId,
        t.AgentId,
        t.Strength,
        t.IsBaseLocked,
        t.Loot,
        t.Structure,
        Salvage = t.Salvage is null ? null : new
        {
            t.Salvage.BCoreValue,
            t.Salvage.DroppedAtTick,
            EvaporatesAtTick = t.Salvage.DroppedAtTick + WorldConfig.SalvageEvaporateTicks
        }
    };

    [HttpGet("api/world/tick")]
    public IActionResult GetTick() => Ok(new { tick = _world.CurrentTick });

    [HttpGet("api/leaderboard")]
    public IActionResult GetLeaderboard() => Ok(_world.GetLeaderboard());

    [HttpGet("api/health")]
    public IActionResult Health() => Ok(new
    {
        status = "healthy",
        tick = _world.CurrentTick,
        players = _world.PlayerCount,
        agents = _world.AgentCount,
        mapGenerated = _world.MapGenerated
    });
}
