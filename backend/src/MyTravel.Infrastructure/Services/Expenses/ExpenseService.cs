using Microsoft.EntityFrameworkCore;
using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.Interfaces.Expense;
using MyTravel.Domain.Entities;
using MyTravel.Domain.Enums;
using MyTravel.Infrastructure.Persistence;

namespace MyTravel.Infrastructure.Services.Expenses;

public class ExpenseService(
    ApplicationDbContext context,
    IExchangeRateService exchangeRateService) : IExpenseService
{
    public async Task<TripBudgetSummaryDto?> GetExpensesByTripIdAsync(Guid tripId, Guid? userId)
    {
        var trip = await context.Trips
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId);

        if (trip is null || !CanView(trip, userId)) return null;

        var expenses = await context.Expenses
            .AsNoTracking()
            .Where(e => e.TripId == tripId)
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.CreatedAt)
            .ToListAsync();

        var activityIds = expenses
            .Where(e => e.ActivityId.HasValue)
            .Select(e => e.ActivityId!.Value)
            .Distinct()
            .ToList();

        var activityNames = activityIds.Count > 0
            ? await context.Activities
                .AsNoTracking()
                .Where(a => activityIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => a.Name)
            : new Dictionary<Guid, string>();

        var expenseDtos = expenses.Select(e =>
        {
            var activityName = e.ActivityId.HasValue && activityNames.TryGetValue(e.ActivityId.Value, out var name)
                ? name
                : null;
            return MapToResponseDto(e, activityName);
        }).ToList();

        var totalSpent = expenses.Sum(e => e.ConvertedAmount);

        return new TripBudgetSummaryDto
        {
            TripId = trip.Id,
            BaseCurrency = trip.BaseCurrency,
            TotalBudget = trip.TotalBudget,
            TotalSpent = totalSpent,
            Expenses = expenseDtos
        };
    }

    public async Task<ExpenseResponseDto?> GetExpenseByIdAsync(Guid expenseId, Guid? userId)
    {
        var expense = await context.Expenses
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == expenseId);

        if (expense is null) return null;

        var trip = await context.Trips
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == expense.TripId);

        if (trip is null || !CanView(trip, userId)) return null;

        string? activityName = null;
        if (expense.ActivityId.HasValue)
        {
            activityName = await context.Activities
                .AsNoTracking()
                .Where(a => a.Id == expense.ActivityId.Value)
                .Select(a => a.Name)
                .FirstOrDefaultAsync();
        }

        return MapToResponseDto(expense, activityName);
    }

    public async Task<ExpenseResponseDto?> AddExpenseAsync(Guid tripId, Guid userId, CreateExpenseDto dto)
    {
        var trip = await context.Trips
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId);

        if (trip is null || !CanEdit(trip, userId)) return null;

        var activityName = await ResolveActivityNameAsync(dto.ActivityId, tripId);
        var currency = dto.OriginalCurrency.Trim().ToUpperInvariant();
        var rate = await exchangeRateService.GetExchangeRateAsync(currency, trip.BaseCurrency);
        var convertedAmount = Math.Round(dto.OriginalAmount * rate, 2, MidpointRounding.AwayFromZero);

        var expense = new Expense
        {
            TripId = tripId,
            ActivityId = dto.ActivityId,
            OriginalAmount = dto.OriginalAmount,
            OriginalCurrency = currency,
            ExchangeRateUsed = rate,
            ConvertedAmount = convertedAmount,
            Category = dto.Category,
            Date = dto.Date,
            Notes = dto.Notes
        };

        context.Expenses.Add(expense);
        await context.SaveChangesAsync();

        return MapToResponseDto(expense, activityName);
    }

    public async Task<ExpenseResponseDto?> UpdateExpenseAsync(Guid expenseId, Guid userId, UpdateExpenseDto dto)
    {
        var expense = await context.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId);
        if (expense is null) return null;

        var trip = await context.Trips
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == expense.TripId);

        if (trip is null || !CanEdit(trip, userId)) return null;

        var activityName = await ResolveActivityNameAsync(dto.ActivityId, trip.Id);
        var currency = dto.OriginalCurrency.Trim().ToUpperInvariant();
        var rate = string.Equals(currency, expense.OriginalCurrency, StringComparison.OrdinalIgnoreCase)
            ? expense.ExchangeRateUsed
            : await exchangeRateService.GetExchangeRateAsync(currency, trip.BaseCurrency);
        var convertedAmount = Math.Round(dto.OriginalAmount * rate, 2, MidpointRounding.AwayFromZero);

        expense.ActivityId = dto.ActivityId;
        expense.OriginalAmount = dto.OriginalAmount;
        expense.OriginalCurrency = currency;
        expense.ExchangeRateUsed = rate;
        expense.ConvertedAmount = convertedAmount;
        expense.Category = dto.Category;
        expense.Date = dto.Date;
        expense.Notes = dto.Notes;

        await context.SaveChangesAsync();

        return MapToResponseDto(expense, activityName);
    }

    public async Task<bool> DeleteExpenseAsync(Guid expenseId, Guid userId)
    {
        var expense = await context.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId);
        if (expense is null) return false;

        var trip = await context.Trips
            .AsNoTracking()
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == expense.TripId);

        if (trip is null || !CanEdit(trip, userId)) return false;

        expense.IsDeleted = true;
        await context.SaveChangesAsync();
        return true;
    }

    private async Task<string?> ResolveActivityNameAsync(Guid? activityId, Guid tripId)
    {
        if (!activityId.HasValue) return null;

        var activityName = await context.Activities
            .AsNoTracking()
            .Where(a => a.Id == activityId.Value && a.ItineraryDay!.TripId == tripId)
            .Select(a => a.Name)
            .FirstOrDefaultAsync();

        if (activityName is null)
        {
            throw new ArgumentException("La actividad especificada no existe o no pertenece a este viaje.");
        }

        return activityName;
    }

    private static bool CanView(Trip trip, Guid? userId) =>
        trip.IsPublic || (userId.HasValue && (trip.UserId == userId.Value || trip.Members.Any(m => m.UserId == userId.Value)));

    private static bool CanEdit(Trip trip, Guid userId) =>
        trip.UserId == userId || trip.Members.Any(m => m.UserId == userId && (m.Role == MemberRole.Owner || m.Role == MemberRole.Editor));

    private static ExpenseResponseDto MapToResponseDto(Expense expense, string? activityName) => new()
    {
        Id = expense.Id,
        TripId = expense.TripId,
        ActivityId = expense.ActivityId,
        ActivityName = activityName,
        OriginalAmount = expense.OriginalAmount,
        OriginalCurrency = expense.OriginalCurrency,
        ExchangeRate = expense.ExchangeRateUsed,
        ConvertedAmount = expense.ConvertedAmount,
        Category = expense.Category,
        Date = expense.Date,
        Notes = expense.Notes
    };
}
