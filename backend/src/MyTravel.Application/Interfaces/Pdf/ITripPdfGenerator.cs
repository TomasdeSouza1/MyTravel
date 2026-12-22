using System;
using MyTravel.Application.DTOs;
using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.DTOs.Trips;
namespace MyTravel.Application.Interfaces.Pdf;

public interface ITripPdfGenerator
{
    public byte[] GenerateTripPDF(TripDetailResponseDto trip, TripBudgetSummaryDto? BudgetSumm);
}
