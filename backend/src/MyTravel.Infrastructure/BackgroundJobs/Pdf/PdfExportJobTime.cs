using System;
using System.Threading.Channels;

namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public sealed record PdfExportJobTime
{
   public  Guid JobId {get;init;}
   public  Guid TripId {get;init;}
   public Guid? UserId{get;init;}
}
