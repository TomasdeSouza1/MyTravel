using System;
using Microsoft.Extensions.Caching.Memory;
using MyTravel.Application.DTOs.Pdf;
using MyTravel.Application.Interfaces.Pdf;
using MyTravel.Application.Interfaces.Trip;
using MyTravel.Infrastructure.BackgroundJobs.Pdf;

namespace MyTravel.Infrastructure.Services.Pdf;

public class PdfExportService : IPdfExportService 
{
   private static readonly TimeSpan Cacheltl = TimeSpan.FromMinutes(15);
   private readonly ITripService PrtripService;
   private readonly PdfExportChannel Prchannel;
   private readonly IMemoryCache Prcache;

    public PdfExportService(ITripService tripService,PdfExportChannel channel,IMemoryCache cache)
    {
        PrtripService = tripService;
        Prchannel = channel;
        Prcache = cache;
    }

    public async Task<PdfExportJobDto?> EnqueueTripPdfAsync(Guid tripId,Guid? userId,CancellationToken ct = default)
    {
        var trip = await PrtripService.GetTripByIdAsync(tripId,userId);
        if(trip is null)
            return null;


        var jobId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var initialState = new PdfExportJobState
        {
            JobId = jobId,
            TripId = tripId,
            RequetedByUserId = userId,
            Status = PdfExportStatus.Pending,
            CreatedAt = now
        };
        var cachedkey = PdfExportBackgroundService.GetCacheKey(jobId);
        Prcache.Set(cachedkey,initialState,Cacheltl);
        

        await Prchannel.EnqueueAsync(new PdfExportJobTime
        {
            JobId = jobId,
            TripId = tripId,
            UserId = userId
        },ct);

        return MapToDto(initialState);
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
            FileContent= state.FileContent,
            FileName = state.FileName ?? $"itinerario-{tripId:N}.pdf",
            ContentType = "application/pdf"
        };

        
    }
private PdfExportJobState? GetAuthorizedState(Guid tripId, Guid jobId, Guid? userId)
    {
        var cacheKey = PdfExportBackgroundService.GetCacheKey(jobId);
        if (!Prcache.TryGetValue<PdfExportJobState>(cacheKey, out var state) || state is null)
            return null;

        if (state.TripId != tripId || state.RequetedByUserId != userId)
            return null;

        return state;
    }

    private static PdfExportJobDto MapToDto(PdfExportJobState state) => new()
    {
        JobId = state.JobId,
        TravelId = state.TripId,
        Status = state.Status.ToString(),
        ErrorMessage = state.ErrorMessage,
        CreatedAt = state.CreatedAt
    };




}
