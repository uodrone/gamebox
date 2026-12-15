# Обновление «Снежной битвы» на game.directum.ru

Инструкция для администраторов сервера. Сейчас на https://game.directum.ru/ работает сборка от 7 декабря 2026 года (заголовок страницы «SnowCraft — снежная битва»). Её заменяет версия из ветки `release/snowballs-only` репозитория https://github.com/uodrone/gamebox.

Общие сведения о варианте без Docker — [STANDALONE-NATIVE.md](STANDALONE-NATIVE.md), разделы 4–5. Здесь — конкретные шаги для этого сервера и то, что отличается от старой сборки.

## 1. Что меняется и почему нельзя просто скопировать файлы

| Было | Стало | Что сделать |
| --- | --- | --- |
| Секрет подписи зашит в `appsettings.json` | Секрет обязателен и задаётся только в настройках сервера; без него сервер не запускается | Задать `GameBox__TokenSecret` (шаг 4) |
| Игрок определялся по IP — коллеги из одного офиса считались одним игроком | Игрок — гость браузера (`guest:<GUID>`), IP используется только для ограничения частоты запросов | Задать `GameBox__TrustedProxies__0`, иначе все игроки для сервера — один IP nginx и делят общие лимиты (16 соединений дуэлей, 30 входов в минуту на всех) |
| Рекорды выключены | Рекорды по нику включены, ник закреплён за браузером | PostgreSQL и `ConnectionStrings__GameBox` (шаг 3) |
| База — миграция `StandaloneReset` | Другая цепочка миграций | Новая пустая база (шаг 3) |
| nginx отдаёт страницу сам, на сервер — только API | Страницу, API и WebSocket отдаёт сервер игр, nginx только проксирует | Заменить конфигурацию nginx (шаг 5) |

## 2. До начала

На сервере:

```bash
lsb_release -ds          # Ubuntu 22.04 или 24.04: .NET 10 на Ubuntu 20.04 не поддерживается
nginx -v                 # сейчас 1.18 — учтено в шаге 5
dotnet --list-runtimes   # нужен Microsoft.AspNetCore.App 10.0.x, лучше 10.0.16 и новее (исправления безопасности)
psql --version           # PostgreSQL 15 или новее
```

Если ASP.NET Core Runtime 10 нет или он старше 10.0.16 — `sudo apt install aspnetcore-runtime-10.0` (репозиторий Microsoft или дистрибутива).

Запишите, где лежит текущая сборка и как она запущена (`systemctl list-units | grep -i -E "snow|game"`, `ls /etc/nginx/sites-enabled /etc/nginx/conf.d`): это нужно для отката (шаг 8).

## 3. База данных

Старая версия рекорды не хранила, переносить нечего. Создайте новую пустую базу — таблицы сервер создаст сам при первом запуске:

```bash
sudo -u postgres psql -c "CREATE USER snowcraft WITH PASSWORD '<пароль>';"
sudo -u postgres psql -c "CREATE DATABASE snowcraft OWNER snowcraft;"
```

Старую базу (если она есть) не трогайте до проверки новой версии. Не подключайте новую версию к старой базе: её миграции с ней несовместимы, сервер не запустится.

Копии базы — раз в сутки через cron ([STANDALONE-NATIVE.md](STANDALONE-NATIVE.md), раздел 4).

## 4. Сборка и установка

**Сборка** — на любой машине с Node.js 24, .NET SDK 10 и git (сервер для этого не нужен):

```bash
git clone -b release/snowballs-only https://github.com/uodrone/gamebox.git
cd gamebox
node deploy/native/build-package.mjs --out ./out/snowcraft --site https://game.directum.ru/ --embed https://test-www.directum.ru
```

Результат — папка `out/snowcraft`: сервер игр и страница игры в `wwwroot`. Файл `web.config` в ней — только для IIS, на Linux он не нужен.

**Установка** на сервер — в отдельную папку, старую сборку не перезаписывать:

```bash
sudo mkdir -p /opt/snowcraft
sudo rsync -a --delete --exclude web.config ./out/snowcraft/ /opt/snowcraft/   # или scp и распаковка
sudo useradd --system --no-create-home --shell /usr/sbin/nologin snowcraft     # если пользователя ещё нет
sudo chown -R root:snowcraft /opt/snowcraft && sudo chmod -R o-rwx /opt/snowcraft
```

**Настройки** — `/etc/snowcraft/snowcraft.env` (шаблон `deploy/native/snowcraft.env.example`), права `600`, владелец root:

```bash
sudo mkdir -p /etc/snowcraft
sudo cp deploy/native/snowcraft.env.example /etc/snowcraft/snowcraft.env
sudo chmod 600 /etc/snowcraft/snowcraft.env
```

Заполните:

```ini
# openssl rand -base64 36 — не короче 32 символов; хранить только здесь
GameBox__TokenSecret=<секрет>
GameBox__Frontend__Games__snowcraft=https://game.directum.ru/
GameBox__AllowedOrigins__0=https://game.directum.ru
# сайты, на которые встраивается игра (ключ main — как в data-gamebox-site на странице сайта)
GameBox__EmbedSites__main__0=https://test-www.directum.ru
GameBox__EmbedSites__main__1=https://www.directum.ru
ConnectionStrings__GameBox=Host=localhost;Database=snowcraft;Username=snowcraft;Password=<пароль из шага 3>
# токен скрытия неприемлемых ников (openssl rand -hex 32); пусто — скрытие выключено
GameBox__NickScores__AdminToken=<токен>
GameBox__Season=s1
Observability__MetricsEnabled=true
```

Остальное уже задано в `deploy/native/snowcraft.service`: адрес `127.0.0.1:8080`, включённые рекорды, nginx на этой машине как доверенный прокси (`GameBox__TrustedProxies__0=127.0.0.1`). Если nginx стоит на другой машине — замените там `127.0.0.1` на её IP.

**Сервис:**

```bash
sudo cp deploy/native/snowcraft.service /etc/systemd/system/
sudo systemctl daemon-reload
```

Если старая сборка тоже слушает порт 8080 — остановите её непосредственно перед запуском новой (шаг 6).

## 5. nginx

Возьмите `deploy/nginx/snowcraft.conf` и поправьте под этот сервер:

1. `snowcraft.example.ru` → `game.directum.ru` (в обоих `server_name` и путях сертификата);
2. пути `ssl_certificate` и `ssl_certificate_key` — те, что сейчас используются для game.directum.ru;
3. **nginx 1.18 не знает директиву `http2 on;`** (она появилась в 1.25.1). Замените две строки

   ```nginx
   listen 443 ssl;
   http2 on;
   ```

   на

   ```nginx
   listen 443 ssl http2;
   ```

   и так же для `listen [::]:443 ssl;`.

Новый файл заменяет текущий блок `server` для game.directum.ru: старый (с отдачей статики из папки) сохраните под другим именем вне `sites-enabled`/`conf.d` — для отката. Два блока с одним `server_name` одновременно включать нельзя.

Конфигурация закрывает снаружи `/metrics`, `/swagger`, `/openapi` и администрирование ников, проксирует WebSocket `/ws` с долгими таймаутами и передаёт серверу реальный IP игрока.

## 6. Переключение

```bash
sudo nginx -t                                   # синтаксис новой конфигурации
sudo systemctl stop <старый сервис>             # если он занимает 127.0.0.1:8080
sudo systemctl enable --now snowcraft
curl -s http://127.0.0.1:8080/health            # Healthy
journalctl -u snowcraft -n 50 --no-pager        # «Применена миграция …», без ошибок
sudo systemctl reload nginx
```

Простой — от остановки старого сервиса до `reload nginx`, обычно меньше минуты.

## 7. Проверка

Снаружи (с любого компьютера):

```bash
curl -s https://game.directum.ru/ | grep -o '<title>[^<]*'                 # <title>Снежная битва
curl -s https://game.directum.ru/config.json                               # JSON с адресом игры
curl -s https://game.directum.ru/api/v1/nick-scores/snowcraft              # {"game":"snowcraft",…,"total":0}
curl -s -o /dev/null -w '%{http_code}\n' https://game.directum.ru/metrics  # 404
curl -sI "https://game.directum.ru/?site=main&embed=1" | grep -i frame-ancestors   # 'self' https://test-www.directum.ru https://www.directum.ru
```

В браузере:

1. https://game.directum.ru/ — экран выбора режима с карточками; после Ctrl+F5 стили новые.
2. «С компьютером» — партия до конца, ввести ник, «Сохранить» — ник появился в «Рекордах».
3. «Быстрая игра» — **в двух разных браузерах** (или обычное окно и окно инкогнито; две вкладки одного браузера — один игрок): у обоих крутится индикатор со счётчиком, через несколько секунд начинается дуэль.
4. «Пригласить друга» — ссылка открывается во втором браузере, дуэль начинается.
5. Страница https://test-www.directum.ru/clients/congratulations/happy-new-year-2026 — игра встроена и работает.

Реальный IP игрока сервер в журнал не пишет, поэтому настройку прокси проверьте явно — без неё игроки массово получают «Слишком много запросов» и не могут подключиться к дуэлям:

```bash
systemctl show snowcraft -p Environment | grep -o 'GameBox__TrustedProxies__0=[^ ]*'   # 127.0.0.1 (IP машины с nginx)
grep -c 'X-Forwarded-For' /etc/nginx/sites-enabled/* /etc/nginx/conf.d/* 2>/dev/null   # в файле игры — 2
```

## 8. Откат

```bash
sudo systemctl disable --now snowcraft
# вернуть прежний файл nginx на место нового
sudo nginx -t && sudo systemctl reload nginx
sudo systemctl start <старый сервис>
```

Старая сборка и её база не менялись, поэтому откат возвращает всё как было. Новая база `snowcraft` при откате не мешает.

## 9. Обновления в дальнейшем

Новая сборка той же ветки: шаг 4 без создания пользователя и настроек (`rsync` в `/opt/snowcraft`, кроме `web.config`), затем `sudo systemctl restart snowcraft`. Миграции базы сервер применяет сам. Ссылки на стили и скрипты страницы содержат метку версии, поэтому игроки получают новую страницу без очистки кэша.
