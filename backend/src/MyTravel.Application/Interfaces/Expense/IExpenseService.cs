using System;
using MyTravel.Application.DTOs.Expenses;

namespace MyTravel.Application.Interfaces.Expense;

public interface IExpenseService
{
   Task<TripBudgetSummaryDto?> GetExpensesByTripIdAsync(Guid tripId, Guid? userId);                                                                 
    Task<ExpenseResponseDto?> GetExpenseByIdAsync(Guid expenseId, Guid? userId);                                                                     
    Task<ExpenseResponseDto?> AddExpenseAsync(Guid tripId, Guid userId, CreateExpenseDto dto);                                                       
    Task<ExpenseResponseDto?> UpdateExpenseAsync(Guid expenseId, Guid userId, UpdateExpenseDto dto);                                                 
    Task<bool> DeleteExpenseAsync(Guid expenseId, Guid userId);
}
