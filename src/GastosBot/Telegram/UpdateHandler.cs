using System.Text;
using GastosBot.Extraction;
using GastosBot.Models;
using GastosBot.Storage;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace GastosBot.Telegram;

/// <summary>Decide qué hacer con cada mensaje de Telegram.</summary>
public sealed class UpdateHandler(
    IExpenseExtractor extractor,
    IExpenseStore store,
    IChatReplier replier,
    IMemoryCache cache,
    TimeProvider time,
    IOptions<BotOptions> options,
    ILogger<UpdateHandler> logger)
{
    private static readonly TimeSpan DedupWindow = TimeSpan.FromMinutes(10);

    private readonly BotOptions _options = options.Value;
    private readonly IReadOnlySet<long> _allowedChats = options.Value.GetAllowedChatIds();
    private readonly TimeZoneInfo _timeZone = ResolveTimeZone(options.Value.TimeZone);

    public async Task HandleAsync(Update update, CancellationToken ct)
    {
        var message = update.Message;
        if (message is null) return;

        var chatId = message.Chat.Id;
        var text = message.Text?.Trim();

        // /start responde siempre, para que puedas averiguar tu chat_id antes de configurarlo.
        if (IsCommand(text, "/start"))
        {
            await replier.SendAsync(chatId, StartText(chatId), ct);
            return;
        }

        if (!_allowedChats.Contains(chatId))
        {
            logger.LogWarning("Mensaje ignorado de un chat no permitido: {ChatId}", chatId);
            return;
        }

        // Telegram reintenta si tardamos en responder: no cargar el mismo mensaje dos veces.
        var dedupKey = $"update:{update.Id}";
        if (cache.TryGetValue(dedupKey, out _))
        {
            logger.LogInformation("Update {UpdateId} repetido, se ignora", update.Id);
            return;
        }
        cache.Set(dedupKey, true, DedupWindow);

        try
        {
            if (message.Type != MessageType.Text || string.IsNullOrEmpty(text))
            {
                // Fase 2 (fotos) y fase 3 (audios) se agregan acá.
                await replier.SendAsync(chatId, "Por ahora solo entiendo mensajes de texto. 📝", ct);
                return;
            }

            if (IsCommand(text, "/deshacer")) await UndoAsync(chatId, ct);
            else if (IsCommand(text, "/resumen")) await SummaryAsync(chatId, ct);
            else if (text.StartsWith('/')) await replier.SendAsync(chatId, HelpText, ct);
            else await AddExpenseAsync(update.Id, chatId, text, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error procesando el update {UpdateId}", update.Id);
            await replier.SendAsync(chatId, "⚠️ Algo falló y no se cargó nada. Probá de nuevo en un rato.", ct);
        }
    }

    private async Task AddExpenseAsync(long updateId, long chatId, string text, CancellationToken ct)
    {
        var result = await extractor.ExtractFromTextAsync(text, Today(), ct);
        if (result.Expense is null)
        {
            await replier.SendAsync(chatId, "🤔 " + result.Problem, ct);
            return;
        }

        await store.AppendAsync(new ExpenseRecord(result.Expense, text, LocalNow(), updateId), ct);
        await replier.SendAsync(chatId, Formatting.Confirmation(result.Expense), ct);
    }

    private async Task UndoAsync(long chatId, CancellationToken ct)
    {
        var removed = await store.RemoveLastAsync(ct);
        var reply = removed is null
            ? "No hay gastos para borrar."
            : $"🗑️ Borrado: {Formatting.Amount(removed.Monto, removed.Moneda)} · {removed.Categoria} · {removed.Descripcion}";
        await replier.SendAsync(chatId, reply, ct);
    }

    private async Task SummaryAsync(long chatId, CancellationToken ct)
    {
        var today = Today();
        var expenses = await store.GetMonthAsync(today.Year, today.Month, ct);
        await replier.SendAsync(chatId, BuildSummary(expenses, today), ct);
    }

    internal static string BuildSummary(IReadOnlyList<Expense> expenses, DateOnly month)
    {
        var title = $"📊 Resumen de {month:MM/yyyy}";
        if (expenses.Count == 0) return $"{title}\nTodavía no hay gastos este mes.";

        var sb = new StringBuilder(title);
        // Sin conversión entre monedas: un bloque por moneda.
        foreach (var byCurrency in expenses.GroupBy(e => e.Moneda).OrderBy(g => Array.IndexOf(Currencies.All, g.Key)))
        {
            sb.Append($"\n\n{byCurrency.Key}");
            foreach (var byCategory in byCurrency.GroupBy(e => e.Categoria).OrderByDescending(g => g.Sum(e => e.Monto)))
            {
                sb.Append($"\n• {byCategory.Key}: {Formatting.Amount(byCategory.Sum(e => e.Monto), byCurrency.Key)}");
            }
            sb.Append($"\nTotal: {Formatting.Amount(byCurrency.Sum(e => e.Monto), byCurrency.Key)}");
        }
        return sb.ToString();
    }

    private DateTimeOffset LocalNow() => TimeZoneInfo.ConvertTime(time.GetUtcNow(), _timeZone);

    private DateOnly Today() => DateOnly.FromDateTime(LocalNow().DateTime);

    private static bool IsCommand(string? text, string command) =>
        text is not null &&
        (text.Equals(command, StringComparison.OrdinalIgnoreCase) ||
         text.StartsWith(command + "@", StringComparison.OrdinalIgnoreCase) ||
         text.StartsWith(command + " ", StringComparison.OrdinalIgnoreCase));

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            // Si la imagen no trae la base de zonas horarias, Argentina es UTC-3 todo el año.
            return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(-3), id, id);
        }
    }

    private string StartText(long chatId) => _allowedChats.Contains(chatId)
        ? "👋 ¡Hola! Mandame tus gastos, por ejemplo «almuerzo 12500 con tarjeta».\n\n" + HelpText
        : $"👋 Tu chat_id es {chatId}.\nAgregalo a AllowedChatIds en la configuración del bot para poder usarlo.";

    private const string HelpText =
        "Comandos:\n/resumen: total del mes por categoría\n/deshacer: borra el último gasto cargado";
}
