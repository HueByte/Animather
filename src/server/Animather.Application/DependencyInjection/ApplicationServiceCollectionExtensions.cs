using Animather.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Animather.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddAnimatherApplication(this IServiceCollection services)
    {
        services.AddSingleton<IPlayerService, PlayerService>();
        services.AddSingleton<IAgentService, AgentService>();
        services.AddSingleton<IGameTickService, GameTickService>();
        services.AddSingleton<IWorldQueryService, WorldQueryService>();
        return services;
    }
}
