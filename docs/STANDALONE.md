# SnowCraft — отдельная версия: развёртывание и сопровождение

Документ для администраторов виртуальной машины и веб-команды сайта, на страницу которого встраивается игра. Ветка репозитория — `release/standalone`.

## 1. Что это

SnowCraft — браузерная игра «снежная битва»: игрок против компьютера (20 раундов) и дуэль 3 на 3 с другим человеком по ссылке-приглашению или в быстрой игре со случайным соперником.

**Отдельная версия** — та же игра без платформы GameBox:

- без регистрации, аккаунтов и сервера входа (Identity);
- после партии с компьютером игрок вводит ник и сохраняет результат в общую таблицу рекордов;
- партия проверяется на сервере: сервер повторяет её по записи ходов и сохраняет только совпавший счёт, поэтому подделать рекорд из браузера нельзя;
- игра встраивается на страницу сайта одним скриптом и показывается во фрейме.

### Подход

Код отдельной версии не ответвляется от платформы, а добавлен к ней модулями, которые включаются настройками:

| Часть | Где | Что делает |
| --- | --- | --- |
| Модуль «рекорды по нику» | `server/src/GameBox.Server/Features/NickScores` | API `/api/v1/nick-scores`: сохранить результат, таблица, скрытие ников. Включается `GameBox:NickScores:Enabled` (на платформе выключен) |
| Проверка партии повтором | `Features/Results/Services/SoloReplayVerifier` | Общая для таблиц платформы и рекордов по нику |
| Фильтр ников | `Shared/Security/NickFilter` | Мат и оскорбления, в том числе написанные латиницей, цифрами, через точки и повторами букв; выдача себя за администрацию |
| Страница игры | `frontend/src/standalone`, `frontend/standalone` | Меню режимов, ник, форма сохранения рекорда, таблица; без входа и аккаунтов |
| Образ и запуск | `deploy/standalone`, `deploy/nginx/snowcraft.conf` | Один образ (сервер игр + страница), PostgreSQL, ежедневные копии; HTTPS — на nginx организации |

Платформа (`main`) этими изменениями не затрагивается: ветку можно влить в `main`, и одна кодовая база будет обслуживать оба варианта.

Без Docker — как обычный сайт в IIS или сервис systemd за nginx — [docs/STANDALONE-NATIVE.md](STANDALONE-NATIVE.md).

## 2. Схема

```
Страница сайта (например https://example.ru/igra)
  <div data-gamebox-game="snowcraft" data-gamebox-site="main"></div>
  <script src="https://ИГРА/embed.js" defer></script>
        │ создаёт iframe
        ▼
https://ИГРА/ ──▶ nginx организации (TLS, сертификат) ──▶ 127.0.0.1:8080
                                                            ┌──────────────────────────────────────────┐
                                                            │ Docker на виртуальной машине             │
                                                            │  snowcraft — сервер игр + страница игры │
                                                            │  postgres  — PostgreSQL 15 (рекорды)     │
                                                            │  backup    — ежедневная копия базы       │
                                                            └──────────────────────────────────────────┘
```

На одном адресе игры (`ИГРА`, например `snowcraft.example.ru`) работают страница игры, загрузчик `embed.js`, HTTP API и WebSocket дуэлей.

## 3. Какие данные хранятся

| Данные | Где | Срок |
| --- | --- | --- |
| Ник (введённый игроком), очки, раунд, время рекорда | PostgreSQL, таблица `nick_scores` | Пока не удалены вручную; смена сезона (`SEASON`) начинает новую таблицу |
| Гостевая сессия (случайный идентификатор и ник для дуэли) | Только в памяти браузера и в подписанном токене; на сервере не хранится | 15 минут |
| Комнаты дуэлей | Память сервера | До конца матча, максимум 10 минут ожидания |
| IP игрока | Журналы контейнера и ограничение частоты запросов в памяти | По настройке журналов Docker |
| Ник в браузере | `localStorage` на домене игры (чтобы не вводить заново) | До очистки браузером |

Почта, имена, пароли и cookie не собираются. Ник — произвольная строка от 2 до 24 символов, выбирает её сам игрок.

## 4. Что нужно подготовить

| Кто | Что |
| --- | --- |
| Администраторы | Виртуальная машина: Linux x86-64 (например Ubuntu 24.04 LTS), 2 vCPU, 2 ГБ памяти, 10 ГБ диска. [Docker Engine с плагином compose](https://docs.docker.com/engine/install/). nginx (на этой же машине или перед ней) |
| DNS | Запись для домена игры (например `snowcraft.example.ru`) на адрес nginx |
| Сертификаты | Сертификат и ключ на домен игры (подойдёт wildcard организации) |
| Сеть | Входящий 443 (и 80 для перенаправления) к nginx. Исходящий доступ из машины нужен только при сборке образа: Docker Hub, `mcr.microsoft.com`, `registry.npmjs.org`, `api.nuget.org`. Без интернета соберите образ на другой машине и перенесите его (раздел 10) |
| Веб-команда сайта | Место на странице и код встраивания (раздел 7); если на сайте есть CSP — разрешить домен игры |

## 5. Установка

```bash
git clone --branch release/standalone https://github.com/uodrone/gamebox.git /opt/snowcraft
cd /opt/snowcraft/deploy/standalone
cp env-template.txt .env
chmod 600 .env
nano .env
```

Заполните в `.env`:

| Переменная | Пример | Что это |
| --- | --- | --- |
| `GAME_DOMAIN` | `snowcraft.example.ru` | Домен игры, без `https://` |
| `EMBED_ORIGIN_1`, `EMBED_ORIGIN_2` | `https://example.ru`, `https://www.example.ru` | Сайт, на котором игре разрешено показываться во фрейме |
| `TOKEN_SECRET` | `openssl rand -hex 32` | Секрет подписи гостевых сессий |
| `POSTGRES_PASSWORD` | `openssl rand -hex 32` | Пароль базы |
| `ADMIN_TOKEN` | `openssl rand -hex 32` | Токен для скрытия неприемлемых ников (раздел 9) |

Остальные значения подходят по умолчанию, их описание — в самом шаблоне и в [ENVIRONMENT.md](ENVIRONMENT.md). Сохраните копию `.env` в хранилище паролей: без `POSTGRES_PASSWORD` не открыть резервные копии.

Запуск (первая сборка образа — несколько минут):

```bash
docker compose up -d --build --wait
docker compose ps           # snowcraft — healthy, postgres — healthy, backup — running
curl -s http://127.0.0.1:8080/health     # Healthy
```

База и таблица создаются автоматически при первом запуске.

## 6. nginx

Готовый конфиг — [`deploy/nginx/snowcraft.conf`](../deploy/nginx/snowcraft.conf):

```bash
sudo cp /opt/snowcraft/deploy/nginx/snowcraft.conf /etc/nginx/conf.d/snowcraft.conf
sudo nano /etc/nginx/conf.d/snowcraft.conf   # домен игры и пути к сертификату
sudo nginx -t && sudo systemctl reload nginx
```

Что в нём важно и что учесть, если конфиг собирается под свои правила:

- **WebSocket** (`location = /ws`): `proxy_http_version 1.1`, заголовки `Upgrade` и `Connection`, `proxy_read_timeout 1h`. Без них дуэли не подключатся.
- **Реальный IP игрока**: `X-Forwarded-For $remote_addr`. Сервер игр доверяет этому заголовку только от адреса `PROXY_IP` (по умолчанию `172.31.0.1`: так контейнер видит nginx на этой же машине). Если nginx на другой машине — укажите её IP в `PROXY_IP` и `BIND_ADDRESS` (адрес этой машины), а порт 8080 закройте от остальных сетевым экраном. Если перед nginx стоит ещё один балансировщик, настройте в nginx `real_ip` от него, иначе все игроки будут «с одного IP» и упрутся в ограничение частоты.
- **Закрыто снаружи**: `/metrics`, `/swagger`, `/openapi`, администрирование ников.
- **Размер запроса**: `client_max_body_size 4m` (запись ходов длинной партии).
- `proxy_set_header` прописаны в каждом `location` целиком: nginx не наследует их с уровня `server`, если в `location` есть свои.

## 7. Встраивание на сайт

Код для страницы сайта (веб-команде):

```html
<div data-gamebox-game="snowcraft" data-gamebox-site="main"></div>
<script src="https://snowcraft.example.ru/embed.js" defer></script>
```

- Загрузчик создаёт iframe с игрой; высота подстраивается под содержимое.
- Приглашение в дуэль: игра присылает странице код комнаты, загрузчик строит ссылку на **эту же страницу сайта** с параметром `sc_room`. Друг открывает ссылку и попадает в ту же комнату на сайте. Серверных перенаправлений нет, токенов в ссылке нет.
- Необязательные атрибуты: `data-gamebox-theme="dark"` (тёмная тема), `data-gamebox-height="520"` (начальная высота).
- Если на сайте настроен CSP, добавьте домен игры: `script-src https://snowcraft.example.ru; frame-src https://snowcraft.example.ru`.
- Игра разрешает показ во фрейме только на адресах `EMBED_ORIGIN_1` и `EMBED_ORIGIN_2` (заголовок `Content-Security-Policy: frame-ancestors`). На других сайтах фрейм будет пустым.
- Открыть игру без сайта можно и напрямую: `https://snowcraft.example.ru/`.

## 8. Проверка после установки

1. `https://snowcraft.example.ru/` — страница игры, замок сертификата.
2. Страница сайта с кодом встраивания — игра во фрейме, таблица рекордов внизу.
3. Сыграть с компьютером до конца партии, ввести ник, нажать «Сохранить» — ник появился в таблице.
4. «Пригласить друга» — ссылка ведёт на страницу сайта; открыть её на другом устройстве (например, телефоне через мобильный интернет) — оба игрока в одной дуэли.
5. Снаружи закрыто: `curl -s -o /dev/null -w '%{http_code}' https://snowcraft.example.ru/metrics` — `404`.

## 9. Сопровождение

### Неприемлемый ник в таблице

Фильтр отсекает мат и оскорбления, но любой фильтр можно обойти. Скрытый ник исчезает из таблицы и больше не принимает результаты. Команды выполняются на самой машине (снаружи nginx эти адреса закрывает):

```bash
cd /opt/snowcraft/deploy/standalone
TOKEN=$(grep '^ADMIN_TOKEN=' .env | cut -d= -f2)
NICK=$(python3 -c "import urllib.parse,sys;print(urllib.parse.quote(sys.argv[1]))" 'Плохой ник')

curl -X PUT    -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:8080/api/v1/nick-scores/snowcraft/hidden/$NICK"   # скрыть (можно и заранее)
curl           -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:8080/api/v1/nick-scores/snowcraft/hidden"         # список скрытых
curl -X DELETE -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:8080/api/v1/nick-scores/snowcraft/hidden/$NICK"   # вернуть
```

Ник сравнивается без учёта регистра и с `ё` = `е`. Постоянно запрещённые слова можно добавить в `compose.yml` переменными `GameBox__BlockedNickWords__0`, `__1`… в разделе `environment` сервиса `snowcraft`.

### Новая таблица (сезон)

Поменяйте `SEASON` в `.env` (например на `s2`) и выполните `docker compose up -d`. Таблица начнётся заново, старые записи останутся в базе.

### Резервные копии и восстановление

Контейнер `backup` каждый день в 03:00 по Москве сохраняет базу в `deploy/standalone/backups` и хранит копии 14 дней. Вывезите копии за пределы машины штатными средствами резервного копирования организации.

```bash
docker compose logs backup                 # когда следующая копия
docker compose run --rm backup once        # копия сейчас (например, перед обновлением)

# восстановление
docker compose stop snowcraft
docker compose exec -T postgres pg_restore -U snowcraft -d snowcraft --clean --if-exists < backups/snowcraft-ДАТА.dump
docker compose start snowcraft
```

### Обновление

```bash
cd /opt/snowcraft
docker compose -f deploy/standalone/compose.yml run --rm backup once
git pull
cd deploy/standalone && docker compose up -d --build --wait
docker image prune -f
```

Миграции базы применяются при старте. Идущие дуэли при перезапуске прервутся, поэтому обновляйте, когда играющих мало.

### Журналы и мониторинг

```bash
docker compose logs -f snowcraft           # журналы сервера (JSON, по строке на событие)
curl -s http://127.0.0.1:8080/health       # Healthy / Unhealthy
curl -s http://127.0.0.1:8080/metrics      # метрики Prometheus: комнаты, соединения, проверки результатов, HTTP
```

Если в организации есть Prometheus, добавьте цель `ИМЯ_МАШИНЫ:8080/metrics` (тогда `BIND_ADDRESS` — адрес машины, доступ к порту — только с Prometheus и nginx). Готовые правила алертов и дашборд Grafana — в `deploy/monitoring`.

## 10. Если на машине нет доступа в интернет

Соберите образ на машине с интернетом из той же ветки и перенесите:

```bash
docker build -f deploy/standalone/Dockerfile -t snowcraft-standalone:latest .
docker save snowcraft-standalone:latest postgres:15-alpine | gzip > snowcraft-images.tar.gz
# на целевой машине
gunzip -c snowcraft-images.tar.gz | docker load
cd /opt/snowcraft/deploy/standalone && docker compose up -d --wait     # без --build
```

## 11. Частые проблемы

| Признак | Причина и решение |
| --- | --- |
| Дуэль не подключается, в журнале сервера `bad_origin` | `GAME_DOMAIN` не совпадает с адресом, по которому открыта игра |
| Дуэль не подключается, в nginx `400`/`502` на `/ws` | Нет заголовков `Upgrade`/`Connection` или `proxy_http_version 1.1` в `location = /ws` |
| Фрейм на сайте пустой, в консоли браузера `frame-ancestors` | Адрес сайта не указан в `EMBED_ORIGIN_1`/`EMBED_ORIGIN_2` или в коде встраивания не `data-gamebox-site="main"` |
| Скрипт `embed.js` не загружается на сайте | CSP сайта: добавить домен игры в `script-src` и `frame-src` |
| «Слишком много попыток» у всех сразу | Сервер видит один IP у всех игроков: проверьте `PROXY_IP` и `real_ip`, если перед nginx есть балансировщик |
| «Сервер не подтвердил результат» | Партия не совпала при повторе (подделка или устаревшая страница в кеше браузера — обновить страницу) |
