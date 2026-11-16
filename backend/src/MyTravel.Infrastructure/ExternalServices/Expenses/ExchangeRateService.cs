using System;
using System.Net.Http.Json;
using MyTravel.Application.Interfaces.Expense;
using Microsoft.Extensions.Caching.Memory;

namespace MyTravel.Infrastructure.ExternalServices.Expenses;

public class ExchangeRateService(HttpClient httpClient, IMemoryCache cache) : IExchangeRateService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

    public async Task<decimal> GetExchangeRateAsync(
        string fromCurrency,
        string toCurrency,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fromCurrency);
        ArgumentException.ThrowIfNullOrWhiteSpace(toCurrency);

        var from = fromCurrency.Trim().ToUpperInvariant();
        var to = toCurrency.Trim().ToUpperInvariant();

        if (from == to)
        {
            return 1.0m;
        }

        var cacheKey = $"exchange_rates_{from}";

        if (!cache.TryGetValue(cacheKey, out Dictionary<string, decimal>? rates) || rates is null)
        {
            ExchangeRateApiResponse? response;
            try
            {
                response = await httpClient.GetFromJsonAsync<ExchangeRateApiResponse>(
                    $"https://open.er-api.com/v6/latest/{from}",
                    cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
            {
                throw new InvalidOperationException($"No se pudo consultar el servicio de tasas de cambio para la moneda '{from}'.", ex);
            }

            if (response is null ||
                !string.Equals(response.Result, "success", StringComparison.OrdinalIgnoreCase) ||
                response.Rates is null)
            {
                throw new InvalidOperationException($"No se pudo obtener la tasa de cambio para la moneda '{from}'.");
            }

            rates = response.Rates;
            cache.Set(cacheKey, rates, CacheDuration);
        }

        if (!rates.TryGetValue(to, out var rate) || rate <= 0)
        {
            throw new ArgumentException($"La moneda destino '{to}' no es válida o no está soportada.");
        }

        return rate;
    }

    private sealed record ExchangeRateApiResponse(
        string Result,
        Dictionary<string, decimal>? Rates
    );
}
