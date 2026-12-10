# Переменные окружения GameBox

Все настройки, которые задаются окружением, в одном месте. Шаблоны с комментариями лежат рядом с тем, кто их читает (`env-template.txt`):

| Шаблон | Кто читает | Как использовать |
| --- | --- | --- |
| [`deploy/standalone/env-template.txt`](../deploy/standalone/env-template.txt) | отдельная версия SnowCraft за nginx ([docs/STANDALONE.md](STANDALONE.md)) | `cp env-template.txt .env`, заполнить, `chmod 600 .env`, `docker compose up -d --build` из папки |
| [`deploy/home/env-template.txt`](../deploy/home/env-template.txt) | compose домашнего сервера (всё на одной машине, [docs/DEPLOY-HOME.md](DEPLOY-HOME.md)) | `cp env-template.txt .env`, заполнить, `chmod 600 .env`, `docker compose up -d --build` из папки |
| [`deploy/internal/env-template.txt`](../deploy/internal/env-template.txt) | compose внутреннего контура | так же |
| [`deploy/vps/env-template.txt`](../deploy/vps/env-template.txt) | compose на VPS | так же |
| [`deploy/dev/env-template.txt`](../deploy/dev/env-template.txt) | compose для разработки (необязательно) | так же |
| [`server/src/GameBox.Server/env-template.txt`](../server/src/GameBox.Server/env-template.txt) | сервер игр | справочник: в Docker значения задаёт compose, без Docker — окружение процесса |
| [`server/src/GameBox.Identity/env-template.txt`](../server/src/GameBox.Identity/env-template.txt) | Identity Server | так же |

Правила (ТЗ 18.3): `.env` не коммитится (`.gitignore`), на каждой машине и в каждой среде — свой, права `600`. Docker Compose сам читает `.env` из папки compose-файла. Сервисы .NET `.env` не читают: им значения передаёт compose (`environment:`), а имена переменных — стандарт ASP.NET Core (`Секция__Ключ`, элементы массива `__0`, `__1`…).

`CI` (скрипт `tools/ci/check-env.mjs`) проверяет, что каждая переменная из compose-файлов есть в шаблоне его папки, что в шаблонах нет лишних и что все они описаны здесь.

## Compose: отдельная версия SnowCraft (`deploy/standalone`)

Сервер игр со страницей игры, PostgreSQL и бэкапы; HTTPS и домен — на nginx организации ([docs/STANDALONE.md](STANDALONE.md)). Без Identity и аккаунтов.

| Переменная | Обязательна | По умолчанию | Назначение |
| --- | --- | --- | --- |
| `GAME_DOMAIN` | да | — | Домен игры: страница, API и WebSocket на одном адресе |
| `EMBED_ORIGIN_1` | да | — | Сайт, на который встраивается игра (origin) |
| `EMBED_ORIGIN_2` | нет | пусто | Второй адрес сайта (например, с www) |
| `BIND_ADDRESS` | нет | `127.0.0.1` | Где сервер игр ждёт nginx |
| `HTTP_PORT` | нет | `8080` | Порт для nginx |
| `PROXY_IP` | нет | `172.31.0.1` | Адрес nginx, как его видит контейнер (шлюз сети Docker или IP машины с nginx) |
| `TOKEN_SECRET` | да | — | Секрет гостевых сессий и билетов комнат, ≥ 32 символов |
| `POSTGRES_PASSWORD` | да | — | Пароль базы `snowcraft` |
| `ADMIN_TOKEN` | нет | пусто | Токен скрытия ников (`X-Admin-Token`); пусто — скрытие выключено |
| `SEASON` | нет | `s1` | Сезон таблицы рекордов: новое значение начинает таблицу заново |
| `BACKUP_DIR`, `BACKUP_HOUR_UTC`, `BACKUP_KEEP_DAYS` | нет | `./backups`, `0`, `14` | Ежедневные копии базы, как в `deploy/home` |
| `METRICS_ENABLED` | нет | `true` | `/metrics` для Prometheus (nginx наружу не отдаёт) |

## Compose: домашний сервер (`deploy/home`)

Всё на одной машине со статическим IP: переменные внутреннего контура (таблица ниже) без `TUNNEL_PROXY_IP` — прокси свой, его адрес в сети Docker постоянный (`172.29.0.10`) и уже вписан в `TrustedProxies`, — плюс домены VPS и следующие:

| Переменная | Обязательна | По умолчанию | Назначение |
| --- | --- | --- | --- |
| `ACME_EMAIL` | да | — | Почта для Let's Encrypt |
| `GAMEBOX_DOMAIN` | да | — | Домен API и WebSocket сервера игр; попадает в `config.json` |
| `BACKUP_DIR` | нет | `./backups` | Папка ежедневных копий баз (`pg_dump`, формат custom) |
| `BACKUP_HOUR_UTC` | нет | `0` | Час копирования по UTC (0 — 03:00 МСК) |
| `BACKUP_KEEP_DAYS` | нет | `14` | Сколько суток хранить копии |
| `MONITORING_BIND` | нет | `127.0.0.1` | Адрес, на котором слушают Grafana, Prometheus и Alertmanager (IP сервера в домашней сети — доступ из дома) |

Контейнер `backup` (скрипт [`deploy/backup/pg-backup.sh`](../deploy/backup/pg-backup.sh)) получает `PGHOST`, `PGUSER`, `PGPASSWORD`, `BACKUP_HOUR_UTC`, `BACKUP_KEEP_DAYS` от compose; `BACKUP_DATABASES` (по умолчанию `gamebox identity`) задаётся только при ручном запуске.

## Compose: внутренний контур (`deploy/internal`)

| Переменная | Обязательна | По умолчанию | Назначение |
| --- | --- | --- | --- |
| `PLATFORM_DOMAIN` | да | — | Домен платформы; CORS сервера игр |
| `SNOWCRAFT_DOMAIN` | да | — | Домен страницы игры; CORS, вход и выход Identity |
| `IDENTITY_DOMAIN` | да | — | Домен Identity; issuer токенов, по нему сервер игр проверяет подпись |
| `GAMEBOX_TOKEN_SECRET` | да | — | Секрет HS256 для билетов комнат, не короче 32 символов (`openssl rand -base64 48`) |
| `TUNNEL_PROXY_IP` | нет | пусто | IP клиента туннеля в сети Docker: только ему доверяется `X-Forwarded-For` |
| `POSTGRES_SUPERUSER` | нет | `postgres` | Суперпользователь PostgreSQL |
| `POSTGRES_SUPERUSER_PASSWORD` | да | — | Его пароль |
| `GAMEBOX_DB_PASSWORD` | да | — | Пароль пользователя базы `gamebox` |
| `IDENTITY_DB_PASSWORD` | да | — | Пароль пользователя базы `identity` |
| `IDENTITY_SECRETS_DIR` | нет | `./secrets` | Папка с `signing.pem` и `encryption.pem` (`openssl genrsa -out signing.pem 3072`) |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | нет | пусто | Вход через Google; пусто — кнопка скрыта |
| `SMTP_HOST` | да | — | SMTP-сервер для писем подтверждения и сброса пароля |
| `SMTP_PORT` | нет | `587` | Порт SMTP (STARTTLS) |
| `SMTP_USER`, `SMTP_PASSWORD` | нет | пусто | Учётные данные SMTP |
| `SMTP_FROM` | да | — | Адрес отправителя (у домена нужны SPF, DKIM, DMARC) |
| `PROMETHEUS_RETENTION` | нет | `30d` | Срок хранения метрик |
| `GRAFANA_ADMIN_USER` | нет | `admin` | Вход в Grafana |
| `GRAFANA_ADMIN_PASSWORD` | да | — | Пароль Grafana |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | нет | пусто | Уведомления о сбоях в Telegram; пусто — без отправки |

## Compose: VPS (`deploy/vps`)

| Переменная | Обязательна | Назначение |
| --- | --- | --- |
| `ACME_EMAIL` | да | Почта для Let's Encrypt |
| `PLATFORM_DOMAIN` | да | Каталог, `embed.js`, `config.json` |
| `SNOWCRAFT_DOMAIN` | да | Страница игры на собственном origin |
| `GAMEBOX_DOMAIN` | да | API и WebSocket сервера игр (в туннель); попадает в `config.json` |
| `IDENTITY_DOMAIN` | да | Identity (в туннель) |

Внутри VPS эти значения получают Caddy-прокси (`Caddyfile.vps`) и контейнер статики (`GAMEBOX_DOMAIN`, `SNOWCRAFT_DOMAIN` — для `config.json` и маршрутизации по домену игры). Токены туннеля — не в `.env`, а в `deploy/rathole/*.toml`.

## Compose: разработка (`deploy/dev`)

| Переменная | Обязательна | Назначение |
| --- | --- | --- |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | нет | Проверить уведомления на своём боте |

Остальное в dev-compose задано тестовыми значениями прямо в `compose.yml`.

## Сервер игр (`GameBox.Server`)

| Переменная | По умолчанию | Назначение |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | `Development` включает тестовый вход аккаунтом, Swagger, подробные ошибки |
| `ASPNETCORE_URLS` | `http://+:8080` | Адрес прослушивания |
| `GameBox__TokenSecret` | — | Секрет HS256 (обязателен, ≥ 32 символов) |
| `ConnectionStrings__GameBox` | пусто | PostgreSQL; пусто — данные в памяти |
| `GameBox__AllowedOrigins__N` | пусто | Origin, которым разрешены API и WebSocket |
| `GameBox__TrustedProxies__N` | пусто | IP прокси для `X-Forwarded-For` |
| `GameBox__EmbedSites__<ключ>__N` | пусто | Сайты-встройщики по ключу (в разработке; в продакшене — Caddy) |
| `GameBox__IdentityAuthority` | пусто | Issuer Identity; пусто — без аккаунтов |
| `GameBox__IdentityInternalAddress` | пусто | Адрес Identity во внутренней сети для JWKS |
| `GameBox__IdentityRequireHttps` | `true` | HTTPS для метаданных Identity |
| `GameBox__IdentityClientId` | `gamebox-web` | Клиент платформы в Identity |
| `GameBox__Audience` | `gamebox` | Аудитория токенов |
| `GameBox__Season` | `s1` | Сезон таблиц лидеров |
| `GameBox__GuestTokenMinutes` | `15` | Срок собственных гостевых токенов |
| `GameBox__GuestRenewDays` | `30` | Сколько дней после истечения гостевой токен годится для продления с тем же игроком (один браузер — один гость) |
| `GameBox__RoomTtlSeconds` | `600` | Сколько живёт комната-приглашение, если соперник не пришёл |
| `GameBox__ReconnectGraceSeconds` | `30` | Grace-период переподключения; столько же ждёт комната, если создатель закрыл вкладку до начала матча |
| `GameBox__HeartbeatTimeoutSeconds` | `20` | Отключение без heartbeat |
| `GameBox__QuickMatchWaitSeconds` | `15` | Ожидание в быстрой игре |
| `GameBox__MaxRoomsPerPlayer` | `3` | Открытых комнат на игрока |
| `GameBox__MaxConnectionsPerIp` | `16` | WebSocket-соединений с IP |
| `GameBox__MaxMessageBytes` | `4096` | Размер сообщения клиента |
| `GameBox__MaxMessagesPerSecond` | `90` | Частота сообщений клиента |
| `GameBox__DevAccounts` | `false` | Тестовый вход по нику (только разработка) |
| `GameBox__StaticRoot` | пусто | Раздавать статику Frontend (разработка) |
| `GameBox__Frontend__Api`, `GameBox__Frontend__Games__<игра>` | пусто | `config.json` (разработка и отдельная версия) |
| `GameBox__NickScores__Enabled` | `false` (`true` в образе отдельной версии) | Рекорды по нику: `/api/v1/nick-scores` |
| `GameBox__NickScores__AdminToken` | пусто | Токен скрытия ников; пусто — администрирование выключено |
| `GameBox__BlockedNickWords__N` | пусто | Дополнительные запрещённые слова в никах |

## Identity Server (`GameBox.Identity`)

| Переменная | По умолчанию | Назначение |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT`, `ASPNETCORE_URLS` | `Production`, `http://+:8080` | Как у сервера игр; вне Development обязательны PEM-ключи |
| `Identity__Issuer` | — | Внешний адрес, issuer токенов (обязателен) |
| `ConnectionStrings__Identity` | пусто | PostgreSQL; пусто — аккаунты в памяти |
| `Identity__SigningKeyPath`, `Identity__EncryptionKeyPath` | пусто | RSA-ключи в PEM; пусто — временные (только разработка) |
| `Identity__RedirectUris__N`, `Identity__PostLogoutRedirectUris__N` | пусто | `auth/callback.html` на домене каждой игры |
| `Identity__AllowedOrigins__N` | пусто | CORS для `/connect/token` |
| `Identity__TrustedProxies__N` | пусто | IP прокси для `X-Forwarded-For` |
| `Identity__GameBoxInternalUrl` | пусто | Сервер игр для удаления данных игрока; пусто — задания копятся |
| `Identity__ErasureIntervalSeconds` | `15` | Период доставки заданий на удаление |
| `Identity__GameAudience`, `Identity__WebClientId` | `gamebox`, `gamebox-web` | Должны совпадать с настройками сервера игр |
| `Identity__AccessTokenMinutes`, `Identity__RefreshTokenDays` | `15`, `30` | Сроки токенов |
| `Identity__DataProtectionPath` | `/keys` в образе | Ключи cookie и ссылок из писем |
| `Identity__PrivacyPolicyUrl` | `/Privacy` | Политика обработки ПДн |
| `Email__Mode` | `Smtp` (`Pickup` в разработке) | `Smtp` или файлы `.eml` |
| `Email__Host`, `Email__Port`, `Email__UseStartTls`, `Email__User`, `Email__Password` | — | SMTP |
| `Email__FromAddress`, `Email__FromName` | — | Отправитель |
| `Email__PickupDirectory` | `mail` | Папка писем в режиме `Pickup` |
| `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret` | пусто | Вход через Google |

## Общие для обоих сервисов

| Переменная | По умолчанию | Назначение |
| --- | --- | --- |
| `Observability__JsonLogs` | JSON вне Development | Формат логов |
| `Observability__MetricsEnabled` | `true` | Эндпоинт `/metrics` |
| `Observability__MetricsPath` | `/metrics` | Путь метрик |
| `Serilog__MinimumLevel__Default` | `Information` | Уровень логов |
| `HEALTHCHECK_URL` | `http://localhost:8080/health` | Что проверяет `--healthcheck` контейнера |

## Контейнеры инфраструктуры

| Контейнер | Переменные (задаёт compose) |
| --- | --- |
| `postgres` | `POSTGRES_USER`, `POSTGRES_PASSWORD`, `GAMEBOX_DB_PASSWORD`, `IDENTITY_DB_PASSWORD` (init-скрипт создаёт базы и пользователей) |
| `frontend` (VPS, домашний сервер) | `GAMEBOX_DOMAIN`, `SNOWCRAFT_DOMAIN` — для `config.json` и домена игры в `Caddyfile.static` |
| `proxy` (VPS, домашний сервер) | `ACME_EMAIL`, `PLATFORM_DOMAIN`, `SNOWCRAFT_DOMAIN`, `GAMEBOX_DOMAIN`, `IDENTITY_DOMAIN` |
| `alertmanager` | `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID`, `TELEGRAM_API_URL` (по умолчанию `https://api.telegram.org`) |
| `grafana` | `GF_SECURITY_ADMIN_USER`, `GF_SECURITY_ADMIN_PASSWORD` и др. `GF_*` |

## Тесты и инструменты

| Переменная | Где | Назначение |
| --- | --- | --- |
| `GAMEBOX_TEST_PG` | тесты сервера | Строка подключения к своему PostgreSQL вместо Testcontainers |
| `GAMEBOX_WRITE_PROTOCOL_VECTORS` | тесты сервера | `1` — перезаписать `shared/test-vectors/protocol` |
