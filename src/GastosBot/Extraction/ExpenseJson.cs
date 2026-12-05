using System.Globalization;
using System.Text.Json;
using GastosBot.Models;

namespace GastosBot.Extraction;

/// <summary>
/// Esquema JSON que Claude debe respetar (structured outputs) y validación de su respuesta.
/// Se separa del cliente de Claude para poder probarlo sin llamar a la API.
/// </summary>
public static class ExpenseJson
{
    public static Dictionary<string, JsonElement> Schema() => new()
    {
        ["type"] = JsonSerializer.SerializeToElement("object"),
        ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        ["required"] = JsonSerializer.SerializeToElement(new[]
        {
            "es_gasto", "fecha", "monto", "moneda", "categoria", "medio_pago", "descripcion", "falta",
        }),
        ["properties"] = JsonSerializer.SerializeToElement(new Dictionary<string, object>
        {
            ["es_gasto"] = new { type = "boolean", description = "false si el mensaje no describe un gasto" },
            ["fecha"] = new { type = "string", description = "Fecha del gasto en formato YYYY-MM-DD" },
            ["monto"] = new { type = "number", description = "Monto positivo; 0 si el mensaje no lo indica" },
            ["moneda"] = new { type = "string", @enum = Currencies.All },
            ["categoria"] = new { type = "string", @enum = Categories.All },
            ["medio_pago"] = new { type = "string", @enum = PaymentMethods.All },
            ["descripcion"] = new { type = "string", description = "Descripción corta, en minúsculas" },
            ["falta"] = new { type = "string", description = "Qué dato falta para cargar el gasto, o cadena vacía" },
        }),
    };

    public static ExtractionResult Parse(string json, DateOnly today)
    {
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(json).RootElement;
        }
        catch (JsonException)
        {
            return ExtractionResult.Fail("No pude interpretar el mensaje. Probá de nuevo.");
        }

        if (root.TryGetProperty("es_gasto", out var esGasto) && esGasto.ValueKind == JsonValueKind.False)
        {
            return ExtractionResult.Fail(
                "No parece un gasto. Escribime algo como «almuerzo 12500 con tarjeta».");
        }

        var falta = GetString(root, "falta");
        var monto = root.TryGetProperty("monto", out var m) && m.ValueKind == JsonValueKind.Number
            ? m.GetDecimal()
            : 0m;

        if (monto <= 0)
        {
            return ExtractionResult.Fail(string.IsNullOrWhiteSpace(falta)
                ? "No encontré el monto. ¿Cuánto fue?"
                : $"Me falta un dato: {falta}");
        }

        var fecha = DateOnly.TryParseExact(GetString(root, "fecha"), "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : today;
        // Un gasto "futuro" casi siempre es un error de interpretación del año.
        if (fecha > today) fecha = today;

        var expense = new Expense(
            fecha,
            Math.Round(monto, 2),
            OneOf(GetString(root, "moneda"), Currencies.All, "ARS"),
            OneOf(GetString(root, "categoria"), Categories.All, "Otros"),
            OneOf(GetString(root, "medio_pago"), PaymentMethods.All, "Otro"),
            GetString(root, "descripcion").Trim());

        return ExtractionResult.Ok(expense);
    }

    private static string GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static string OneOf(string value, string[] allowed, string fallback) =>
        allowed.FirstOrDefault(a => string.Equals(a, value, StringComparison.OrdinalIgnoreCase)) ?? fallback;
}
