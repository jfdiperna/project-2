# Imagen para Cloud Run. `gcloud run deploy --source .` la detecta y la construye con Cloud Build.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/GastosBot/GastosBot.csproj src/GastosBot/
RUN dotnet restore src/GastosBot/GastosBot.csproj
COPY src/GastosBot/ src/GastosBot/
RUN dotnet publish src/GastosBot/GastosBot.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "GastosBot.dll"]
