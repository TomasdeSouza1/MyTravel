using System;
using System.ComponentModel;
using MyTravel.Application.DTOs;
using MyTravel.Application.DTOs.Pdf;

namespace MyTravel.Application.Interfaces.Pdf;

public interface IPdfExportService
{
    public Task<PdfExportJobDto?> EnqueueTripPdfAsync(Guid tripId, Guid? UserId, CancellationToken ct = default);

    public PdfExportJobDto? GetJobStatus(Guid tripId, Guid jobId, Guid? userId);

    public PdfFileResultDto? GetPdfFile(Guid tripId, Guid jobId, Guid? userId);
}
