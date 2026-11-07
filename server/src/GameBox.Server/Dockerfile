# GameBoxServer: многоэтапная сборка на официальных образах .NET 10, запуск не от root, без инструментов сборки (ТЗ 18.2).
# Контекст сборки — корень репозитория: docker build -f server/src/GameBox.Server/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/global.json server/Directory.Build.props server/GameBox.slnx ./server/
COPY server/src/ ./server/src/
RUN dotnet publish server/src/GameBox.Server/GameBox.Server.csproj -c Release -o /app --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --retries=3 CMD ["dotnet", "GameBox.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "GameBox.Server.dll"]
