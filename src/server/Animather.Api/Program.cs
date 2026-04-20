using System.Text.Json;
using System.Text.Json.Serialization;
using Animather.Api.Hosting;
using Animather.Api.Hubs;
using Animather.Api.Middleware;
using Animather.Application.Abstractions;
using Animather.Application.DependencyInjection;
using Animather.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var corsOrigins = builder.Configuration.GetSection("Animather:Cors:AllowedOrigins").Get<string[]>()
                  ?? new[] { "http://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

builder.Services.AddSignalR();

builder.Services
    .AddAnimatherApplication()
    .AddAnimatherInfrastructure();

builder.Services.AddSingleton<IGameBroadcaster, SignalRGameBroadcaster>();

var port = builder.Configuration.GetValue("Animather:Kestrel:Port", 5000);
builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(port));

var app = builder.Build();

app.UseCors();
app.UseMiddleware<ApiKeyMiddleware>();
app.MapControllers();
app.MapHub<GameHub>("/hubs/game");

app.SeedDevelopmentPlayer();

app.Run();
