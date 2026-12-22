using System.Threading.Channels;

namespace MyTravel.Infrastructure.BackgroundJobs.Pdf;

public sealed class PdfExportChannel
{
    private readonly Channel<PdfExportJobItem> _channel;

    public PdfExportChannel()
    {
        var options = new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<PdfExportJobItem>(options);
    }

    public bool TryEnqueue(PdfExportJobItem item) => _channel.Writer.TryWrite(item);

    public ValueTask EnqueueAsync(PdfExportJobItem item, CancellationToken ct = default)
    {
        return _channel.Writer.WriteAsync(item, ct);
    }

    public IAsyncEnumerable<PdfExportJobItem> ReadAllAsync(CancellationToken ct)
    {
        return _channel.Reader.ReadAllAsync(ct);
    }
}
