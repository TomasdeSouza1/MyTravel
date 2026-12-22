using MyTravel.Application.DTOs.Pdf;
using MyTravel.Application.Interfaces.Pdf;
using MyTravel.Application.Interfaces.Trip;
using MyTravel.Infrastructure.BackgroundJobs.Pdf;

namespace MyTravel.Infrastructure.Services.Pdf;

public class PdfExportService : IPdfExportService
{
    private readonly ITripService _tripService;
    private readonly PdfExportChannel _channel;
    private readonly PdfExportJobStore _jobStore;

    public PdfExportService(ITripService tripService, PdfExportChannel channel, PdfExportJobStore jobStore)
    {
        _tripService = tripService;
        _channel = channel;
        _jobStore = jobStore;
    }

    public async Task<(PdfExportJobDto? Job, bool IsQueueFull)> EnqueueTripPdfAsync(
        Guid tripId,
        Guid? userId,
        CancellationToken ct = default)
    {
        if (!await _tripService.CanViewTripAsync(tripId, userId))
            return (null, false);

        var jobId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var initialState = new PdfExportJobState
        {
            JobId = jobId,
            TripId = tripId,
            RequestedByUserId = userId,
            Status = PdfExportStatus.Pending,
            CreatedAt = now
        };

        _jobStore.Set(jobId, initialState);

        var enqueued = _channel.TryEnqueue(new PdfExportJobItem
        {
            JobId = jobId,
            TripId = tripId,
            UserId = userId
        });

        if (!enqueued)
        {
            _jobStore.Remove(jobId);
            return (null, true);
        }

        return (MapToDto(initialState), false);
    }

    public PdfExportJobDto? GetJobStatus(Guid tripId, Guid jobId, Guid? userId)
    {
        var state = GetAuthorizedState(tripId, jobId, userId);
        return state is null ? null : MapToDto(state);
    }

    public PdfFileResultDto? GetPdfFile(Guid tripId, Guid jobId, Guid? userId)
    {
        var state = GetAuthorizedState(tripId, jobId, userId);
        if (state is null || state.Status != PdfExportStatus.Completed || state.FileContent is null)
            return null;

        return new PdfFileResultDto
        {
            FileContent = state.FileContent,
            FileName = state.FileName ?? $"itinerario-{tripId:N}.pdf",
            ContentType = "application/pdf"
        };
    }

    private PdfExportJobState? GetAuthorizedState(Guid tripId, Guid jobId, Guid? userId)
    {
        var state = _jobStore.Get(jobId);
        if (state is null)
            return null;

        if (state.TripId != tripId || state.RequestedByUserId != userId)
            return null;

        return state;
    }

    private static PdfExportJobDto MapToDto(PdfExportJobState state) => new()
    {
        JobId = state.JobId,
        TripId = state.TripId,
        Status = state.Status.ToString(),
        ErrorMessage = state.ErrorMessage,
        CreatedAt = state.CreatedAt
    };
}
