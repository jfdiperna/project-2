using System.Globalization;
using GastosBot.Models;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Options;

namespace GastosBot.Storage;

/// <summary>
/// Guarda los gastos en una pestaña de Google Sheets.
/// Columnas: Fecha | Monto | Moneda | Categoría | Medio de pago | Descripción | Texto original | Cargado el | UpdateId.
/// La fila 1 son los encabezados.
/// </summary>
public sealed class SheetsExpenseStore(SheetsService sheets, IOptions<BotOptions> options) : IExpenseStore
{
    public static readonly string[] Headers =
    [
        "Fecha", "Monto", "Moneda", "Categoría", "Medio de pago", "Descripción", "Texto original", "Cargado el", "UpdateId",
    ];

    private readonly BotOptions _options = options.Value;
    private string Range => $"'{_options.SheetName}'!A:I";

    public async Task AppendAsync(ExpenseRecord record, CancellationToken ct)
    {
        var e = record.Expense;
        var row = new List<object>
        {
            e.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            e.Monto,
            e.Moneda,
            e.Categoria,
            e.MedioPago,
            // El apóstrofo evita que Sheets interprete el texto (por ejemplo, "=..." como fórmula).
            "'" + e.Descripcion,
            "'" + record.TextoOriginal,
            record.CargadoEl.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            record.UpdateId,
        };

        var request = sheets.Spreadsheets.Values.Append(
            new ValueRange { Values = [row] }, _options.SpreadsheetId, Range);
        request.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
        request.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;
        await request.ExecuteAsync(ct);
    }

    public async Task<Expense?> RemoveLastAsync(CancellationToken ct)
    {
        var rows = await ReadRowsAsync(ct);
        // rows[0] son los encabezados.
        var lastIndex = rows.Count - 1;
        while (lastIndex >= 1 && rows[lastIndex].All(c => string.IsNullOrWhiteSpace(c?.ToString())))
        {
            lastIndex--;
        }
        if (lastIndex < 1) return null;

        var removed = ToExpense(rows[lastIndex]);

        var sheetId = await GetSheetIdAsync(ct);
        var delete = new Request
        {
            DeleteDimension = new DeleteDimensionRequest
            {
                Range = new DimensionRange
                {
                    SheetId = sheetId,
                    Dimension = "ROWS",
                    StartIndex = lastIndex,
                    EndIndex = lastIndex + 1,
                },
            },
        };
        await sheets.Spreadsheets.BatchUpdate(
            new BatchUpdateSpreadsheetRequest { Requests = [delete] }, _options.SpreadsheetId).ExecuteAsync(ct);

        return removed;
    }

    public async Task<IReadOnlyList<Expense>> GetMonthAsync(int year, int month, CancellationToken ct)
    {
        var rows = await ReadRowsAsync(ct);
        return rows.Skip(1)
            .Select(ToExpense)
            .OfType<Expense>()
            .Where(e => e.Fecha.Year == year && e.Fecha.Month == month)
            .ToList();
    }

    private async Task<IList<IList<object>>> ReadRowsAsync(CancellationToken ct)
    {
        var request = sheets.Spreadsheets.Values.Get(_options.SpreadsheetId, Range);
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
        request.DateTimeRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.DateTimeRenderOptionEnum.SERIALNUMBER;
        var response = await request.ExecuteAsync(ct);
        return response.Values ?? new List<IList<object>>();
    }

    private async Task<int> GetSheetIdAsync(CancellationToken ct)
    {
        var spreadsheet = await sheets.Spreadsheets.Get(_options.SpreadsheetId).ExecuteAsync(ct);
        var sheet = spreadsheet.Sheets.FirstOrDefault(s => s.Properties.Title == _options.SheetName)
            ?? throw new InvalidOperationException($"No existe la pestaña '{_options.SheetName}'.");
        return sheet.Properties.SheetId ?? 0;
    }

    /// <summary>Convierte una fila leída de la planilla en gasto. Devuelve null si la fila no es válida.</summary>
    internal static Expense? ToExpense(IList<object> row)
    {
        string Cell(int i) => i < row.Count ? Convert.ToString(row[i], CultureInfo.InvariantCulture) ?? "" : "";

        DateOnly? fecha = row.Count > 0 ? row[0] switch
        {
            // Con SERIAL_NUMBER las fechas llegan como número de serie (días desde 1899-12-30).
            double serial => DateOnly.FromDateTime(DateTime.FromOADate(serial)),
            long serial => DateOnly.FromDateTime(DateTime.FromOADate(serial)),
            string s when DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) => d,
            _ => null,
        } : null;

        if (fecha is null ||
            !decimal.TryParse(Cell(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var monto))
        {
            return null;
        }

        return new Expense(fecha.Value, monto, Cell(2), Cell(3), Cell(4), Cell(5));
    }
}
