using System;

namespace MyTravel.Application.DTOs.Routing;

public sealed record RouteLegDto
{
    public Guid FromActivityId { get; init; }
    public Guid ToActivityId { get; init; }
    public string FromActivityName { get; init; } = string.Empty;
    public string ToActivityName { get; init; } = string.Empty;
    public double DistanceInKm { get; init; }
    public double DurationInMinutes { get; init; }
    public bool HasTimeConflict { get; init; }
    
}
