namespace GastosBot.Models;

public static class Currencies
{
    public static readonly string[] All = ["ARS", "USD", "EUR"];

    public static string Symbol(string currency) => currency switch
    {
        "USD" => "US$",
        "EUR" => "€",
        _ => "$",
    };
}

public static class Categories
{
    public static readonly string[] All =
    [
        "Comida", "Supermercado", "Transporte", "Hogar", "Servicios", "Salud",
        "Entretenimiento", "Ropa", "Educación", "Viajes", "Otros",
    ];
}

public static class PaymentMethods
{
    public static readonly string[] All = ["Efectivo", "Débito", "Crédito", "Transferencia", "Otro"];
}

/// <summary>Un gasto ya interpretado.</summary>
public sealed record Expense(
    DateOnly Fecha,
    decimal Monto,
    string Moneda,
    string Categoria,
    string MedioPago,
    string Descripcion);

/// <summary>Un gasto tal como queda guardado en la planilla.</summary>
public sealed record ExpenseRecord(
    Expense Expense,
    string TextoOriginal,
    DateTimeOffset CargadoEl,
    long UpdateId);

/// <summary>Resultado de interpretar un mensaje: un gasto o el motivo por el que no se pudo.</summary>
public sealed record ExtractionResult(Expense? Expense, string? Problem)
{
    public static ExtractionResult Ok(Expense expense) => new(expense, null);
    public static ExtractionResult Fail(string problem) => new(null, problem);
}
