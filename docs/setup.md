# Guía de puesta en marcha

Esta guía deja el bot funcionando en Google Cloud Run. Se hace una sola vez y lleva unos 30 minutos.
Necesitas:

- Una cuenta de Google.
- Una cuenta en la [Claude Console](https://platform.claude.com), para la API key.
- La CLI `gcloud` instalada, o Google Cloud Shell, que ya la trae (botón `>_` arriba a la derecha en console.cloud.google.com).

En los comandos, reemplaza lo que está entre `<...>`.

---

## 1. Crear el bot en Telegram

1. En Telegram, abre un chat con **@BotFather** y envía `/newbot`.
2. Elige un nombre y un usuario (tiene que terminar en `bot`, por ejemplo `mis_gastos_jd_bot`).
3. BotFather te da un **token** como `123456:ABC-...`. Guárdalo: es el `TELEGRAM_TOKEN`.

## 2. Crear la planilla

1. Crea una planilla nueva en Google Sheets, por ejemplo «Gastos».
2. Cambia el nombre de la primera pestaña a **`Gastos`**.
3. En la fila 1, escribe estos encabezados (de A a I):

   | Fecha | Monto | Moneda | Categoría | Medio de pago | Descripción | Texto original | Cargado el | UpdateId |
   |---|---|---|---|---|---|---|---|---|

4. Copia el **ID** de la planilla. Es la parte larga de la URL:
   `https://docs.google.com/spreadsheets/d/`**`ESTE_ES_EL_ID`**`/edit`

## 3. Preparar Google Cloud

```bash
gcloud projects create <id-proyecto> --name="Gastos Bot"
```

```bash
gcloud config set project <id-proyecto>
```

Asocia una cuenta de facturación al proyecto en console.cloud.google.com → Facturación. Cloud Run la pide aunque el uso de este bot entre en la capa gratuita. Después, en **Facturación → Presupuestos y alertas**, crea un presupuesto de **USD 1** con alerta por email.

Activa las APIs que usa el bot:

```bash
gcloud services enable run.googleapis.com cloudbuild.googleapis.com artifactregistry.googleapis.com secretmanager.googleapis.com sheets.googleapis.com
```

### Service Account (sin clave descargada)

```bash
gcloud iam service-accounts create gastos-bot --display-name="Gastos Bot"
```

Su email es `gastos-bot@<id-proyecto>.iam.gserviceaccount.com`.

**No descargues ninguna clave JSON.** En Cloud Run, el servicio corre como esta cuenta y Google le da credenciales temporales.

Abre la planilla, toca **Compartir** y agrega ese email como **Editor**. Es lo único de tu Drive que el bot puede ver.

## 4. Guardar los secretos

Genera un secreto aleatorio para el webhook:

```bash
openssl rand -hex 32
```

Crea los tres secretos. Cada comando te pide que pegues el valor y presiones Ctrl+D, así no queda en el historial:

```bash
gcloud secrets create telegram-token --data-file=-
```

```bash
gcloud secrets create anthropic-api-key --data-file=-
```

```bash
gcloud secrets create webhook-secret --data-file=-
```

Dale a la Service Account permiso para leerlos:

```bash
for s in telegram-token anthropic-api-key webhook-secret; do gcloud secrets add-iam-policy-binding $s --member="serviceAccount:gastos-bot@<id-proyecto>.iam.gserviceaccount.com" --role="roles/secretmanager.secretAccessor"; done
```

## 5. Publicar en Cloud Run

Desde la raíz del repositorio (donde está el `Dockerfile`):

```bash
gcloud run deploy gastos-bot --source . --region us-east1 --service-account gastos-bot@<id-proyecto>.iam.gserviceaccount.com --allow-unauthenticated --max-instances 1 --set-secrets "Bot__TelegramToken=telegram-token:latest,ANTHROPIC_API_KEY=anthropic-api-key:latest,Bot__WebhookSecret=webhook-secret:latest" --set-env-vars "Bot__SpreadsheetId=<id-planilla>,Bot__AllowedChatIds="
```

- `--allow-unauthenticated` es necesario para que Telegram pueda llamar al servicio. Lo protegen el secreto del webhook y la lista de chats permitidos.
- `--max-instances 1` mantiene una sola instancia, para que la protección contra mensajes duplicados funcione.

Al terminar, el comando muestra la **URL** del servicio, algo como `https://gastos-bot-xxxx.us-east1.run.app`.

## 6. Conectar Telegram con el servicio

```bash
curl "https://api.telegram.org/bot<TELEGRAM_TOKEN>/setWebhook" -d "url=<URL>/telegram/webhook" -d "secret_token=<webhook-secret>" -d 'allowed_updates=["message"]'
```

Debería responder `{"ok":true,...}`.

## 7. Autorizarte

1. Abre tu bot en Telegram y envía `/start`. Te va a responder con tu **chat_id**.
2. Agrégalo a la lista de chats permitidos:

```bash
gcloud run services update gastos-bot --region us-east1 --update-env-vars "Bot__AllowedChatIds=<tu-chat-id>"
```

3. Prueba con algo como `almuerzo 12500 con tarjeta`. Debería aparecer la fila en la planilla.

---

## Uso

| Mensaje | Qué hace |
|---|---|
| `almuerzo 12500 con tarjeta` | Carga el gasto en ARS, categoría Comida, medio de pago Crédito |
| `uber 8 dólares ayer` | Carga 8 USD con la fecha de ayer |
| `cena 45 euros efectivo` | Carga 45 EUR |
| `/resumen` | Total del mes por categoría, separado por moneda |
| `/deshacer` | Borra el último gasto cargado |

## Configuración

| Variable | Por defecto | Para qué |
|---|---|---|
| `Bot__TelegramToken` | (secreto) | Token de @BotFather |
| `Bot__WebhookSecret` | (secreto) | Clave que Telegram envía en cada llamada |
| `ANTHROPIC_API_KEY` | (secreto) | API key de Claude |
| `Bot__SpreadsheetId` | | ID de la planilla |
| `Bot__AllowedChatIds` | | chat_id permitidos, separados por coma |
| `Bot__SheetName` | `Gastos` | Nombre de la pestaña |
| `Bot__ClaudeModel` | `claude-haiku-5-5` | Modelo de Claude |
| `Bot__DefaultCurrency` | `ARS` | Moneda si el mensaje no indica ninguna |
| `Bot__TimeZone` | `America/Argentina/Buenos_Aires` | Zona horaria para «hoy» y «ayer» |

## Si algo falla

- **El bot no responde:** revisa `getWebhookInfo` (`curl https://api.telegram.org/bot<TOKEN>/getWebhookInfo`). El campo `last_error_message` dice qué pasó. Si dice `401`, el `secret_token` no coincide con el secreto `webhook-secret`.
- **Responde «Algo falló»:** mira los logs en console.cloud.google.com → Cloud Run → gastos-bot → Registros. El error más común es que la planilla no esté compartida con la Service Account, o que la pestaña no se llame `Gastos`.
- **Cortar todo el acceso:** deja de compartir la planilla con la Service Account, o elimina el servicio con `gcloud run services delete gastos-bot`.
