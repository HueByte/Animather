using Animather.Domain.Repositories;

namespace Animather.Api.Middleware;

public class ApiKeyMiddleware
{
    public const string PlayerIdItem = "PlayerId";
    private const string HeaderName = "X-API-Key";

    private static readonly string[] AnonymousPathPrefixes =
    {
        "/api/register",
        "/api/health",
        "/api/world",
        "/api/leaderboard",
        "/hubs/",
        "/openapi"
    };

    private readonly RequestDelegate _next;

    public ApiKeyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IPlayerRepository players)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (IsAnonymous(path))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(HeaderName, out var apiKeyHeader))
        {
            await Unauthorized(context, "Missing X-API-Key header");
            return;
        }

        var player = players.GetByApiKey(apiKeyHeader.ToString());
        if (player is null)
        {
            await Unauthorized(context, "Invalid API key");
            return;
        }

        context.Items[PlayerIdItem] = player.Id;
        await _next(context);
    }

    private static bool IsAnonymous(string path)
    {
        foreach (var prefix in AnonymousPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static Task Unauthorized(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return context.Response.WriteAsJsonAsync(new { error = message });
    }
}
