using System;

namespace MyTravel.Application.DTOs.Pdf;

public sealed record PdfExportJobDto
{
    public Guid JobId { get; init; }
    public Guid TravelId { get; init; }
    public string Status { get; init; }= string.Empty;
    public string? ErrorMessage { get; init; } 
    public DateTime CreatedAt { get; init; }

}
