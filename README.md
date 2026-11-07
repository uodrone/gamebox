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

### База данных и таблицы лидеров

Без строки подключения сервер хранит таблицы в памяти (до перезапуска). С PostgreSQL 15:

```bash
cd server/src/GameBox.Server
dotnet run --ConnectionStrings:GameBox="Host=localhost;Database=gamebox;Username=gamebox;Password=..."
```

Схема — только миграциями EF Core (`server/src/GameBox.Server/Shared/Persistence/Migrations`), они применяются при старте. Новая миграция: `cd server && dotnet tool restore && dotnet tool run dotnet-ef migrations add <Имя> -p src/GameBox.Server -o Shared/Persistence/Migrations`. Гости в таблицы не попадают; пока нет Identity, на сервере разработки работает тестовый вход аккаунтом по нику (форма на странице игры, `GameBox:DevAccounts`, только окружение Development).

### API v1

Документация OpenAPI: `/openapi/v1.json`, Swagger UI: `/swagger`. Ошибки — `ProblemDetails` с машинным кодом `code` и `traceId`; ошибки валидации — `400` с полями в `errors`.

| Метод и путь | Назначение |
| --- | --- |
| `GET /api/v1/auth-methods` | способы входа |
| `POST /api/v1/guest-sessions` | гостевой вход → токен (201) |
| `POST /api/v1/dev-sessions` | тестовый вход аккаунтом (только Development) |
| `GET /api/v1/games` | каталог игр |
| `POST /api/v1/rooms` | создать комнату → код и билет (201, Location) |
| `GET /api/v1/rooms/{code}` | статус комнаты |
| `POST /api/v1/rooms/{code}/seats` | занять место по приглашению (201) |
| `POST /api/v1/quick-matches` / `DELETE /api/v1/quick-matches/current` | быстрая игра / выйти из очереди |
| `POST /api/v1/solo-results` | соло-прогон на проверку и в таблицу |
| `GET /api/v1/leaderboards/{game}/{mode}?limit=10` | топ N и позиция текущего игрока |
| `GET /health` | проверка живости (с БД) |
| `/ws?ticket=…` | игровой трафик (WebSocket) |

### Структура сервера

Домены (`Features/<Домен>/`) с техническими слоями внутри: `Controllers`, `Services`, `Repositories`, `Entities`, `Dtos`, `Mappers`, `Validators`; домены — `Auth`, `Games`, `Rooms` (+ `Runtime` — цикл комнаты), `Matchmaking`, `Gateway`, `Leaderboards`, `Results`, `Matches`. Общее — в `Shared/`: `Persistence` (DbContext = Unit of Work, конфигурации, миграции), `Errors` (исключения и глобальный обработчик), `Security`, `Web`, `Options`. Каждый домен регистрирует зависимости своим `Add…Feature()`. Один тип — один файл.

## Проверки

```bash
cd games/snowcraft/client && npm test          # симуляция, дуэль, лог ввода, векторы, подключение к странице
cd server && dotnet test GameBox.slnx          # C#-симуляция против векторов, проверка соло, JWT, таблицы, сквозной сценарий дуэли
# тесты хранилища на настоящем PostgreSQL (иначе пропускаются):
# тесты PostgreSQL поднимают postgres:15 через Testcontainers (нужен Docker) или берут базу из GAMEBOX_TEST_PG;
# без того и другого они пропускаются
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
