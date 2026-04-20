using Animather.Api.Middleware;
using Microsoft.AspNetCore.Mvc;

namespace Animather.Api.Controllers;

public abstract class AnimatherControllerBase : ControllerBase
{
    protected string PlayerId =>
        HttpContext.Items[ApiKeyMiddleware.PlayerIdItem] as string ?? string.Empty;
}
