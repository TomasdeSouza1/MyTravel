using MyTravel.Application.DTOs.Pdf;

namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public sealed record PdfExportJobState
{
    public Guid JobId { get; init; }
    public Guid TripId { get; init; }
    public Guid? RequestedByUserId { get; init; }
    public PdfExportStatus Status { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTime CreatedAt { get; init; }
    public byte[]? FileContent { get; init; }
    public string? FileName { get; init; }
}
