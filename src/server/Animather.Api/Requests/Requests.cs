namespace Animather.Api.Requests;

public sealed record RegisterRequest(string Name);

public sealed record RegisterResponse(string Id, string ApiKey, string Name);

public sealed record CreateAgentRequest(string Name);

public sealed record DeployRequest(string? Version);
