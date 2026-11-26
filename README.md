# GameBox

Платформа браузерных игр с сетевой игрой. Первая игра — **SnowCraft**: снежная битва против компьютера и дуэль 3 на 3 с другом по ссылке или со случайным соперником. Игру можно встроить на любой сайт одним скриптом.

Анализ ТЗ, состояние игры и план улучшений: [docs/ANALYSIS.md](docs/ANALYSIS.md).

## Состав

| Каталог | Что это | Стек |
| --- | --- | --- |
| `games/snowcraft/client` | Игра: соло (CDN-сборка без сети) и сетевая дуэль (сборка для платформы) | JavaScript (классы), Canvas 2D, Vitest |
| `server` | GameBoxServer: шлюз WebSocket/HTTP, комнаты, быстрая игра, проверка соло-результатов; симуляция SnowCraft на C#. GameBox.Identity: аккаунты, гостевые токены, вход по почте и Google | .NET 10, ASP.NET Core, EF Core, OpenIddict, xUnit |
| `frontend` | Оболочка платформы, страница игры, загрузчик встраивания `embed.js` | TypeScript, esbuild |
| `shared/test-vectors` | Общие тестовые векторы симуляции и протокола (JS ↔ C#) | JSON |
| `deploy` | Docker Compose: разработка, домашний сервер, внутренний контур, VPS; Caddy, rathole, бэкапы | Docker |
| `tools/smoke` | Сквозные проверки на живых серверах: дуэль, Identity | Node.js 22+ |

## Быстрый старт (без Docker)

Нужны Node.js 22+ и .NET SDK 10.

```bash
cd games/snowcraft/client && npm install && npm run build && cd ../../..
cd frontend && npm install && npm run build && cd ..
cd server/src/GameBox.Server && dotnet run
```

Откройте http://localhost:5080 — каталог игр. Страница игры живёт на собственном origin: http://snowcraft.localhost:5080/ (браузеры направляют `*.localhost` на эту машину; тот же сервер отличает игру по имени хоста). Пример встраивания на «чужой сайт»: http://localhost:5080/embed-demo.html.

Дуэль на одной машине: нажмите «Пригласить друга» и откройте ссылку в другой вкладке (у каждой вкладки свой гостевой игрок).

### Identity (вход и аккаунты)

Отдельный сервис на OpenIddict (Apache-2.0, без лицензий и продлений) с собственной базой. Запуск рядом с GameBox:

```bash
cd server/src/GameBox.Identity && dotnet run      # http://localhost:5090
```

В Development GameBox сам находит Identity (`GameBox:IdentityAuthority` в `appsettings.Development.json`): на странице игры появляется «Войти» — окно со страницами входа, регистрации и сброса пароля. После входа рядом появляется ссылка «Аккаунт» — страница Identity (`/`), где можно сменить ник и пароль (или задать первый пароль аккаунту, созданному через Google), привязать и отвязать Google (последний способ входа отвязать нельзя), выйти и удалить аккаунт. После смены пароля сессии на других устройствах завершаются, на почту приходит уведомление; новый ник попадает в токены игры при ближайшем обновлении (до 15 минут). Без строки подключения `Identity` база в памяти; письма (подтверждение адреса, сброс пароля) пишутся файлами `.eml` в `server/src/GameBox.Identity/mail/` (в git не попадают), в Docker — в Mailpit (http://localhost:8025). Ключи подписи в разработке временные; в продакшене — PEM-файлы `signing.pem` и `encryption.pem`. Вход через Google появляется, когда заданы `Authentication:Google:ClientId` и `ClientSecret`.

**Удаление аккаунта** (страница «Аккаунт» → «Удалить аккаунт»): в одной транзакции с удалением пользователя Identity записывает задание в свою таблицу `pending_erasures` (outbox), фоновый процесс доставляет его в GameBox (`DELETE /api/v1/players/{id}`, адрес — `Identity:GameBoxInternalUrl`) с повторами 10 с → 20 с → … → раз в час, пока сервер игр не подтвердит. Вызов подписан сервисным токеном Identity (RS256, `sub=service:identity`, `player_type=service`); игроком такой токен быть не может. GameBox удаляет записи таблиц лидеров, логи соло-прогонов и кеш ника, в истории матчей обезличивает игрока (соперник сохраняет свой результат) и ставит отметку `erased_players`, чтобы ещё живой 15-минутный токен не вернул данные.

«Выйти» в игре отзывает refresh-токен вкладки (`connect/revoke`) и завершает вход на Identity во всплывающем окне (`connect/endsession` с возвратом на `auth/callback.html`), так что следующий «Войти» снова спросит пароль; если браузер заблокировал окно, игра всё равно переходит в гостя и подсказывает выйти на странице «Аккаунт».

Как это работает: гость получает токен сразу (`grant_type=urn:gamebox:grant-type:guest`), вход аккаунтом — Authorization Code + PKCE во всплывающем окне, результат возвращается странице `auth/callback.html` через `postMessage`. Access-токен JWT RS256 на 15 минут с claims `sub`, `name`, `player_type` и аудиторией `gamebox`; GameBox проверяет его локально по JWKS. Собственные HS256-токены GameBox остаются для билетов комнат и для работы без Identity.

### База данных и таблицы лидеров

Без строки подключения сервер хранит таблицы в памяти (до перезапуска). С PostgreSQL 15:

```bash
cd server/src/GameBox.Server
dotnet run --ConnectionStrings:GameBox="Host=localhost;Database=gamebox;Username=gamebox;Password=..."
```

Схема — только миграциями EF Core (`server/src/GameBox.Server/Shared/Persistence/Migrations`), они применяются при старте. Новая миграция: `cd server && dotnet tool restore && dotnet tool run dotnet-ef migrations add <Имя> -p src/GameBox.Server -o Shared/Persistence/Migrations` (для Identity — `-p src/GameBox.Identity`). Гости в таблицы не попадают. Без Identity на сервере разработки работает тестовый вход аккаунтом по нику (форма на странице игры, `GameBox:DevAccounts`, только окружение Development).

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
| `DELETE /api/v1/players/{id}` | стереть данные игрока после удаления аккаунта (только сервисный токен Identity) |
| `GET /health` | проверка живости (с БД) |
| `/ws?ticket=…&v=2` | игровой трафик (WebSocket, MessagePack — [docs/PROTOCOL.md](docs/PROTOCOL.md)) |

### Структура сервера

GameBox и Identity устроены одинаково: домены (`Features/<Домен>/`) с техническими слоями внутри: `Controllers`, `Services`, `Repositories`, `Entities`, `Dtos`, `Mappers`, `Validators`; домены — `Auth`, `Games`, `Rooms` (+ `Runtime` — цикл комнаты), `Matchmaking`, `Gateway`, `Leaderboards`, `Results`, `Matches`. Общее — в `Shared/`: `Persistence` (DbContext = Unit of Work, конфигурации, миграции), `Errors` (исключения и глобальный обработчик), `Security`, `Web`, `Options`. Каждый домен регистрирует зависимости своим `Add…Feature()`. Один тип — один файл. Домены Identity — `Accounts` (Razor Pages входа, регистрации, сброса, удаления), `Tokens` (OpenIddict), `Clients`, `Email`.

### Наблюдаемость

Оба сервиса пишут структурированные логи Serilog в stdout: в Development — строками, вне его — JSON (`Observability:JsonLogs`). У каждого HTTP-запроса есть correlation-id: берётся из заголовка `X-Correlation-Id` (если он короткий и без спецсимволов) или из trace id, возвращается в ответе и попадает во все строки лога запроса. Журнал запросов: 4xx — Warning, 5xx — Error, `/health` и `/metrics` — не засоряют. Логи цикла комнаты помечены полями `Room` и `Game`.

Метрики Prometheus — `GET /metrics` (на публичном прокси закрыт, собирается во внутренней сети; выключается `Observability:MetricsEnabled=false`):

| Метрика | Что показывает |
| --- | --- |
| `gamebox_rooms_active{status}` | комнаты по состояниям |
| `gamebox_connections_active` | открытые игровые WebSocket |
| `gamebox_connections_rejected_total{reason}` | отказы подключения: `origin`, `ticket`, `room_gone`, `ip_limit`, `not_websocket` |
| `gamebox_connections_dropped_total{reason}` | обрывы по вине сервера/лимитов: `message_too_big`, `rate_limited`, `slow_client`, `io_error` |
| `gamebox_client_rtt_milliseconds` | RTT игроков (клиент сообщает его в heartbeat) |
| `gamebox_room_tick_duration_milliseconds{game}` | время шага симуляции со снапшотом |
| `gamebox_ws_bytes_total{direction}` | трафик WebSocket — база для оценки бинарного протокола |
| `gamebox_matches_finished_total`, `gamebox_solo_verifications_total{accepted}` | матчи и проверки соло |

Плюс стандартные метрики ASP.NET Core (`http_server_request_duration_seconds`, Kestrel) и рантайма .NET (GC, пул потоков).

**Prometheus и Grafana** (`deploy/monitoring`) входят во внутренний контур и dev-compose. Prometheus собирает `/metrics` GameBox и Identity по внутренней сети (хранение — `PROMETHEUS_RETENTION`, по умолчанию 30 дней), Grafana поднимается с готовым источником данных и дашбордом «GameBox — обзор»: доступность, комнаты и соединения, RTT и шаг симуляции (p50/p95/p99), отказы и обрывы по причинам, трафик WebSocket, проверки соло, HTTP (запросы, доля 5xx, p95 по маршрутам), процессор, память, GC и пул потоков .NET. Во внутреннем контуре оба слушают только `127.0.0.1` (Grafana — `:3000`, вход `GRAFANA_ADMIN_USER`/`GRAFANA_ADMIN_PASSWORD` из `.env`), снаружи — через SSH-туннель: `ssh -L 3000:127.0.0.1:3000 сервер`. В dev-compose: Grafana http://localhost:3000 (просмотр без входа), Prometheus http://localhost:9090.

Алерты (`deploy/monitoring/prometheus/rules`): сервис недоступен, больше 5% ответов 5xx, p95 шага симуляции выше 8 мс, p95 RTT игроков выше 200 мс, частые обрывы соединений, всплеск отклонённых соло-результатов. Тест `MonitoringConfigTests` следит, чтобы панели и алерты ссылались только на существующие метрики.

### Уведомления в Telegram

Сработавший алерт Prometheus передаёт в Alertmanager, а тот — сообщением вашего бота в Telegram: 🔴 критичные (сервис недоступен, много 5xx) со звуком и напоминанием раз в 4 часа, 🟠 предупреждения без звука и раз в 12 часов, ✅ «решено», когда проблема ушла. Пока сервис недоступен, предупреждения о нём не шлются (причина одна). Серверу нужен только исходящий доступ к `api.telegram.org`.

1. В Telegram напишите @BotFather → `/newbot` → получите токен вида `123456789:AA…`.
2. Напишите своему боту любое сообщение (или добавьте его в группу дежурных и напишите там).
3. Узнайте id чата: откройте `https://api.telegram.org/bot<ТОКЕН>/getUpdates` и возьмите `message.chat.id` (у групп он отрицательный).
4. Впишите в `.env` внутреннего контура `TELEGRAM_BOT_TOKEN` и `TELEGRAM_CHAT_ID` и перезапустите: `docker compose up -d alertmanager` (из `deploy/internal`). В журнале Alertmanager появится «Уведомления в Telegram включены».
5. Проверка — тестовый алерт, сообщение придёт примерно через 30 секунд:

```bash
docker compose -f deploy/internal/compose.yml exec alertmanager amtool alert add TestAlert severity=warning   --annotation=summary="Проверка уведомлений GameBox" --alertmanager.url=http://localhost:9093
```

Без токена Alertmanager работает «тихо»: алерты видны в его интерфейсе (`127.0.0.1:9093`, в dev — http://localhost:9093), но никуда не уходят. Конфигурация — `deploy/monitoring/alertmanager` (маршруты, шаблон сообщения `templates/telegram.tmpl`); токен подставляется при запуске контейнера и в репозиторий не попадает.

## Проверки

```bash
cd games/snowcraft/client && npm test          # симуляция, дуэль, лог ввода, векторы, подключение к странице
cd server && dotnet test GameBox.slnx          # C#-симуляция, проверка соло, JWT и токены Identity, таблицы, дуэль, аккаунты Identity,
                                               # метрики и correlation-id, архитектурные правила границ модулей (NetArchTest)
# тесты хранилища на настоящем PostgreSQL (иначе пропускаются):
# тесты PostgreSQL поднимают postgres:15 через Testcontainers (нужен Docker) или берут базу из GAMEBOX_TEST_PG;
# без того и другого они пропускаются
cd frontend && npm run typecheck               # строгий TypeScript
node tools/smoke/duel-smoke.mjs                # дуэль на запущенном сервере
node tools/smoke/identity-smoke.mjs            # регистрация → письмо → вход с PKCE → токен в GameBox → сброс пароля → аккаунт → выход → удаление аккаунта и данных в GameBox
```

Изменили кодирование протокола — перезапишите `shared/test-vectors/protocol` (см. [docs/PROTOCOL.md](docs/PROTOCOL.md)). Изменили симуляцию — перегенерируйте векторы (`npm run vectors` в `games/snowcraft/client`) и убедитесь, что C#-порт их проходит.

## Docker

```bash
docker compose -f deploy/dev/compose.yml up --build      # платформа :8081, Identity :8082, письма :8025
```

Отдельная версия SnowCraft без платформы и аккаунтов (рекорды по нику, встраивание на один сайт, за nginx организации) — `deploy/standalone`, инструкция для администраторов — [docs/STANDALONE.md](docs/STANDALONE.md); без Docker (IIS, systemd) — `deploy/native`, [docs/STANDALONE-NATIVE.md](docs/STANDALONE-NATIVE.md).

Продакшен на одной машине со статическим IP — `deploy/home` (Caddy, статика, GameBox, Identity, PostgreSQL с ежедневными копиями, мониторинг), пошагово — [docs/DEPLOY-HOME.md](docs/DEPLOY-HOME.md).

Продакшен с VPS-щитом: `deploy/internal` (GameBox, Identity, PostgreSQL 15, клиент туннеля) и `deploy/vps` (Caddy с Let's Encrypt, сервер туннеля, статика). Секреты — в `.env` рядом с compose-файлом, по образцу `env-template.txt` своей папки (на каждой машине свой); список всех переменных — [docs/ENVIRONMENT.md](docs/ENVIRONMENT.md); ключи токенов Identity — PEM-файлы в `IDENTITY_SECRETS_DIR` (`openssl genrsa -out signing.pem 3072`, то же для `encryption.pem`).

## Встраивание

```html
<div data-gamebox-game="snowcraft" data-gamebox-site="КЛЮЧ_САЙТА"></div>
<script src="https://ПЛАТФОРМА/embed.js" defer></script>
```

События игры приходят на элемент как `gamebox:ready`, `gamebox:matchStart`, `gamebox:matchEnd`, `gamebox:result`, `gamebox:invite`.

**У каждой игры свой origin** (ТЗ 6): платформа — `PLATFORM_DOMAIN` (каталог, `embed.js`), SnowCraft — `SNOWCRAFT_DOMAIN`, поэтому хранилища игр (sessionStorage с токенами, localStorage) не пересекаются. Адреса берутся из `config.json` рядом со статикой: `{ "api": адрес сервера игр, "games": { "snowcraft": адрес страницы игры } }`. В продакшене его собирает Caddy из переменных окружения контейнера frontend (`deploy/caddy/config.json` — шаблон), в разработке отдаёт GameBoxServer (`GameBox:Frontend`). Загрузчик строит iframe на origin игры и принимает сообщения только с него; старые ссылки `платформа/games/snowcraft/…` перенаправляются на домен игры. Страница входа Identity возвращает на `auth/callback.html` origin игры, CORS сервера игр и Identity разрешён для него.

## Правило кода

JS и TS пишутся классами (методы и статические методы), а не наборами функций.
