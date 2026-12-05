using GastosBot.Models;

namespace GastosBot.Extraction;

public interface IExpenseExtractor
{
    /// <summary>Interpreta un mensaje de texto como gasto. <paramref name="today"/> es la fecha local.</summary>
    Task<ExtractionResult> ExtractFromTextAsync(string text, DateOnly today, CancellationToken ct);

    // Fase 2: ExtractFromImageAsync(byte[] image, string mediaType, string? caption, ...)
}
