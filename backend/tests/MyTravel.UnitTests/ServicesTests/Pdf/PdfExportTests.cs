using MyTravel.Application.DTOs.Activities;
using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.DTOs.Flights;
using MyTravel.Application.DTOs.ItineraryDays;
using MyTravel.Application.DTOs.Trips;
using MyTravel.Application.Interfaces.Trip;
using MyTravel.Domain.Enums;
using MyTravel.Infrastructure.BackgroundJobs.Pdf;
using MyTravel.Infrastructure.Services.Pdf;

namespace MyTravel.UnitTests.ServicesTests.Pdf;

public class PdfExportTests
{
    [Fact]
    public void GenerateTripPdf_WithFullTripAndLongDescription_ReturnsValidPdfBytes()
    {
        var generator = new TripPdfGenerator();
        var tripId = Guid.NewGuid();
        var dayId = Guid.NewGuid();

        var trip = new TripDetailResponseDto
        {
            Id = tripId,
            UserId = Guid.NewGuid(),
            Title = "Viaje completo por Japón",
            Description = new string('A', 5000),
            DestinationCountry = "Japón",
            DestinationCity = "Tokio",
            BaseCurrency = "USD",
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 10),
            TotalBudget = 4500m,
            IsPublic = false,
            CanEdit = true,
            CreatedAt = DateTime.UtcNow,
            Flights =
            [
                new FlightResponseDto
                {
                    Id = Guid.NewGuid(),
                    TripId = tripId,
                    Airline = "ANA",
                    FlightNumber = "NH101",
                    DepartureAirport = "EZE",
                    ArrivalAirport = "HND",
                    DepartureTime = new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc),
                    ArrivalTime = new DateTime(2026, 10, 2, 14, 30, 0, DateTimeKind.Utc),
                    BookingReference = "ABC123",
                    Terminal = "T3",
                    Gate = "42",
                    SeatNumber = "14A",
                    Notes = "Llegar 3 horas antes"
                }
            ],
            Days =
            [
                new ItineraryDayResponseDto
                {
                    Id = dayId,
                    TripId = tripId,
                    DayNumber = 1,
                    Date = new DateOnly(2026, 10, 2),
                    LocationCountry = "Japón",
                    LocationCity = "Tokio",
                    WeatherSumm = "Despejado",
                    TemperatureC = 21.5m,
                    Notes = "Activar JR Pass en el aeropuerto",
                    Activities =
                    [
                        new ActivityResponseDto
                        {
                            Id = Guid.NewGuid(),
                            ItineraryDayId = dayId,
                            Name = "Templo Senso-ji",
                            Category = ActivityCategory.Attraction,
                            Latitude = 35.7148,
                            Longitude = 139.7967,
                            Address = "2-3-1 Asakusa, Taito City, Tokyo",
                            StartTime = new TimeOnly(9, 0),
                            EndTime = new TimeOnly(11, 30),
                            OrderIndex = 1,
                            BookingReference = "TK-99",
                            Notes = "Ir temprano para evitar multitudes"
                        }
                    ]
                }
            ]
        };

        var budgetSummary = new TripBudgetSummaryDto
        {
            TripId = tripId,
            BaseCurrency = "USD",
            TotalBudget = 4500m,
            TotalSpent = 320.50m,
            Expenses =
            [
                new ExpenseResponseDto
                {
                    Id = Guid.NewGuid(),
                    TripId = tripId,
                    ActivityName = "Templo Senso-ji",
                    OriginalAmount = 15000m,
                    OriginalCurrency = "JPY",
                    ExchangeRate = 0.0067m,
                    ConvertedAmount = 100.50m,
                    Category = ExpenseCategory.Tickets,
                    Date = new DateOnly(2026, 10, 2),
                    Notes = "Entradas y recuerdos"
                }
            ]
        };

        var pdfBytes = generator.GenerateTripPdf(trip, budgetSummary);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public void GenerateTripPdf_PublicTripWithoutFlightsBudgetOrDays_ReturnsValidPdfBytes()
    {
        var generator = new TripPdfGenerator();

        var trip = new TripDetailResponseDto
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Escapada mínima pública",
            Description = null,
            DestinationCountry = string.Empty,
            DestinationCity = string.Empty,
            BaseCurrency = "USD",
            StartDate = new DateOnly(2026, 11, 1),
            EndDate = new DateOnly(2026, 11, 3),
            TotalBudget = 0m,
            IsPublic = true,
            CanEdit = false,
            CreatedAt = DateTime.UtcNow,
            Flights = [],
            Days = []
        };

        var pdfBytes = generator.GenerateTripPdf(trip, budgetSummary: null);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public async Task EnqueueTripPdfAsync_WhenCannotViewTrip_ReturnsNullAndNotQueueFull()
    {
        using var jobStore = new PdfExportJobStore();
        var channel = new PdfExportChannel();
        var service = new PdfExportService(new StubTripService(canView: false), channel, jobStore);

        var (job, isQueueFull) = await service.EnqueueTripPdfAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Null(job);
        Assert.False(isQueueFull);
    }

    [Fact]
    public async Task EnqueueTripPdfAsync_WhenAuthorized_EnqueuesAndIsolatesByUserAndTrip()
    {
        using var jobStore = new PdfExportJobStore();
        var channel = new PdfExportChannel();
        var service = new PdfExportService(new StubTripService(canView: true), channel, jobStore);

        var tripId = Guid.NewGuid();
        var otherTripId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var (job, isQueueFull) = await service.EnqueueTripPdfAsync(tripId, ownerId);

        Assert.NotNull(job);
        Assert.False(isQueueFull);
        Assert.Equal(tripId, job.TripId);
        Assert.Equal("Pending", job.Status);

        var statusForOwner = service.GetJobStatus(tripId, job.JobId, ownerId);
        Assert.NotNull(statusForOwner);
        Assert.Equal(job.JobId, statusForOwner.JobId);
        Assert.Equal(tripId, statusForOwner.TripId);
        Assert.Equal("Pending", statusForOwner.Status);

        Assert.Null(service.GetJobStatus(tripId, job.JobId, otherUserId));
        Assert.Null(service.GetJobStatus(otherTripId, job.JobId, ownerId));
        Assert.Null(service.GetPdfFile(tripId, job.JobId, ownerId));
    }

    [Fact]
    public async Task EnqueueTripPdfAsync_WhenQueueIsFull_ReturnsQueueFullAndDoesNotLeaveOrphanState()
    {
        using var jobStore = new PdfExportJobStore();
        var channel = new PdfExportChannel();
        var service = new PdfExportService(new StubTripService(canView: true), channel, jobStore);

        var tripId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();

        for (var i = 0; i < 100; i++)
        {
            var (enqueuedJob, full) = await service.EnqueueTripPdfAsync(tripId, ownerId);
            Assert.NotNull(enqueuedJob);
            Assert.False(full);
        }

        var (job, isQueueFull) = await service.EnqueueTripPdfAsync(tripId, ownerId);

        Assert.Null(job);
        Assert.True(isQueueFull);
    }

    private static void AssertValidPdf(byte[] pdfBytes)
    {
        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 5, "El PDF generado no debe estar vacío.");
        Assert.Equal((byte)0x25, pdfBytes[0]); // %
        Assert.Equal((byte)0x50, pdfBytes[1]); // P
        Assert.Equal((byte)0x44, pdfBytes[2]); // D
        Assert.Equal((byte)0x46, pdfBytes[3]); // F
        Assert.Equal((byte)0x2D, pdfBytes[4]); // -
    }

    private sealed class StubTripService(bool canView) : ITripService
    {
        public Task<bool> CanViewTripAsync(Guid tripId, Guid? userId) => Task.FromResult(canView);

        public Task<TripResponseDto> CreateTripAsync(Guid userId, CreateTripDto dto) =>
            throw new NotImplementedException();

        public Task<IEnumerable<TripResponseDto>> GetUserTripAsync(Guid userId) =>
            throw new NotImplementedException();

        public Task<IEnumerable<TripResponseDto>> GetPublicTripsAsync() =>
            throw new NotImplementedException();

        public Task<TripDetailResponseDto?> GetTripByIdAsync(Guid tripId, Guid? userId) =>
            throw new NotImplementedException();

        public Task<TripResponseDto?> UpdateTripAsync(Guid tripId, Guid userId, UpdateTripDto dto) =>
            throw new NotImplementedException();

        public Task<bool> DeleteTripAsync(Guid tripId, Guid userId) =>
            throw new NotImplementedException();
    }
}
