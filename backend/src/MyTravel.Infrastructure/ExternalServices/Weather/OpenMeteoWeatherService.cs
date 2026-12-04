using System.Globalization;                                                                                                                            
using System.Net.Http.Json;                                                                                                                            
using System.Text.Json;                                                                                                                                
using System.Text.Json.Serialization;                                                                                                                  
using Microsoft.Extensions.Caching.Memory;                                                                                                             
using MyTravel.Application.DTOs.Weather;                                                                                                               
using MyTravel.Application.Interfaces.Weather; 

namespace MyTravel.Infrastructure.ExternalServices.Weather;

public class OpenMeteoWeatherService(HttpClient httpClient, IMemoryCache cache) : IWeatherService
{
    private static readonly TimeSpan ForecastCacheDuration = TimeSpan.FromHours(4);
    private static readonly TimeSpan GeocodingCacheDuration = TimeSpan.FromHours(24);

    public async Task<WeatherResponseDto> GetWeatherByLocationAsync(                                                                                   
            string city,                                                                                                                                   
            string country,                                                                                                                                
            DateOnly date,                                                                                                                                 
            CancellationToken cancellationToken = default)                                                                                                 
        {                                                                                                                                                  
            ArgumentException.ThrowIfNullOrWhiteSpace(city);                                                                                               
                                                                                                                                                           
            var normalizedCity = city.Trim();                                                                                                              
            var normalizedCountry = country?.Trim() ?? string.Empty;                                                                                       
            var geoCacheKey = $"weather_geo_{normalizedCity.ToLowerInvariant()}_{normalizedCountry.ToLowerInvariant()}";                                   
                                                                                                                                                           
            if (!cache.TryGetValue(geoCacheKey, out GeoResult? geo) || geo is null)                                                                        
            {                                                                                                                                              
                var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(normalizedCity)}&count=5&language=en&format=json";  

                GeocodingApiResponse? response;
                try
                {
                    response = await httpClient.GetFromJsonAsync<GeocodingApiResponse>(url, cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException)
                {
                    throw new InvalidOperationException($"No se pudo consultar el servicio de geocodificación para la ciudad '{normalizedCity}'.", ex);
                }

                if (response?.Results is null || response.Results.Count == 0)
                {
                    throw new KeyNotFoundException($"No se encontró la ubicación '{normalizedCity}'.");
                }
            
                 geo = string.IsNullOrWhiteSpace(normalizedCountry)                                                                                         
                    ? response.Results[0]                                                                                                                  
                    : response.Results.FirstOrDefault(r =>                                                                                                 
                          string.Equals(r.Country, normalizedCountry, StringComparison.OrdinalIgnoreCase) ||                                               
                          string.Equals(r.CountryCode, normalizedCountry, StringComparison.OrdinalIgnoreCase))                                             
                      ?? response.Results[0]; 

                cache.Set(geoCacheKey, geo, GeocodingCacheDuration);
            }

            var weather = await GetWeatherByCoordinatesAsync(geo.Latitude, geo.Longitude, date, cancellationToken);
            var display = string.IsNullOrWhiteSpace(geo.Country) ? geo.Name : $"{geo.Name}, {geo.Country}";

            return weather with { LocationName = display };
        }

    public async Task<WeatherResponseDto> GetWeatherByCoordinatesAsync(
        double latitude,
        double longitude,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)                                                                                 
            {                                                                                                                                              
		throw new ArgumentOutOfRangeException(nameof(latitude), "Las coordenadas geográficas no son válidas.");                                    
            } 

        var today = DateOnly.FromDateTime(DateTime.UtcNow); 
        if (date < today || date > today.AddDays(7))                                                                                                      
        {                                                                                                                                              
            	throw new ArgumentOutOfRangeException(                                                                                                     
                    nameof(date),                                                                                                                          
                    "El pronóstico del clima solo está disponible desde hoy hasta 7 días en el futuro.");                             
        }

        var latRounded = latitude.ToString("F2", CultureInfo.InvariantCulture);
        var lonRounded = longitude.ToString("F2", CultureInfo.InvariantCulture);
        var dateStr = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cachekey = $"weather_forecast_{latRounded}_{lonRounded}_{dateStr}"; 

        if (cache.TryGetValue(cachekey, out WeatherResponseDto? cached) && cached is not null)                                                         
            {                                                                                                                                              
                return cached;                                                                                                                             
            } 

        var latParam = latitude.ToString("F4", CultureInfo.InvariantCulture);                                                                          
        var lonParam = longitude.ToString("F4", CultureInfo.InvariantCulture);                                                                         
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={latParam}&longitude={lonParam}" +                                                 
                  $"&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max" +                      
                  $"&timezone=auto&start_date={dateStr}&end_date={dateStr}";

        ForecastApiResponse? response;
        try
        {
            response = await httpClient.GetFromJsonAsync<ForecastApiResponse>(url, cancellationToken);
        } 
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new InvalidOperationException("No se pudo consultar el servicio de clima externo.", ex); 
        }

        var daily = response?.Daily;
        if (daily?.WeatherCode is null || daily.WeatherCode.Count == 0 ||
            daily.TemperatureMax is null || daily.TemperatureMax.Count == 0 ||
            daily.TemperatureMin is null || daily.TemperatureMin.Count == 0)
        {
            throw new InvalidOperationException($"No se recibieron datos de clima para la fecha {dateStr}.");
        }

        var weatherCode = daily.WeatherCode[0];
        var minTemp = Math.Round(daily.TemperatureMin[0], 1);
        var maxTemp = Math.Round(daily.TemperatureMax[0], 1);
        var avgTemp = Math.Round((minTemp + maxTemp) / 2m, 1);

        var result = new WeatherResponseDto
        {
            Date = date,
            LocationName = $"{latParam}, {lonParam}",
            WeatherCode = weatherCode,
            WeatherSumm = MapWmoCodeToSummary(weatherCode),
            TemperatureC = avgTemp,
            TemperatureMinC = minTemp,
            TemperatureMaxC = maxTemp,
            PrecipitationProbabilityPercent = daily.PrecipitationProbabilityMax is { Count: > 0 }
                ? daily.PrecipitationProbabilityMax[0]
                : null,
            WindSpeedKph = daily.WindSpeedMax is { Count: > 0 } && daily.WindSpeedMax[0].HasValue
                ? Math.Round(daily.WindSpeedMax[0]!.Value, 1)
                : null
        };

        cache.Set(cachekey, result, ForecastCacheDuration);
        return result;
    }

    private static string MapWmoCodeToSummary(int code) => code switch
    {
        0 => "Despejado",
        1 or 2 or 3 => "Parcialmente nublado",
        45 or 48 => "Niebla",
        51 or 53 or 55 or 56 or 57 => "Llovizna",
        61 or 63 or 65 or 66 or 67 => "Lluvia",
        71 or 73 or 75 or 77 => "Nieve",
        80 or 81 or 82 => "Chaparrones",
        85 or 86 => "Nevadas",
        95 or 96 or 99 => "Tormenta eléctrica",
        _ => "Condiciones variables"
    };

    private sealed record GeocodingApiResponse(List<GeoResult>? Results);

    private sealed record GeoResult(
        string Name,
        string? Country,
        [property: JsonPropertyName("country_code")] string? CountryCode,
        double Latitude,
        double Longitude);


    private sealed record ForecastApiResponse(DailyWeatherData? Daily);                                                                                
                                                                                                                                                          
    private sealed record DailyWeatherData(                                                                                                            
            [property: JsonPropertyName("weather_code")] List<int>? WeatherCode,                                                                           
            [property: JsonPropertyName("temperature_2m_max")] List<decimal>? TemperatureMax,                                                              
            [property: JsonPropertyName("temperature_2m_min")] List<decimal>? TemperatureMin,                                                              
            [property: JsonPropertyName("precipitation_probability_max")] List<int?>? PrecipitationProbabilityMax,                                         
            [property: JsonPropertyName("wind_speed_10m_max")] List<decimal?>? WindSpeedMax); 
}
