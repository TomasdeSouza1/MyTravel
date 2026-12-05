using System;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using MyTravel.Application.DTOs.Routing;
using MyTravel.Application.Interfaces.Routing;
using MyTravel.Domain.Entities;
using MyTravel.Domain.Enums;
using MyTravel.Infrastructure.Persistence;

namespace MyTravel.Infrastructure.ExternalServices.Routing;

public class OsrmRoutingService(
    ApplicationDbContext context,
    HttpClient httpClient,
    IMemoryCache mcache,
    ILogger<OsrmRoutingService> logger) : IRoutingService
{
    private static readonly TimeSpan RouteCacheDuration = TimeSpan.FromMinutes(15);

    public async Task<DayRouteResponseDto?> GetDayRouteAsync(
        Guid dayId,
        Guid? userId,
        string profile = "foot",
        CancellationToken cancellationToken = default)
    {
        var day = await context.ItineraryDays
            .AsNoTracking()
            .Include(d => d.Trip)
                .ThenInclude(t => t!.Members)
            .Include(d => d.Activities)
            .FirstOrDefaultAsync(d => d.Id == dayId, cancellationToken);

        if (day?.Trip is null) return null;

        var trip = day.Trip;
        var canView = trip.IsPublic ||
            (userId.HasValue && (trip.UserId == userId.Value || trip.Members.Any(m => m.UserId == userId.Value)));

        if (!canView) return null;

        var normalizedProfile = NormalizeProfile(profile);
        var orderedActivities = day.Activities
            .Where(HasValidCoordinates)
            .OrderBy(a => a.OrderIndex)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToList();

        if (orderedActivities.Count < 2)
        {
            return BuildEmptyRoute(dayId, normalizedProfile, orderedActivities);
        }

        return await CalculateRouteForActivitiesAsync(dayId, orderedActivities, normalizedProfile, cancellationToken);
    }

    public async Task<DayRouteResponseDto?> OptimizeDayRouteAsync(
        Guid dayId,
        Guid userId,
        string profile = "foot",
        CancellationToken cancellationToken = default)
    {
        var day = await context.ItineraryDays
            .Include(d => d.Trip)
                .ThenInclude(t => t!.Members)
            .Include(d => d.Activities)
            .FirstOrDefaultAsync(d => d.Id == dayId, cancellationToken);

        if (day?.Trip is null) return null;

        var trip = day.Trip;
        var canEdit = trip.UserId == userId ||
            trip.Members.Any(m => m.UserId == userId && (m.Role == MemberRole.Owner || m.Role == MemberRole.Editor));

        if (!canEdit) return null;

        var normalizedProfile = NormalizeProfile(profile);
        var allActivities = day.Activities
            .OrderBy(a => a.OrderIndex)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToList();

        var activities = allActivities.Where(HasValidCoordinates).ToList();
        var unlocatedActivities = allActivities.Where(a => !HasValidCoordinates(a)).ToList();

        if (activities.Count < 2)
        {
            return BuildEmptyRoute(dayId, normalizedProfile, activities);
        }

        if (activities.Count == 2)
        {
            var combined = activities.Concat(unlocatedActivities).ToList();
            if (combined.Select((a, idx) => a.OrderIndex != idx).Any(changed => changed))
            {
                PersistOrder(combined);
                await context.SaveChangesAsync(cancellationToken);
            }

            return await CalculateRouteForActivitiesAsync(dayId, activities, normalizedProfile, cancellationToken);
        }

        var coords = BuildCoordinatesParam(activities);
        var baseUrl = GetProfileBaseUrl(normalizedProfile);
        var url = $"{baseUrl}/trip/v1/{normalizedProfile}/{coords}?source=first&destination=last&roundtrip=false&overview=full&geometries=geojson";

        try
        {
            var osrm = await httpClient.GetFromJsonAsync<OsrmTripApiResponse>(url, cancellationToken);
            if (osrm?.Code == "Ok" &&
                osrm.Waypoints is not null &&
                osrm.Waypoints.Count == activities.Count &&
                osrm.Trips is { Count: 1 })
            {
                var optimized = activities
                    .Select((activity, idx) => (activity, newPos: osrm.Waypoints[idx].WaypointIndex))
                    .OrderBy(x => x.newPos)
                    .Select(x => x.activity)
                    .ToList();

                PersistOrder([.. optimized, .. unlocatedActivities]);
                await context.SaveChangesAsync(cancellationToken);

                return BuildDtoFromOsrmRoute(dayId, normalizedProfile, optimized, osrm.Trips[0]);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException ||
                                   (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "OSRM falló para el día {DayId} con perfil {Profile}. Usando fallback local.", dayId, normalizedProfile);
        }

        var nearestNeighborOrder = OptimizeWithNearestNeighbor(activities);
        PersistOrder([.. nearestNeighborOrder, .. unlocatedActivities]);
        await context.SaveChangesAsync(cancellationToken);

        return BuildFallbackRoute(dayId, normalizedProfile, nearestNeighborOrder);
    }

    private async Task<DayRouteResponseDto> CalculateRouteForActivitiesAsync(
        Guid dayId,
        List<Activity> activities,
        string normalizedProfile,
        CancellationToken cancellationToken)
    {
        var coords = BuildCoordinatesParam(activities);
        var cacheKey = $"routing:{normalizedProfile}:{coords}";

        if (mcache.TryGetValue(cacheKey, out OsrmRouteData? cachedRoute) && cachedRoute is not null)
        {
            return BuildDtoFromOsrmRoute(dayId, normalizedProfile, activities, cachedRoute);
        }

        var baseUrl = GetProfileBaseUrl(normalizedProfile);
        var url = $"{baseUrl}/route/v1/{normalizedProfile}/{coords}?overview=full&geometries=geojson";

        try
        {
            var osrm = await httpClient.GetFromJsonAsync<OsrmRouteApiResponse>(url, cancellationToken);
            if (osrm?.Code == "Ok" && osrm.Routes is { Count: > 0 })
            {
                var routeData = osrm.Routes[0];
                mcache.Set(cacheKey, routeData, RouteCacheDuration);
                return BuildDtoFromOsrmRoute(dayId, normalizedProfile, activities, routeData);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException ||
                                   (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "OSRM falló para el día {DayId} con perfil {Profile}. Usando fallback local.", dayId, normalizedProfile);
        }

        return BuildFallbackRoute(dayId, normalizedProfile, activities);
    }

    private static DayRouteResponseDto BuildDtoFromOsrmRoute(
        Guid dayId,
        string normalizedProfile,
        List<Activity> activities,
        OsrmRouteData route)
    {
        var legs = new List<RouteLegDto>();
        var osrmLegs = route.Legs ?? [];

        for (var i = 0; i < activities.Count - 1; i++)
        {
            var from = activities[i];
            var to = activities[i + 1];

            double distanceKm;
            double durationMinutes;

            if (i < osrmLegs.Count)
            {
                distanceKm = Math.Round(osrmLegs[i].Distance / 1000.0, 2);
                durationMinutes = Math.Round(osrmLegs[i].Duration / 60.0, 1);
            }
            else
            {
                var rawDistanceKm = CalculateHaversineKm(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
                distanceKm = Math.Round(rawDistanceKm, 2);
                durationMinutes = Math.Round((rawDistanceKm / GetAverageSpeedKmh(normalizedProfile)) * 60.0, 1);
            }

            legs.Add(new RouteLegDto
            {
                FromActivityId = from.Id,
                ToActivityId = to.Id,
                FromActivityName = from.Name,
                ToActivityName = to.Name,
                DistanceInKm = distanceKm,
                DurationInMinutes = durationMinutes,
                HasTimeConflict = HasScheduleConflict(from, to, durationMinutes)
            });
        }

        return new DayRouteResponseDto
        {
            ItineraryDayId = dayId,
            Profile = normalizedProfile,
            TotalDistanceInKm = Math.Round(route.Distance / 1000.0, 2),
            TotalDurationInMinutes = Math.Round(route.Duration / 60.0, 1),
            UsedFallback = false,
            GeometryCoordinates = route.Geometry?.Coordinates ?? activities.Select(a => new[] { a.Longitude, a.Latitude }).ToList(),
            OrderedActivityIds = activities.Select(a => a.Id).ToList(),
            RouteLegs = legs
        };
    }

    private static DayRouteResponseDto BuildFallbackRoute(
        Guid dayId,
        string normalizedProfile,
        List<Activity> activities)
    {
        var speedKmh = GetAverageSpeedKmh(normalizedProfile);
        var legs = new List<RouteLegDto>();
        double totalDistanceKm = 0;
        double totalDurationMinutes = 0;

        for (var i = 0; i < activities.Count - 1; i++)
        {
            var from = activities[i];
            var to = activities[i + 1];

            var rawDistanceKm = CalculateHaversineKm(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
            var rawDurationMinutes = (rawDistanceKm / speedKmh) * 60.0;

            totalDistanceKm += rawDistanceKm;
            totalDurationMinutes += rawDurationMinutes;

            var distanceKm = Math.Round(rawDistanceKm, 2);
            var durationMinutes = Math.Round(rawDurationMinutes, 1);

            legs.Add(new RouteLegDto
            {
                FromActivityId = from.Id,
                ToActivityId = to.Id,
                FromActivityName = from.Name,
                ToActivityName = to.Name,
                DistanceInKm = distanceKm,
                DurationInMinutes = durationMinutes,
                HasTimeConflict = HasScheduleConflict(from, to, durationMinutes)
            });
        }

        return new DayRouteResponseDto
        {
            ItineraryDayId = dayId,
            Profile = normalizedProfile,
            TotalDistanceInKm = Math.Round(totalDistanceKm, 2),
            TotalDurationInMinutes = Math.Round(totalDurationMinutes, 1),
            UsedFallback = true,
            GeometryCoordinates = activities.Select(a => new[] { a.Longitude, a.Latitude }).ToList(),
            OrderedActivityIds = activities.Select(a => a.Id).ToList(),
            RouteLegs = legs
        };
    }

    private static DayRouteResponseDto BuildEmptyRoute(
        Guid dayId,
        string normalizedProfile,
        List<Activity> activities) =>
        new()
        {
            ItineraryDayId = dayId,
            Profile = normalizedProfile,
            TotalDistanceInKm = 0,
            TotalDurationInMinutes = 0,
            UsedFallback = false,
            GeometryCoordinates = activities.Select(a => new[] { a.Longitude, a.Latitude }).ToList(),
            OrderedActivityIds = activities.Select(a => a.Id).ToList(),
            RouteLegs = []
        };

    private static List<Activity> OptimizeWithNearestNeighbor(List<Activity> activities)
    {
        var remaining = new List<Activity>(activities.Skip(1));
        var ordered = new List<Activity> { activities[0] };

        while (remaining.Count > 0)
        {
            var current = ordered[^1];
            var nearest = remaining
                .OrderBy(a => CalculateHaversineKm(current.Latitude, current.Longitude, a.Latitude, a.Longitude))
                .First();

            ordered.Add(nearest);
            remaining.Remove(nearest);
        }

        return ordered;
    }

    private static bool HasValidCoordinates(Activity activity) =>
        activity.Latitude != 0 || activity.Longitude != 0;

    private static void PersistOrder(List<Activity> orderedActivities)
    {
        for (var i = 0; i < orderedActivities.Count; i++)
        {
            orderedActivities[i].OrderIndex = i;
        }
    }

    private static string NormalizeProfile(string? profile) =>
        profile?.Trim().ToLowerInvariant() switch
        {
            "driving" or "car" => "driving",
            "bike" or "bicycle" or "cycling" => "bike",
            _ => "foot"
        };

    private static string GetProfileBaseUrl(string normalizedProfile) => normalizedProfile switch
    {
        "driving" => "https://routing.openstreetmap.de/routed-car",
        "bike" => "https://routing.openstreetmap.de/routed-bike",
        _ => "https://routing.openstreetmap.de/routed-foot"
    };

    private static string BuildCoordinatesParam(IReadOnlyList<Activity> activities) =>
        string.Join(";", activities.Select(a =>
            $"{a.Longitude.ToString(CultureInfo.InvariantCulture)},{a.Latitude.ToString(CultureInfo.InvariantCulture)}"));

    private static double CalculateHaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        a = Math.Clamp(a, 0.0, 1.0);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusKm * c;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

    private static double GetAverageSpeedKmh(string profile) => profile switch
    {
        "driving" => 35.0,
        "bike" => 15.0,
        _ => 5.0
    };

    private static bool HasScheduleConflict(Activity from, Activity to, double travelMinutes)
    {
        if (from.EndTime == default || to.StartTime == default)
            return false;

        if (to.StartTime < from.EndTime)
            return true;

        var availableMinutes = (to.StartTime.ToTimeSpan() - from.EndTime.ToTimeSpan()).TotalMinutes;
        return availableMinutes < travelMinutes;
    }

    private sealed record OsrmRouteApiResponse(string Code, List<OsrmRouteData>? Routes);
    private sealed record OsrmTripApiResponse(string Code, List<OsrmRouteData>? Trips, List<OsrmWaypoint>? Waypoints);
    private sealed record OsrmRouteData(double Distance, double Duration, OsrmGeometry? Geometry, List<OsrmRouteLeg>? Legs);
    private sealed record OsrmGeometry(List<double[]>? Coordinates);
    private sealed record OsrmRouteLeg(double Distance, double Duration);
    private sealed record OsrmWaypoint([property: JsonPropertyName("waypoint_index")] int WaypointIndex);
}
