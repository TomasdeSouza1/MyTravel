using Microsoft.Extensions.Caching.Memory;
using MyTravel.Application.DTOs.Pdf;

namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public sealed class PdfExportJobStore : IDisposable
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);
    private readonly MemoryCache _cache = new(new MemoryCacheOptions
    {
        SizeLimit = 50 * 1024 * 1024
    });

    public void Set(Guid jobId, PdfExportJobState state)
    {
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheTtl,
            Size = Math.Max(1024L, state.FileContent?.Length ?? 1024L)
        };

        _cache.Set(jobId, state, options);
    }

    public PdfExportJobState? Get(Guid jobId)
    {
        return _cache.TryGetValue<PdfExportJobState>(jobId, out var state) ? state : null;
    }

    public void Remove(Guid jobId)
    {
        _cache.Remove(jobId);
    }

    public void Update(PdfExportJobItem job, Func<PdfExportJobState, PdfExportJobState> update)
    {
        var current = Get(job.JobId) ?? new PdfExportJobState
        {
            JobId = job.JobId,
            TripId = job.TripId,
            RequestedByUserId = job.UserId,
            Status = PdfExportStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        Set(job.JobId, update(current));
    }

    public void Dispose() => _cache.Dispose();
}
