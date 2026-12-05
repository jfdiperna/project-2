using Anthropic;
using Anthropic.Models.Messages;
using GastosBot.Models;
using Microsoft.Extensions.Options;

namespace GastosBot.Extraction;

/// <summary>Usa la API de Claude con structured outputs para convertir un mensaje en un gasto.</summary>
public sealed class ClaudeExpenseExtractor(
    AnthropicClient client,
    IOptions<BotOptions> options,
    ILogger<ClaudeExpenseExtractor> logger) : IExpenseExtractor
{
    private readonly BotOptions _options = options.Value;

    public async Task<ExtractionResult> ExtractFromTextAsync(string text, DateOnly today, CancellationToken ct)
    {
        var response = await client.Messages.Create(new MessageCreateParams
        {
            Model = _options.ClaudeModel,
            MaxTokens = 1024,
            System = BuildSystemPrompt(today),
            Messages = [new UserMessageParam { Content = text }],
            OutputConfig = new OutputConfig
            {
                Effort = Effort.Low,
                Format = new JsonOutputFormat { Schema = ExpenseJson.Schema() },
            },
        }, ct);

        if (response.StopReason == "refusal")
        {
            logger.LogWarning("Claude rechazó el mensaje");
            return ExtractionResult.Fail("No pude procesar ese mensaje.");
        }

        var json = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return ExpenseJson.Parse(json, today);
    }

    private string BuildSystemPrompt(DateOnly today) => $"""
        Sos el asistente de un registro de gastos personales en Argentina. El usuario te escribe
        un gasto en lenguaje natural y vos lo convertís en datos.

        Hoy es {today:yyyy-MM-dd} ({today.DayOfWeek}).
        - fecha: si el mensaje dice "ayer", "el lunes", "el 3", etc., calculala a partir de hoy. Si no dice nada, usá hoy.
        - monto: el número del gasto. "12.500" y "12500" son doce mil quinientos; "1,5k" o "1.5k" son 1500; "2 lucas" son 2000.
        - moneda: ARS, USD o EUR. "dólares", "usd", "u$s" son USD; "euros" es EUR. Si no se indica, usá {_options.DefaultCurrency}.
        - categoria: la que mejor encaje de la lista.
        - medio_pago: "tarjeta" o "crédito" es Crédito; "débito" es Débito; "efectivo" o "cash" es Efectivo;
          "transferencia", "mercado pago" o "mp" es Transferencia. Si no se indica, usá Otro.
        - descripcion: pocas palabras, sin el monto ni el medio de pago.
        - Si el mensaje no es un gasto (un saludo, una pregunta), poné es_gasto en false.
        - Si es un gasto pero no tiene monto, poné monto en 0 y explicá en "falta" qué dato falta.
        """;
}
