using System;
using MyTravel.Domain.Enums;

namespace MyTravel.Application.DTOs.Expenses;

public sealed record ExpenseResponseDto
{
    public Guid Id { get; init; }
    public string? ActivityName { get; init; }
    public Guid TripId { get; init; }
    public Guid? ActivityId { get; init; }
    public decimal OriginalAmount { get; init; }  
    public decimal ExchangeRate { get; init; }
    public decimal ConvertedAmount { get; init; }
    public string OriginalCurrency { get; init; } = string.Empty;  
    public ExpenseCategory Category { get; init; }
    public DateOnly Date { get; init; }
    public string? Notes { get; init; }
}
