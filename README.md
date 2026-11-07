# GameBox

Платформа браузерных игр с сетевой игрой. Первая игра — **SnowCraft**: снежная битва против компьютера и дуэль 3 на 3 с другом по ссылке или со случайным соперником. Игру можно встроить на любой сайт одним скриптом.

Анализ ТЗ, состояние игры и план улучшений: [docs/ANALYSIS.md](docs/ANALYSIS.md).

## Состав

| Каталог | Что это | Стек |
| --- | --- | --- |
| `games/snowcraft/client` | Игра: соло (CDN-сборка без сети) и сетевая дуэль (сборка для платформы) | JavaScript (классы), Canvas 2D, Vitest |
| `server` | GameBoxServer: шлюз WebSocket/HTTP, комнаты, быстрая игра, проверка соло-результатов; симуляция SnowCraft на C# | .NET 10, ASP.NET Core, xUnit |
| `frontend` | Оболочка платформы, страница игры, загрузчик встраивания `embed.js` | TypeScript, esbuild |
| `shared/test-vectors` | Общие тестовые векторы симуляции (JS ↔ C#) | JSON |
| `deploy` | Docker Compose: разработка, внутренний контур, VPS; Caddy, rathole | Docker |
| `tools/smoke` | Сквозная проверка дуэли на живом сервере | Node.js 22+ |

## Быстрый старт (без Docker)

Нужны Node.js 22+ и .NET SDK 10.

```bash
cd games/snowcraft/client && npm install && npm run build && cd ../../..
cd frontend && npm install && npm run build && cd ..
cd server/src/GameBox.Server && dotnet run
```

Откройте http://localhost:5080 — каталог игр. Страница игры: http://localhost:5080/games/snowcraft/. Пример встраивания на «чужой сайт»: http://localhost:5080/embed-demo.html.

Дуэль на одной машине: нажмите «Пригласить друга» и откройте ссылку в другой вкладке (у каждой вкладки свой гостевой игрок).

## Проверки

```bash
cd games/snowcraft/client && npm test          # симуляция, дуэль, лог ввода, векторы, подключение к странице
cd server && dotnet test GameBox.slnx          # C#-симуляция против векторов, проверка соло, JWT, сквозной сценарий дуэли
cd frontend && npm run typecheck               # строгий TypeScript
node tools/smoke/duel-smoke.mjs                # дуэль на запущенном сервере
```

Изменили симуляцию — перегенерируйте векторы (`npm run vectors` в `games/snowcraft/client`) и убедитесь, что C#-порт их проходит.

## Docker

```bash
docker compose -f deploy/dev/compose.yml up --build      # всё локально: http://localhost:8081
```

Продакшен: `deploy/internal` (GameBox, PostgreSQL 15, клиент туннеля) и `deploy/vps` (Caddy с Let's Encrypt, сервер туннеля, статика). Секреты — в `.env` по образцу `.env.example`.

## Встраивание

```html
<div data-gamebox-game="snowcraft" data-gamebox-site="КЛЮЧ_САЙТА"></div>
<script src="https://ПЛАТФОРМА/embed.js" defer></script>
```

События игры приходят на элемент как `gamebox:ready`, `gamebox:matchStart`, `gamebox:matchEnd`, `gamebox:result`, `gamebox:invite`.

## Правило кода

JS и TS пишутся классами (методы и статические методы), а не наборами функций.
