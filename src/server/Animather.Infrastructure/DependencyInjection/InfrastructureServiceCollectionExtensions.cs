using Animather.Application.Abstractions;
using Animather.Application.Dto;
using Animather.Domain.Repositories;
using Animather.Infrastructure.Hosting;
using Animather.Infrastructure.Persistence;
using Animather.Infrastructure.World;
using Microsoft.Extensions.DependencyInjection;

namespace Animather.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddAnimatherInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IUnitOfWork, InMemoryUnitOfWork>();
        services.AddSingleton<IPlayerRepository, InMemoryPlayerRepository>();
        services.AddSingleton<IAgentRepository, InMemoryAgentRepository>();
        services.AddSingleton<IWorldRepository, InMemoryWorldRepository>();
        services.AddSingleton<IActionQueue<ActionCommand>, InMemoryActionQueue<ActionCommand>>();
        services.AddSingleton<ITickClock, AtomicTickClock>();
        services.AddSingleton<IMapGenerator, ValueNoiseMapGenerator>();

        services.AddHostedService<GameLoopHostedService>();
        return services;
    }
}
