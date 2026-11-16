using System;
using MyTravel.Application.DTOs.Expenses;

namespace MyTravel.Application.Interfaces.Expense;

public interface IExchangeRateService
{
  Task<decimal> GetExchangeRateAsync(string fromCurrency, string toCurrency, CancellationToken cancellationToken = default);
}
