using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyTravel.Api.Extensions;
using MyTravel.Application.DTOs.Routing;
using MyTravel.Application.Interfaces.Routing;

namespace MyTravel.Api.Controllers;

[ApiController]
public class RoutingController(IRoutingService routingService) : ControllerBase
{
    [HttpGet("api/days/{dayId:guid}/route")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(DayRouteResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDayRoute(
        Guid dayId,
        [FromQuery] string profile = "foot",
        CancellationToken cancellationToken = default)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        var result = await routingService.GetDayRouteAsync(dayId, userId, profile, cancellationToken);

        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ruta no encontrada.",
                detail: $"No se pudo encontrar la ruta para el día con ID {dayId} o no tienes permisos para verla.");
        }

        return Ok(result);
    }

    [HttpPost("api/days/{dayId:guid}/route/optimize")]
    [Authorize]
    [EnableRateLimiting("strict-by-ip")]
    [ProducesResponseType(typeof(DayRouteResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> OptimizeDayRoute(
        Guid dayId,
        [FromQuery] string profile = "foot",
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserId();
        var result = await routingService.OptimizeDayRouteAsync(dayId, userId, profile, cancellationToken);

        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ruta no encontrada.",
                detail: $"No se pudo optimizar la ruta para el día con ID {dayId} o no tienes permisos de edición.");
        }

        return Ok(result);
    }
}
