using System.Text.Json;
using GastosBot.Extraction;
using GastosBot.Storage;

namespace GastosBot.Tests;

public class ExpenseParsingTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    private static string Json(object o) => JsonSerializer.Serialize(o);

    private static object Valid(
        decimal monto = 12500m, string fecha = "2026-12-04", string moneda = "ARS",
        string categoria = "Comida", string medio = "Crédito", bool esGasto = true, string falta = "") => new
    {
        es_gasto = esGasto,
        fecha,
        monto,
        moneda,
        categoria,
        medio_pago = medio,
        descripcion = " almuerzo ",
        falta,
    };

    [Fact]
    public void Gasto_valido()
    {
        var result = ExpenseJson.Parse(Json(Valid()), Today);

        Assert.NotNull(result.Expense);
        Assert.Equal(new DateOnly(2026, 12, 4), result.Expense.Fecha);
        Assert.Equal(12500m, result.Expense.Monto);
        Assert.Equal("ARS", result.Expense.Moneda);
        Assert.Equal("almuerzo", result.Expense.Descripcion);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("usd")]
    public void Acepta_USD_y_EUR(string moneda)
    {
        var result = ExpenseJson.Parse(Json(Valid(moneda: moneda)), Today);

        Assert.Equal(moneda.ToUpperInvariant(), result.Expense!.Moneda);
    }

    [Fact]
    public void Moneda_o_categoria_desconocida_usa_valores_por_defecto()
    {
        var result = ExpenseJson.Parse(Json(Valid(moneda: "BRL", categoria: "Mascotas", medio: "cheque")), Today);

        Assert.Equal("ARS", result.Expense!.Moneda);
        Assert.Equal("Otros", result.Expense.Categoria);
        Assert.Equal("Otro", result.Expense.MedioPago);
    }

    [Fact]
    public void Monto_cero_pide_el_dato_faltante()
    {
        var result = ExpenseJson.Parse(Json(Valid(monto: 0, falta: "el monto")), Today);

        Assert.Null(result.Expense);
        Assert.Contains("el monto", result.Problem);
    }

    [Fact]
    public void Mensaje_que_no_es_gasto()
    {
        var result = ExpenseJson.Parse(Json(Valid(esGasto: false)), Today);

        Assert.Null(result.Expense);
        Assert.Contains("No parece un gasto", result.Problem);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ayer")]
    [InlineData("2027-01-10")]
    public void Fecha_invalida_o_futura_usa_hoy(string fecha)
    {
        var result = ExpenseJson.Parse(Json(Valid(fecha: fecha)), Today);

        Assert.Equal(Today, result.Expense!.Fecha);
    }

    [Fact]
    public void Json_roto_no_explota()
    {
        var result = ExpenseJson.Parse("{no es json", Today);

        Assert.Null(result.Expense);
    }

    [Fact]
    public void Esquema_exige_todos_los_campos()
    {
        var schema = ExpenseJson.Schema();
        var required = schema["required"].EnumerateArray().Select(e => e.GetString()).ToList();
        var properties = schema["properties"].EnumerateObject().Select(p => p.Name).ToList();

        Assert.False(schema["additionalProperties"].GetBoolean());
        Assert.Equal(properties.Order(), required.Order());
    }

    [Fact]
    public void Fila_de_la_planilla_con_fecha_como_numero_de_serie()
    {
        // 46361 = 2026-12-05 en el número de serie de Sheets.
        var row = new List<object> { 46361d, 12500L, "ARS", "Comida", "Crédito", "almuerzo" };

        var expense = SheetsExpenseStore.ToExpense(row);

        Assert.Equal(new DateOnly(2026, 12, 5), expense!.Fecha);
        Assert.Equal(12500m, expense.Monto);
    }

    [Fact]
    public void Fila_incompleta_se_descarta()
    {
        Assert.Null(SheetsExpenseStore.ToExpense(new List<object> { "no es fecha", "x" }));
    }

    [Theory]
    [InlineData(12500, "ARS", "$12.500 ARS")]
    [InlineData(1234.5, "ARS", "$1.234,5 ARS")]
    [InlineData(20, "USD", "US$20 USD")]
    [InlineData(1000000.25, "EUR", "€1.000.000,25 EUR")]
    public void Formato_de_montos(decimal monto, string moneda, string esperado)
    {
        Assert.Equal(esperado, Formatting.Amount(monto, moneda));
    }
}
