namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public sealed record PdfExportJobItem
{
    public Guid JobId { get; init; }
    public Guid TripId { get; init; }
    public Guid? UserId { get; init; }
}
