using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anthropic;
using GastosBot;
using GastosBot.Extraction;
using GastosBot.Storage;
using GastosBot.Telegram;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;

var builder = WebApplication.CreateBuilder(args);

// Cloud Run indica el puerto en la variable PORT.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.Configure<BotOptions>(builder.Configuration.GetSection(BotOptions.SectionName));
var botOptions = builder.Configuration.GetSection(BotOptions.SectionName).Get<BotOptions>() ?? new BotOptions();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UpdateHandler>();

if (botOptions.UseLocalFakes)
{
    // Modo local: sin Telegram, sin Claude y sin Google. Solo para probar el flujo.
    builder.Services.AddSingleton<IExpenseExtractor, LocalExpenseExtractor>();
    builder.Services.AddSingleton<IExpenseStore, InMemoryExpenseStore>();
    builder.Services.AddSingleton<IChatReplier, LoggingChatReplier>();
}
else
{
    builder.Services.AddSingleton<ITelegramBotClient>(_ => new TelegramBotClient(botOptions.TelegramToken));
    builder.Services.AddSingleton<IChatReplier, TelegramChatReplier>();

    // Lee ANTHROPIC_API_KEY del entorno (en Cloud Run viene de Secret Manager).
    builder.Services.AddSingleton(_ => new AnthropicClient());
    builder.Services.AddSingleton<IExpenseExtractor, ClaudeExpenseExtractor>();

    // En Cloud Run, las credenciales por defecto son las de la Service Account del servicio:
    // no hay archivo de clave. El scope se limita a Sheets (sin acceso al resto de Drive).
    builder.Services.AddSingleton(_ => new SheetsService(new BaseClientService.Initializer
    {
        HttpClientInitializer = GoogleCredential.GetApplicationDefault().CreateScoped(SheetsService.Scope.Spreadsheets),
        ApplicationName = "gastos-bot",
    }));
    builder.Services.AddSingleton<IExpenseStore, SheetsExpenseStore>();
}

var app = builder.Build();

if (string.IsNullOrWhiteSpace(botOptions.WebhookSecret))
{
    throw new InvalidOperationException("Falta configurar Bot:WebhookSecret.");
}

app.MapGet("/healthz", () => Results.Ok("ok"));

app.MapPost("/telegram/webhook", async (HttpRequest request, UpdateHandler handler, IOptions<BotOptions> options,
    ILogger<Program> logger, CancellationToken ct) =>
{
    if (!SecretMatches(request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString(), options.Value.WebhookSecret))
    {
        return Results.Unauthorized();
    }

    Update? update;
    try
    {
        update = await JsonSerializer.DeserializeAsync<Update>(request.Body, JsonBotAPI.Options, ct);
    }
    catch (JsonException ex)
    {
        logger.LogWarning(ex, "Update inválido");
        return Results.BadRequest();
    }

    // Se procesa antes de responder: en Cloud Run la CPU se limita una vez enviada la respuesta.
    // Siempre se devuelve 200 para que Telegram no reintente en bucle; los errores se avisan por chat.
    if (update is not null) await handler.HandleAsync(update, ct);
    return Results.Ok();
});

app.Run();

static bool SecretMatches(string received, string expected) =>
    CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(expected));

public partial class Program;
