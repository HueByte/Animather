using System.Diagnostics;
using Animather.Application.Abstractions;
using Animather.Application.Services;
using Animather.Domain.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Animather.Infrastructure.Hosting;

/// <summary>
/// Drives the game on a fixed cadence: generates the map once, then
/// processes a tick every <c>Animather:Tick:IntervalMs</c> (default 1000ms)
/// and pushes the result to the broadcaster port.
/// </summary>
public sealed class GameLoopHostedService : BackgroundService
{
    private const string ConfigKey = "Animather:Tick:IntervalMs";
    private const int DefaultIntervalMs = 1000;

    private readonly IGameTickService _tickService;
    private readonly IGameBroadcaster _broadcaster;
    private readonly IMapGenerator _mapGenerator;
    private readonly IWorldRepository _world;
    private readonly ITickClock _clock;
    private readonly ILogger<GameLoopHostedService> _logger;
    private readonly TimeSpan _tickInterval;

    public GameLoopHostedService(
        IGameTickService tickService,
        IGameBroadcaster broadcaster,
        IMapGenerator mapGenerator,
        IWorldRepository world,
        ITickClock clock,
        IConfiguration configuration,
        ILogger<GameLoopHostedService> logger)
    {
        _tickService = tickService;
        _broadcaster = broadcaster;
        _mapGenerator = mapGenerator;
        _world = world;
        _clock = clock;
        _logger = logger;

        var intervalMs = ParseIntervalMs(configuration[ConfigKey]);
        _tickInterval = TimeSpan.FromMilliseconds(intervalMs);
    }

    private static int ParseIntervalMs(string? raw)
    {
        if (int.TryParse(raw, out var ms) && ms >= 1) return ms;
        return DefaultIntervalMs;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Game loop starting; generating map...");
        _mapGenerator.Generate(_world);
        _logger.LogInformation("Map generated. Tick loop running at {IntervalMs} ms.", _tickInterval.TotalMilliseconds);

        using var timer = new PeriodicTimer(_tickInterval);
        var stopwatch = new Stopwatch();

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                stopwatch.Restart();
                var result = _tickService.ProcessTick();
                stopwatch.Stop();

                _logger.LogInformation(
                    "Tick {Tick}  agents={AgentCount}  changed={ChangedTiles}  events={EventCount}  ({ElapsedMs} ms)",
                    result.TickNumber,
                    result.Agents.Count,
                    result.ChangedTiles.Count,
                    result.Events.Count,
                    stopwatch.ElapsedMilliseconds);

                await _broadcaster.BroadcastTickAsync(result, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing tick {Tick}", _clock.CurrentTick);
            }
        }
    }
}
