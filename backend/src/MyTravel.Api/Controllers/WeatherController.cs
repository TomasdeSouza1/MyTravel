using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyTravel.Application.DTOs.Weather;                                                                                                               
using MyTravel.Application.Interfaces.Weather;


namespace MyTravel.Api.Controllers
{
    
    [ApiController]
    public class WeatherController(IWeatherService weatherService) : ControllerBase
    {
        [HttpGet("api/weather")]
        [Authorize]
        [ProducesResponseType(typeof(WeatherResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetWeather([FromQuery]string city, [FromQuery]string? country, [FromQuery]DateOnly date, CancellationToken cancelToken)
        {
            var weather = await weatherService.GetWeatherByLocationAsync(city, country ?? string.Empty, date, cancelToken);
            return Ok(weather);
        }





    }
}
