# Отдельная версия SnowCraft (docs/STANDALONE.md): один образ — сервер игр (.NET 10) и статика страницы игры.
# Без Identity и аккаунтов; рекорды по нику включены. Контекст сборки — корень репозитория:
#   docker build -f deploy/standalone/Dockerfile -t snowcraft-standalone .

# 1. Страница игры, загрузчик встраивания и клиент игры (Node.js)
FROM node:24-alpine AS web
WORKDIR /src
# зависимости — строго по package-lock.json: образ не меняется от выхода новых версий пакетов
COPY games/snowcraft/client/package.json games/snowcraft/client/package-lock.json games/snowcraft/client/
RUN cd games/snowcraft/client && npm ci --no-audit --no-fund
COPY frontend/package.json frontend/package-lock.json frontend/
RUN cd frontend && npm ci --no-audit --no-fund
COPY games/snowcraft/client/ games/snowcraft/client/
COPY frontend/ frontend/
COPY shared/ shared/
RUN cd games/snowcraft/client && npm run build \
 && cd ../../../frontend && npm run build:standalone

# 2. Сервер игр
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server
WORKDIR /src
COPY server/global.json server/Directory.Build.props server/GameBox.slnx ./server/
COPY server/src/ ./server/src/
RUN dotnet publish server/src/GameBox.Server/GameBox.Server.csproj -c Release -o /app --no-self-contained

# 3. Запуск: не от root, без инструментов сборки
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=server /app ./
COPY --from=web /src/frontend/dist-standalone ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    GameBox__StaticRoot=/app/wwwroot \
    GameBox__NickScores__Enabled=true
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --retries=3 CMD ["dotnet", "GameBox.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "GameBox.Server.dll"]
