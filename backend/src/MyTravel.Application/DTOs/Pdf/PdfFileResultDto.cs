using System;

namespace MyTravel.Application.DTOs.Pdf;

public sealed record PdfFileResultDto
{
    public byte[] FileContent { get; init; } = Array.Empty<byte>();
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
}
