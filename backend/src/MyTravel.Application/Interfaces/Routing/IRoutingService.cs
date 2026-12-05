using System;
using MyTravel.Application.DTOs.Routing;

namespace MyTravel.Application.Interfaces.Routing;

public interface IRoutingService
{
    Task<DayRouteResponseDto?> GetDayRouteAsync(Guid dayId, Guid? userId, string profile = "foot", CancellationToken cancellationToken = default);
    Task<DayRouteResponseDto?> OptimizeDayRouteAsync(Guid dayId, Guid userId, string profile = "foot", CancellationToken cancellationToken = default);
}
