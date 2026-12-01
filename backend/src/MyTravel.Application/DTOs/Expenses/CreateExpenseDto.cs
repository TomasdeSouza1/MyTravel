using System;
using MyTravel.Domain.Enums;

namespace MyTravel.Application.DTOs.Expenses;

public sealed record CreateExpenseDto
{
    public Guid? ActivityId { get; init; }
    public decimal OriginalAmount { get; init; }  
    public string OriginalCurrency { get; init; } = string.Empty;  
    public ExpenseCategory Category { get; init; }
    public DateOnly Date { get; init; } 
    public string? Notes { get; init; }
}
