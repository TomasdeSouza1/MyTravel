using Microsoft.Extensions.Caching.Memory;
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

  private static readonly TimeSpan Cacheltl = TimeSpan.FromMinutes(15);
  private readonly PdfExportChannel _channel; 
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly IMemoryCache _cache;
  private readonly ILogger<PdfExportBackgroundService> _logger;

  public PdfExportBackgroundService(PdfExportChannel channel,IServiceScopeFactory scopeFactory,IMemoryCache cache,ILogger<PdfExportBackgroundService> logger)
    {
        _channel = channel;
        _scopeFactory = scopeFactory;
        _cache = cache;
        _logger = logger;
    }
 
    protected override async Task ExecuteAsync(CancellationToken StopToken)
    {
        await foreach(var job in _channel.ReadAllAsync(StopToken))
        {
             UpdateState(job, state => state with
            {
                Status = PdfExportStatus.InProgress
            });

            try
            {
              using var scope = _scopeFactory.CreateScope();

              var tripService = scope.ServiceProvider.GetRequiredService<ITripService>();
              var expenseService = scope.ServiceProvider.GetRequiredService<IExpenseService>();
              var pdfGenerator = scope.ServiceProvider.GetRequiredService<ITripPdfGenerator>();

              var trip = await tripService.GetTripByIdAsync(job.TripId,job.UserId);
              if(trip is null)
              {
                  UpdateState(job, state => state with
                    {
                        Status = PdfExportStatus.Failed,
                        ErrorMessage = "Viaje no encontrado o sin permisos."
                    });
                    continue;    
              }

                var budget = await expenseService.GetExpensesByTripIdAsync(job.TripId, job.UserId);
                var pdfBytes = pdfGenerator.GenerateTripPDF(trip, budget);

                 UpdateState(job, state => state with
                {
                    Status = PdfExportStatus.Completed,
                    FileContent = pdfBytes,
                    FileName = $"itinerario-{trip.Id:N}.pdf",
                    ErrorMessage = null
                });

            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Error generando PDF para el job {JobId}", job.JobId);

                UpdateState(job, state => state with
                {
                    Status = PdfExportStatus.Failed,
                    ErrorMessage = "Ocurrió un error al generar el PDF."
                });
            }
        }
    }

    private void UpdateState(PdfExportJobTime job, Func<PdfExportJobState, PdfExportJobState> update)
    {
        var cacheKey = GetCacheKey(job.JobId);
        var current = _cache.TryGetValue<PdfExportJobState>(cacheKey, out var existing) && existing is not null 
            ? existing
            : new PdfExportJobState
            {
                JobId = job.JobId,
                TripId = job.TripId,
                RequetedByUserId = job.UserId,
                Status = PdfExportStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
        _cache.Set(cacheKey, update(current), Cacheltl);
    }

    public static string GetCacheKey(Guid jobId)=> $"pdf-job:{jobId}";














}
