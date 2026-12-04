using System;

namespace MyTravel.Application.DTOs.Routing;

public sealed record DayRouteResponseDto
{
    public Guid ItineraryDayId { get; init; } 
    public string Profile { get; init; } = string.Empty;
    public double TotalDistanceInKm { get; init; }
    public double TotalDurationInMinutes { get; init; }
    public bool UsedFallback { get; init; }
    public List<double[]> GeometryCoordinates { get; init; } = new();
    public List<Guid> OrderedActivityIds { get; init; } = new();
    public List<RouteLegDto> RouteLegs { get; init; } = new();
    
}
