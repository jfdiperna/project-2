using GastosBot.Models;
using GastosBot.Storage;
using GastosBot.Telegram;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GastosBot.Tests;

public class UpdateHandlerTests
{
    private const long MyChat = 111;
    private const long OtherChat = 999;

    // 2026-12-06 02:00 UTC = 2026-12-05 23:00 en Buenos Aires: "hoy" debe ser el 5.
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly LocalToday = new(2026, 12, 5);

    private readonly InMemoryExpenseStore _store = new();
    private readonly RecordingReplier _replier = new();
    private readonly StubExtractor _extractor = new((text, today) =>
        text.Contains("sin monto")
            ? ExtractionResult.Fail("Me falta un dato: el monto")
            : ExtractionResult.Ok(new Expense(today, 12500m, "ARS", "Comida", "Crédito", "almuerzo")));

    private UpdateHandler CreateHandler() => new(
        _extractor,
        _store,
        _replier,
        new MemoryCache(new MemoryCacheOptions()),
        new FixedTimeProvider(Now),
        Options.Create(new BotOptions { AllowedChatIds = $"{MyChat}" }),
        NullLogger<UpdateHandler>.Instance);

    [Fact]
    public async Task Gasto_valido_se_carga_y_se_confirma()
    {
        await CreateHandler().HandleAsync(Updates.Text(1, MyChat, "almuerzo 12500 con tarjeta"), default);

        var record = Assert.Single(_store.Records);
        Assert.Equal(12500m, record.Expense.Monto);
        Assert.Equal("almuerzo 12500 con tarjeta", record.TextoOriginal);
        Assert.Equal(1, record.UpdateId);
        Assert.Equal(LocalToday, _extractor.LastToday);

        var reply = Assert.Single(_replier.Messages);
        Assert.Equal(MyChat, reply.ChatId);
        Assert.Contains("$12.500 ARS", reply.Text);
        Assert.Contains("Comida", reply.Text);
    }

    [Fact]
    public async Task Chat_no_permitido_se_ignora()
    {
        await CreateHandler().HandleAsync(Updates.Text(1, OtherChat, "almuerzo 12500"), default);

        Assert.Empty(_store.Records);
        Assert.Empty(_replier.Messages);
        Assert.Equal(0, _extractor.Calls);
    }

    [Fact]
    public async Task Start_desde_chat_no_permitido_muestra_el_chat_id()
    {
        await CreateHandler().HandleAsync(Updates.Text(1, OtherChat, "/start"), default);

        var reply = Assert.Single(_replier.Messages);
        Assert.Contains(OtherChat.ToString(), reply.Text);
        Assert.Empty(_store.Records);
    }

    [Fact]
    public async Task Update_repetido_se_carga_una_sola_vez()
    {
        var handler = CreateHandler();
        await handler.HandleAsync(Updates.Text(7, MyChat, "almuerzo 12500"), default);
        await handler.HandleAsync(Updates.Text(7, MyChat, "almuerzo 12500"), default);

        Assert.Single(_store.Records);
        Assert.Equal(1, _extractor.Calls);
    }

    [Fact]
    public async Task Si_falta_el_monto_pregunta_y_no_carga()
    {
        await CreateHandler().HandleAsync(Updates.Text(1, MyChat, "almuerzo sin monto"), default);

        Assert.Empty(_store.Records);
        Assert.Contains("monto", Assert.Single(_replier.Messages).Text);
    }

    [Fact]
    public async Task Deshacer_borra_el_ultimo_gasto()
    {
        var handler = CreateHandler();
        await handler.HandleAsync(Updates.Text(1, MyChat, "almuerzo 12500"), default);
        await handler.HandleAsync(Updates.Text(2, MyChat, "/deshacer"), default);

        Assert.Empty(_store.Records);
        Assert.Contains("Borrado", _replier.Messages[^1].Text);
    }

    [Fact]
    public async Task Deshacer_sin_gastos_avisa()
    {
        await CreateHandler().HandleAsync(Updates.Text(1, MyChat, "/deshacer"), default);

        Assert.Contains("No hay gastos", Assert.Single(_replier.Messages).Text);
    }

    [Fact]
    public async Task Resumen_agrupa_por_moneda_y_categoria()
    {
        var handler = CreateHandler();
        await handler.HandleAsync(Updates.Text(1, MyChat, "almuerzo 12500"), default);
        await handler.HandleAsync(Updates.Text(2, MyChat, "cena 12500"), default);
        await handler.HandleAsync(Updates.Text(3, MyChat, "/resumen"), default);

        var summary = _replier.Messages[^1].Text;
        Assert.Contains("12/2026", summary);
        Assert.Contains("Comida: $25.000 ARS", summary);
        Assert.Contains("Total: $25.000 ARS", summary);
    }

    [Fact]
    public void Resumen_no_mezcla_monedas()
    {
        var month = new DateOnly(2026, 12, 1);
        var summary = UpdateHandler.BuildSummary(
        [
            new Expense(month, 1000m, "ARS", "Comida", "Efectivo", "a"),
            new Expense(month, 20m, "USD", "Viajes", "Crédito", "b"),
            new Expense(month, 5.5m, "EUR", "Comida", "Crédito", "c"),
        ], month);

        Assert.Contains("Total: $1.000 ARS", summary);
        Assert.Contains("Total: US$20 USD", summary);
        Assert.Contains("Total: €5,5 EUR", summary);
    }

    [Fact]
    public async Task Si_la_planilla_falla_avisa_por_chat()
    {
        var handler = new UpdateHandler(
            _extractor,
            new FailingStore(),
            _replier,
            new MemoryCache(new MemoryCacheOptions()),
            new FixedTimeProvider(Now),
            Options.Create(new BotOptions { AllowedChatIds = $"{MyChat}" }),
            NullLogger<UpdateHandler>.Instance);

        await handler.HandleAsync(Updates.Text(1, MyChat, "almuerzo 12500"), default);

        Assert.Contains("no se cargó", Assert.Single(_replier.Messages).Text);
    }

    private sealed class FailingStore : IExpenseStore
    {
        public Task AppendAsync(ExpenseRecord record, CancellationToken ct) => throw new HttpRequestException("caído");
        public Task<Expense?> RemoveLastAsync(CancellationToken ct) => throw new HttpRequestException("caído");
        public Task<IReadOnlyList<Expense>> GetMonthAsync(int year, int month, CancellationToken ct) =>
            throw new HttpRequestException("caído");
    }
}
