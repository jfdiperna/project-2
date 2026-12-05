using System.Globalization;
using GastosBot.Models;

namespace GastosBot;

public static class Formatting
{
    /// <summary>Formato argentino: punto para miles y coma para decimales (12.500 / 1.234,5).</summary>
    public static string Amount(decimal amount, string currency)
    {
        var invariant = amount.ToString("#,##0.##", CultureInfo.InvariantCulture);
        var local = invariant.Replace(",", "\u0001").Replace(".", ",").Replace("\u0001", ".");
        return $"{Currencies.Symbol(currency)}{local} {currency}";
    }

    public static string Confirmation(Expense e) =>
        $"✅ Cargado: {Amount(e.Monto, e.Moneda)} · {e.Categoria} · {e.MedioPago} · {e.Descripcion}" +
        $"\n📅 {e.Fecha:dd/MM/yyyy}";
}
