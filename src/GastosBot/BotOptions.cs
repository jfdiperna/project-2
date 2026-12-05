namespace GastosBot;

/// <summary>
/// Configuración del bot. Se lee de la sección "Bot" (en Cloud Run, variables de entorno
/// como <c>Bot__TelegramToken</c>). La API key de Claude se lee aparte, de <c>ANTHROPIC_API_KEY</c>.
/// </summary>
public sealed class BotOptions
{
    public const string SectionName = "Bot";

    /// <summary>Token que entrega @BotFather.</summary>
    public string TelegramToken { get; set; } = "";

    /// <summary>Secreto que Telegram envía en el header X-Telegram-Bot-Api-Secret-Token.</summary>
    public string WebhookSecret { get; set; } = "";

    /// <summary>Lista de chat_id permitidos, separados por coma. Vacía = nadie puede cargar gastos.</summary>
    public string AllowedChatIds { get; set; } = "";

    /// <summary>ID de la planilla (la parte larga de la URL de Google Sheets).</summary>
    public string SpreadsheetId { get; set; } = "";

    /// <summary>Nombre de la pestaña donde se cargan los gastos.</summary>
    public string SheetName { get; set; } = "Gastos";

    public string ClaudeModel { get; set; } = "claude-haiku-5-5";

    /// <summary>Moneda que se usa si el mensaje no indica ninguna.</summary>
    public string DefaultCurrency { get; set; } = "ARS";

    public string TimeZone { get; set; } = "America/Argentina/Buenos_Aires";

    /// <summary>Solo para pruebas locales: usa planilla en memoria y un extractor simple, sin servicios externos.</summary>
    public bool UseLocalFakes { get; set; }

    public IReadOnlySet<long> GetAllowedChatIds() =>
        AllowedChatIds
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(long.Parse)
            .ToHashSet();
}
