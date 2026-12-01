using System;

namespace MyTravel.Application.DTOs.Expenses;

public sealed record TripBudgetSummaryDto
{
    public Guid TripId { get; init; }
    public string BaseCurrency { get; init; } = string.Empty;
    public decimal TotalBudget { get; init; }
    public decimal TotalSpent { get; init; } 
    public decimal RemainingBudget => TotalBudget - TotalSpent; 
    public IEnumerable<ExpenseResponseDto> Expenses { get; init; } = Enumerable.Empty<ExpenseResponseDto>();


}
