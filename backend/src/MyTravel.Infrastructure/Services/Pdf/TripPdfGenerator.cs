using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.DTOs.Flights;
using MyTravel.Application.DTOs.ItineraryDays;
using MyTravel.Application.DTOs.Trips;
using MyTravel.Application.Interfaces.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyTravel.Infrastructure.Services.Pdf;

public sealed class TripPdfGenerator : ITripPdfGenerator
{
    static TripPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateTripPdf(TripDetailResponseDto trip, TripBudgetSummaryDto? budgetSummary)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Element(c => ComposeHeader(c, trip));

                    if (budgetSummary is not null)
                        col.Item().Element(c => ComposeBudget(c, budgetSummary));

                    if (trip.Flights.Count > 0)
                        col.Item().Element(c => ComposeFlights(c, trip.Flights));

                    col.Item().Element(c => ComposeDays(c, trip.Days));
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Darken1));
                    text.Span("MyTravel  •  Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, TripDetailResponseDto trip)
    {
        container.Column(col =>
        {
            col.Spacing(4);
            col.Item().Text(trip.Title).FontSize(20).Bold().FontColor(Colors.Blue.Darken3);

            var destination = string.Join(", ", new[] { trip.DestinationCity, trip.DestinationCountry }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            var dateRange = $"{trip.StartDate:dd/MM/yyyy} - {trip.EndDate:dd/MM/yyyy}";
            var subtitle = string.IsNullOrEmpty(destination) ? dateRange : $"{destination}  •  {dateRange}";

            col.Item().Text(subtitle)
                .FontSize(11).SemiBold().FontColor(Colors.Grey.Darken2);

            if (!string.IsNullOrWhiteSpace(trip.Description))
                col.Item().Text(trip.Description).FontSize(9.5f).FontColor(Colors.Grey.Darken1);

            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
        });
    }

    private static void ComposeBudget(IContainer container, TripBudgetSummaryDto budget)
    {
        container.Background(Colors.Grey.Lighten4).Padding(10).Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Resumen de Presupuesto").FontSize(12).Bold().FontColor(Colors.Blue.Darken2);

            col.Item().Row(row =>
            {
                row.RelativeItem().Text($"Presupuesto: {budget.TotalBudget:N2} {budget.BaseCurrency}").SemiBold();
                row.RelativeItem().Text($"Gastado: {budget.TotalSpent:N2} {budget.BaseCurrency}").SemiBold();
                row.RelativeItem().Text($"Disponible: {budget.RemainingBudget:N2} {budget.BaseCurrency}")
                    .SemiBold()
                    .FontColor(budget.RemainingBudget < 0 ? Colors.Red.Darken2 : Colors.Green.Darken2);
            });
        });
    }

    private static void ComposeFlights(IContainer container, List<FlightResponseDto> flights)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Vuelos").FontSize(13).Bold().FontColor(Colors.Blue.Darken2);

            foreach (var flight in flights.OrderBy(f => f.DepartureTime))
            {
                col.Item().ShowEntire().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(card =>
                {
                    card.Spacing(2);
                    card.Item().Text($"{flight.Airline} {flight.FlightNumber}  •  {flight.DepartureAirport} → {flight.ArrivalAirport}")
                        .SemiBold();

                    card.Item().Text($"Salida: {flight.DepartureTime:dd/MM/yyyy HH:mm}  |  Llegada: {flight.ArrivalTime:dd/MM/yyyy HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);

                    var details = new List<string>();
                    if (!string.IsNullOrWhiteSpace(flight.BookingReference)) details.Add($"Reserva: {flight.BookingReference}");
                    if (!string.IsNullOrWhiteSpace(flight.Terminal)) details.Add($"Terminal: {flight.Terminal}");
                    if (!string.IsNullOrWhiteSpace(flight.Gate)) details.Add($"Puerta: {flight.Gate}");
                    if (!string.IsNullOrWhiteSpace(flight.SeatNumber)) details.Add($"Asiento: {flight.SeatNumber}");

                    if (details.Count > 0)
                        card.Item().Text(string.Join("  •  ", details)).FontSize(9).FontColor(Colors.Grey.Darken1);

                    if (!string.IsNullOrWhiteSpace(flight.Notes))
                        card.Item().Text($"Nota: {flight.Notes}").FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
                });
            }
        });
    }

    private static void ComposeDays(IContainer container, List<ItineraryDayResponseDto> days)
    {
        container.Column(col =>
        {
            col.Spacing(10);
            col.Item().Text("Itinerario").FontSize(13).Bold().FontColor(Colors.Blue.Darken2);

            if (days.Count == 0)
            {
                col.Item().Text("Este viaje todavía no tiene días cargados.").Italic().FontColor(Colors.Grey.Darken1);
                return;
            }

            foreach (var day in days.OrderBy(d => d.DayNumber))
            {
                col.Item().Column(dayCol =>
                {
                    dayCol.Spacing(4);

                    var location = string.Join(", ", new[] { day.LocationCity, day.LocationCountry }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    var dayHeader = string.IsNullOrEmpty(location)
                        ? $"Día {day.DayNumber} — {day.Date:dd/MM/yyyy}"
                        : $"Día {day.DayNumber} — {day.Date:dd/MM/yyyy}  ({location})";

                    dayCol.Item().Background(Colors.Blue.Lighten5).Padding(6)
                        .Text(dayHeader)
                        .FontSize(11).Bold().FontColor(Colors.Blue.Darken3);

                    if (!string.IsNullOrWhiteSpace(day.WeatherSumm) || day.TemperatureC.HasValue)
                    {
                        var temp = day.TemperatureC.HasValue ? $"{day.TemperatureC.Value:0.#}°C" : "";
                        dayCol.Item().Text($"Clima: {day.WeatherSumm} {temp}".Trim())
                            .FontSize(9).FontColor(Colors.Grey.Darken2);
                    }

                    if (!string.IsNullOrWhiteSpace(day.Notes))
                        dayCol.Item().Text($"Nota del día: {day.Notes}").FontSize(9).Italic().FontColor(Colors.Grey.Darken1);

                    foreach (var activity in day.Activities.OrderBy(a => a.OrderIndex))
                    {
                        dayCol.Item().ShowEntire().PaddingLeft(8).BorderLeft(2).BorderColor(Colors.Blue.Lighten2).PaddingLeft(6).Column(act =>
                        {
                            act.Spacing(1);
                            act.Item().Text($"{activity.StartTime:HH:mm} - {activity.EndTime:HH:mm}  |  {activity.Name} [{activity.Category}]")
                                .SemiBold();

                            if (!string.IsNullOrWhiteSpace(activity.Address))
                                act.Item().Text(activity.Address).FontSize(9).FontColor(Colors.Grey.Darken2);

                            if (!string.IsNullOrWhiteSpace(activity.BookingReference))
                                act.Item().Text($"Reserva: {activity.BookingReference}").FontSize(9).FontColor(Colors.Grey.Darken1);

                            if (!string.IsNullOrWhiteSpace(activity.Notes))
                                act.Item().Text($"Nota: {activity.Notes}").FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
                        });
                    }
                });
            }
        });
    }
}
