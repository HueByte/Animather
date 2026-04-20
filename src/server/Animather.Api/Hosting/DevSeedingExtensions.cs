using Animather.Domain.Entities;
using Animather.Domain.Repositories;

namespace Animather.Api.Hosting;

/// <summary>
/// Seeds a well-known test player at startup so dev bots don't have to call
/// <c>/api/register</c> on every run. Disabled outside the Development
/// environment regardless of configuration.
/// </summary>
public static class DevSeedingExtensions
{
    private const string ConfigSection = "Animather:Seeding";
    private const string DefaultPlayerId = "dev-test-player";
    private const string DefaultPlayerName = "DevTestPlayer";
    private const string DefaultApiKey = "dev-test-key-do-not-use-in-prod";

    public static WebApplication SeedDevelopmentPlayer(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
            return app;

        var section = app.Configuration.GetSection(ConfigSection);
        var enabled = section.GetValue("Enabled", false);
        if (!enabled)
            return app;

        var id = section["TestPlayer:Id"] ?? DefaultPlayerId;
        var name = section["TestPlayer:Name"] ?? DefaultPlayerName;
        var apiKey = section["TestPlayer:ApiKey"] ?? DefaultApiKey;

        var players = app.Services.GetRequiredService<IPlayerRepository>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("DevSeeding");

        if (players.GetById(id) is not null)
        {
            logger.LogInformation("Dev test player '{Id}' already present; skipping seed.", id);
            return app;
        }

        players.Add(new Player
        {
            Id = id,
            Name = name,
            ApiKey = apiKey
        });

        logger.LogWarning(
            "Seeded dev test player id='{Id}' name='{Name}' apiKey='{ApiKey}'. " +
            "This player is for development only — never enable in production.",
            id, name, apiKey);

        return app;
    }
}
