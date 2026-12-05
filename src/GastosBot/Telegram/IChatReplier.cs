using Telegram.Bot;

namespace GastosBot.Telegram;

/// <summary>Envía respuestas al chat. Separado de Telegram.Bot para poder probar el handler.</summary>
public interface IChatReplier
{
    Task SendAsync(long chatId, string text, CancellationToken ct);
}

public sealed class TelegramChatReplier(ITelegramBotClient bot) : IChatReplier
{
    public Task SendAsync(long chatId, string text, CancellationToken ct) =>
        bot.SendMessage(chatId, text, cancellationToken: ct);
}

/// <summary>Para pruebas locales: escribe las respuestas en el log en lugar de mandarlas a Telegram.</summary>
public sealed class LoggingChatReplier(ILogger<LoggingChatReplier> logger) : IChatReplier
{
    public Task SendAsync(long chatId, string text, CancellationToken ct)
    {
        logger.LogInformation("Respuesta al chat {ChatId}: {Text}", chatId, text);
        return Task.CompletedTask;
    }
}
