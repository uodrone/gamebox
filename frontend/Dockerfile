# Frontend: сборка на Node.js, готовая статика раздаётся Caddy (ТЗ 18.2). Контекст — корень репозитория.
FROM node:24-alpine AS build
WORKDIR /src
# зависимости — строго по package-lock.json: образ не меняется от выхода новых версий пакетов
COPY games/snowcraft/client/package.json games/snowcraft/client/package-lock.json games/snowcraft/client/
RUN cd games/snowcraft/client && npm ci --no-audit --no-fund
COPY frontend/package.json frontend/package-lock.json frontend/
RUN cd frontend && npm ci --no-audit --no-fund
COPY games/snowcraft/client/ games/snowcraft/client/
COPY frontend/ frontend/
RUN cd games/snowcraft/client && npm run build && cd ../../../frontend && npm run build

FROM caddy:2-alpine
COPY --from=build /src/frontend/dist /srv
COPY deploy/caddy/Caddyfile.static /etc/caddy/Caddyfile
# config.json — шаблон Caddy: адреса API и игр подставляются из переменных окружения контейнера
COPY deploy/caddy/config.json /srv/config.json
ENV XDG_CONFIG_HOME=/tmp/config XDG_DATA_HOME=/tmp/data
USER 1000
EXPOSE 8080
