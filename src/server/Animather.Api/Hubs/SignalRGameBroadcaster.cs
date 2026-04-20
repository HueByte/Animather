using Animather.Application.Abstractions;
using Animather.Application.Dto;
using Microsoft.AspNetCore.SignalR;

namespace Animather.Api.Hubs;

public sealed class SignalRGameBroadcaster : IGameBroadcaster
{
    private const string SpectatorGroup = "spectator";
    private const string TickResultMethod = "TickResult";

    private readonly IHubContext<GameHub> _hubContext;

    public SignalRGameBroadcaster(IHubContext<GameHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task BroadcastTickAsync(GameTickResult result, CancellationToken cancellationToken) =>
        _hubContext.Clients.Group(SpectatorGroup).SendAsync(TickResultMethod, result, cancellationToken);
}
