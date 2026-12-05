using System.Globalization;
using System.Text.RegularExpressions;
using GastosBot.Models;

namespace GastosBot.Extraction;

/// <summary>
/// Extractor muy simple, sin IA, solo para probar el bot localmente sin API key:
/// toma el primer número como monto y el resto del texto como descripción.
/// </summary>
public sealed partial class LocalExpenseExtractor : IExpenseExtractor
{
    public Task<ExtractionResult> ExtractFromTextAsync(string text, DateOnly today, CancellationToken ct)
    {
        var match = NumberRegex().Match(text);
        if (!match.Success)
        {
            return Task.FromResult(ExtractionResult.Fail("No encontré el monto. ¿Cuánto fue?"));
        }

        var monto = decimal.Parse(match.Value.Replace(".", ""), CultureInfo.InvariantCulture);
        var descripcion = text.Remove(match.Index, match.Length).Trim();
        return Task.FromResult(ExtractionResult.Ok(
            new Expense(today, monto, "ARS", "Otros", "Otro", descripcion)));
    }

    [GeneratedRegex(@"\d[\d.]*")]
    private static partial Regex NumberRegex();
}
