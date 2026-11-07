# Identity Server (OpenIddict): многоэтапная сборка на официальных образах .NET 10, запуск не от root.
# Контекст сборки — корень репозитория: docker build -f server/src/GameBox.Identity/Dockerfile .
# Ключи подписи и шифрования токенов (PEM) монтируются в /secrets, ключи Data Protection — в том /keys.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/global.json server/Directory.Build.props server/GameBox.slnx ./server/
COPY server/src/ ./server/src/
RUN dotnet publish server/src/GameBox.Identity/GameBox.Identity.csproj -c Release -o /app --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
RUN mkdir -p /keys && chown $APP_UID /keys
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Identity__DataProtectionPath=/keys \
    DOTNET_gcServer=0
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --retries=3 CMD ["dotnet", "GameBox.Identity.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "GameBox.Identity.dll"]
