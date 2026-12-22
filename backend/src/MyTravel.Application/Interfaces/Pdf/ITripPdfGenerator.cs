using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.DTOs.Trips;

namespace MyTravel.Application.Interfaces.Pdf;

public interface ITripPdfGenerator
{
    byte[] GenerateTripPdf(TripDetailResponseDto trip, TripBudgetSummaryDto? budgetSummary);
}
