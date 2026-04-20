using Animather.Application.Dto;

namespace Animather.Application.Abstractions;

/// <summary>
/// Port for pushing tick results to spectators. Implemented by the API/transport layer
/// (e.g. SignalR) so the application core stays transport-agnostic.
/// </summary>
public interface IGameBroadcaster
{
    Task BroadcastTickAsync(GameTickResult result, CancellationToken cancellationToken);
}
