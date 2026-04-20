using Microsoft.AspNetCore.SignalR;

namespace Animather.Api.Hubs;

public class GameHub : Hub
{
    private const string SpectatorGroup = "spectator";

    public Task JoinSpectator() => Groups.AddToGroupAsync(Context.ConnectionId, SpectatorGroup);

    /// <summary>Alias for client compatibility (plural form).</summary>
    public Task JoinSpectators() => Groups.AddToGroupAsync(Context.ConnectionId, SpectatorGroup);

    public Task LeaveSpectator() => Groups.RemoveFromGroupAsync(Context.ConnectionId, SpectatorGroup);
}
