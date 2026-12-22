using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyTravel.Api.Extensions;
using MyTravel.Application.DTOs.Pdf;
using MyTravel.Application.Interfaces.Pdf;

namespace MyTravel.Api.Controllers.pdfController
{
    
    [ApiController]
    public class PDFController(IPdfExportService pdfExportService) : ControllerBase
    {   
        private Guid? GetOptionalUserId() => User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        
        [HttpPost("api/trips/{tripId:guid}/pdf")]
        [AllowAnonymous]
        [EnableRateLimiting("strict-by-ip")]
        [ProducesResponseType(typeof(PdfExportJobDto), StatusCodes.Status202Accepted)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> EnqueueTripPdf(Guid tripId, CancellationToken ct)
        {
            var job =await pdfExportService.EnqueueTripPdfAsync(tripId,GetOptionalUserId(),ct);
            if(job is null)
            {
                return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El viaje no existe o no tienes permiso para exportarlo."
                );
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
    public IActionResult DownloadTripPdf(Guid tripId, Guid jobId)
    {
        var file = pdfExportService.GetPdfFile(tripId, jobId, GetOptionalUserId());

        if (file is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El PDF no está disponible todavía, expiró o no tienes permiso para descargarlo.");
        }

        return File(file.FileContent, file.ContentType, file.FileName);
    }
   
    }
}
