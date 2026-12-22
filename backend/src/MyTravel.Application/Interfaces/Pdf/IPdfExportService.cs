using MyTravel.Application.DTOs.Pdf;

namespace MyTravel.Application.Interfaces.Pdf;

public interface IPdfExportService
{
    Task<(PdfExportJobDto? Job, bool IsQueueFull)> EnqueueTripPdfAsync(Guid tripId, Guid? userId, CancellationToken ct = default);

    PdfExportJobDto? GetJobStatus(Guid tripId, Guid jobId, Guid? userId);

    PdfFileResultDto? GetPdfFile(Guid tripId, Guid jobId, Guid? userId);
}
