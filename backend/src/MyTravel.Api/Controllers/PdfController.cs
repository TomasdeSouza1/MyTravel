using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyTravel.Api.Extensions;
using MyTravel.Application.DTOs.Pdf;
using MyTravel.Application.Interfaces.Pdf;

namespace MyTravel.Api.Controllers;

[ApiController]
public class PdfController(IPdfExportService pdfExportService) : ControllerBase
{
    private Guid? GetOptionalUserId() => User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;

    [HttpPost("api/trips/{tripId:guid}/pdf")]
    [AllowAnonymous]
    [EnableRateLimiting("strict-by-ip")]
    [ProducesResponseType(typeof(PdfExportJobDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> EnqueueTripPdf(Guid tripId, CancellationToken ct)
    {
        var (job, isQueueFull) = await pdfExportService.EnqueueTripPdfAsync(tripId, GetOptionalUserId(), ct);

        if (isQueueFull)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Servicio ocupado",
                detail: "La cola de exportación de PDF está llena. Intenta nuevamente en unos momentos.");
        }

        if (job is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El viaje no existe o no tienes permiso para exportarlo.");
        }

        return AcceptedAtAction(
            nameof(GetJobStatus),
            new { tripId, jobId = job.JobId },
            job);
    }

    [HttpGet("api/trips/{tripId:guid}/pdf/{jobId:guid}/status")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PdfExportJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult GetJobStatus(Guid tripId, Guid jobId)
    {
        var status = pdfExportService.GetJobStatus(tripId, jobId, GetOptionalUserId());

        if (status is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El trabajo de exportación no existe, expiró o no tienes permiso para consultarlo.");
        }

        return Ok(status);
    }

    [HttpGet("api/trips/{tripId:guid}/pdf/{jobId:guid}/download")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult DownloadTripPdf(Guid tripId, Guid jobId)
    {
        var userId = GetOptionalUserId();
        var file = pdfExportService.GetPdfFile(tripId, jobId, userId);

        if (file is null)
        {
            var status = pdfExportService.GetJobStatus(tripId, jobId, userId);
            if (status is null)
            {
                return Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "No encontrado",
                    detail: "El trabajo de exportación no existe, expiró o no tienes permiso para descargarlo.");
            }

            if (status.Status == PdfExportStatus.Completed.ToString())
            {
                file = pdfExportService.GetPdfFile(tripId, jobId, userId);
                if (file is not null)
                {
                    return File(file.FileContent, file.ContentType, file.FileName);
                }
            }

            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "PDF no disponible",
                detail: status.ErrorMessage ?? $"El PDF aún no está listo (estado actual: {status.Status}).");
        }

        return File(file.FileContent, file.ContentType, file.FileName);
    }
}
