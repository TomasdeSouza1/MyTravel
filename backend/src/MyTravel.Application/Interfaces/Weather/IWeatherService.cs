using System;
using MyTravel.Application.DTOs.Weather;

namespace MyTravel.Application.Interfaces.Weather;

public interface IWeatherService
{
     Task<WeatherResponseDto> GetWeatherByLocationAsync(string city,string country,DateOnly date, CancellationToken cancellationToken = default);
    Task<WeatherResponseDto> GetWeatherByCoordinatesAsync(double latitude, double longitude, DateOnly date, CancellationToken cancellationToken = default);

}
