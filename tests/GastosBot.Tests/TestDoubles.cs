using GastosBot.Extraction;
using GastosBot.Models;
using GastosBot.Telegram;
using Telegram.Bot.Types;

namespace GastosBot.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

internal sealed class RecordingReplier : IChatReplier
{
    public List<(long ChatId, string Text)> Messages { get; } = [];

    public Task SendAsync(long chatId, string text, CancellationToken ct)
    {
        Messages.Add((chatId, text));
        return Task.CompletedTask;
    }
}

internal sealed class StubExtractor(Func<string, DateOnly, ExtractionResult> extract) : IExpenseExtractor
{
    public int Calls { get; private set; }
    public DateOnly? LastToday { get; private set; }

    public Task<ExtractionResult> ExtractFromTextAsync(string text, DateOnly today, CancellationToken ct)
    {
        Calls++;
        LastToday = today;
        return Task.FromResult(extract(text, today));
    }
}

internal static class Updates
{
    public static Update Text(int updateId, long chatId, string text) => new()
    {
        Id = updateId,
        Message = new Message
        {
            Id = updateId,
            Date = DateTime.UtcNow,
            Chat = new Chat { Id = chatId },
            Text = text,
        },
    };
}
