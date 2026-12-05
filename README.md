# Gastos Bot

Bot de Telegram para registrar gastos. Le escribes un gasto en lenguaje natural («almuerzo 12500 con tarjeta»), Claude lo interpreta y el bot agrega una fila en una planilla de Google Sheets.

```
Telegram ──webhook + secreto──► Cloud Run (.NET 10)
                                  │  ① verifica el secreto y el chat_id
                                  │  ② Claude (Haiku 5.5, structured outputs) → JSON del gasto
                                  │  ③ Sheets API (Service Account, sin clave) → agrega la fila
                                  └─ secretos en Secret Manager
```

- **Monedas:** ARS (por defecto), USD y EUR.
- **Comandos:** `/resumen` (total del mes por categoría) y `/deshacer` (borra el último gasto).
- **Seguridad:**
  - El bot solo puede ver la planilla que compartas con su Service Account.
  - Solo responde a los `chat_id` permitidos.
  - Rechaza llamadas sin el secreto del webhook.

Para ponerlo en marcha, sigue [docs/setup.md](docs/setup.md).

## Fases

1. **Texto**: listo.
2. **Fotos de tickets**: pendiente. Claude lee la imagen directamente.
3. **Audios**: pendiente. Se transcriben con Google Speech-to-Text y se pasan al mismo extractor.

## Desarrollo

```bash
dotnet test
```

Para probarlo localmente sin Telegram, Claude ni Google, usa una planilla en memoria y un extractor simple:

```bash
dotnet run --project src/GastosBot --launch-profile local
```

```bash
curl -X POST localhost:5122/telegram/webhook -H 'Content-Type: application/json' -H 'X-Telegram-Bot-Api-Secret-Token: secreto-local' -d '{"update_id":1,"message":{"message_id":1,"date":1764900000,"chat":{"id":111,"type":"private"},"text":"almuerzo 12500"}}'
```

La respuesta del bot aparece en los logs de la consola.

## Estructura

| Ruta | Qué contiene |
|---|---|
| `src/GastosBot/Program.cs` | Configuración y endpoint `POST /telegram/webhook` |
| `src/GastosBot/Telegram/UpdateHandler.cs` | Lógica del bot: permisos, duplicados y comandos |
| `src/GastosBot/Extraction/` | Extracción con Claude y esquema JSON |
| `src/GastosBot/Storage/` | Planilla de Google Sheets (y una versión en memoria para pruebas) |
| `tests/GastosBot.Tests/` | Tests (xUnit) |
