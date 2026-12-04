using System;

namespace MyTravel.Application.DTOs.Weather;

public sealed record WeatherResponseDto
{
    public  DateOnly Date { get; init; }
    public string? LocationName { get; init; }
    public string? WeatherSumm { get; init; }
    public int WeatherCode { get; init; }
    public decimal  TemperatureC { get; init; } 
    public decimal TemperatureMinC { get; init; }
    public decimal TemperatureMaxC { get; init; }
    public int? PrecipitationProbabilityPercent { get; init; }
    public decimal? WindSpeedKph { get; init; }
}
