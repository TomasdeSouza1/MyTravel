using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MyTravel.Application.DTOs.Pdf;
using MyTravel.Application.Interfaces.Expense;
using MyTravel.Application.Interfaces.Pdf;
using MyTravel.Application.Interfaces.Trip;

namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public class PdfExportBackgroundService : BackgroundService
{
    private readonly PdfExportChannel _channel;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PdfExportJobStore _jobStore;
    private readonly ILogger<PdfExportBackgroundService> _logger;

    public PdfExportBackgroundService(
        PdfExportChannel channel,
        IServiceScopeFactory scopeFactory,
        PdfExportJobStore jobStore,
        ILogger<PdfExportBackgroundService> logger)
    {
        _channel = channel;
        _scopeFactory = scopeFactory;
        _jobStore = jobStore;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _channel.ReadAllAsync(stoppingToken))
        {
            _jobStore.Update(job, state => state with
            {
                Status = PdfExportStatus.InProgress
            });

            try
            {
                using var scope = _scopeFactory.CreateScope();

                var tripService = scope.ServiceProvider.GetRequiredService<ITripService>();
                var expenseService = scope.ServiceProvider.GetRequiredService<IExpenseService>();
                var pdfGenerator = scope.ServiceProvider.GetRequiredService<ITripPdfGenerator>();

                var trip = await tripService.GetTripByIdAsync(job.TripId, job.UserId);
                if (trip is null)
                {
                    _jobStore.Update(job, state => state with
                    {
                        Status = PdfExportStatus.Failed,
                        ErrorMessage = "Viaje no encontrado o sin permisos."
                    });
                    continue;
                }

                var budget = await expenseService.GetExpensesByTripIdAsync(job.TripId, job.UserId);
                var pdfBytes = pdfGenerator.GenerateTripPdf(trip, budget);

                _jobStore.Update(job, state => state with
                {
                    Status = PdfExportStatus.Completed,
                    FileContent = pdfBytes,
                    FileName = $"itinerario-{trip.Id:N}.pdf",
                    ErrorMessage = null
                });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando PDF para el job {JobId}", job.JobId);

                _jobStore.Update(job, state => state with
                {
                    Status = PdfExportStatus.Failed,
                    ErrorMessage = "Ocurrió un error al generar el PDF."
                });
            }
        }
    }
}
