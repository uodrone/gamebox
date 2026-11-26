# SnowCraft — отдельная версия без Docker (IIS, Linux)

Дополнение к [docs/STANDALONE.md](STANDALONE.md): та же отдельная версия SnowCraft развёртывается как обычный сайт. Docker для неё не нужен. Код тот же, меняется только упаковка.

Где это пригодится:

- **проверка на своём компьютере**: IIS на Windows, без Docker и без PostgreSQL;
- **Windows-сервер с IIS** вместо Linux с Docker;
- **Linux-сервер без Docker**: сервис systemd за nginx организации.

Основной путь для виртуальной машины по-прежнему Docker ([STANDALONE.md](STANDALONE.md)): там уже есть PostgreSQL, ежедневные копии и проверенная сборка. Вариант без Docker сложнее: PostgreSQL, его копии и обновления .NET поддерживают администраторы.

## 1. Что получается

Команда `node deploy/native/build-package.mjs` собирает папку сайта:

```
deploy/native/out/
  snowcraft/            ← папка сайта (физический путь сайта IIS или /opt/snowcraft)
    GameBox.Server.dll    сервер игр (.NET 10, нужен установленный ASP.NET Core Runtime)
    wwwroot/              страница игры, embed.js, клиент игры
    web.config            настройки для IIS (секрет сгенерирован при первой сборке)
  embed-test/           ← страница «сайта», на который встроена игра (для проверки)
```

| Ключ | По умолчанию | Что задаёт |
| --- | --- | --- |
| `--site` | `http://localhost:8090/` | Адрес игры: страница, API и WebSocket |
| `--embed` | `http://localhost:8091` | Сайт, на который встраивается игра |
| `--admin-token` | пусто | Токен скрытия ников |
| `--out` | `deploy/native/out/snowcraft` | Папка сайта |

Ключи действуют только при первой сборке. При повторной сборке в ту же папку `web.config` сохраняется вместе с настройками администратора. Пока идёт копирование, в папке лежит `app_offline.htm`: IIS на это время останавливает сайт и отпускает файлы.

Для сборки нужны Node.js 22+ и .NET SDK 10. Для запуска нужен только ASP.NET Core Runtime 10. В IIS он ставится в составе Hosting Bundle.

## 2. Проверка на своём компьютере (IIS)

1. **Компоненты IIS.** Нужны «Службы IIS», «Протокол WebSocket» (без него не работают дуэли) и «Статическое содержимое». Скрипт включит их сам с ключом `-InstallIisFeatures`. Вручную их включают в «Компонентах Windows».
2. **ASP.NET Core Hosting Bundle для .NET 10:** <https://dotnet.microsoft.com/download/dotnet/10.0>, раздел «ASP.NET Core Runtime», ссылка «Hosting Bundle». Ставится после IIS. Затем IIS перезапускают (от имени администратора):

   ```powershell
   net stop was /y; net start w3svc
   ```

3. **Сборка** (из корня репозитория):

   ```powershell
   node deploy/native/build-package.mjs
   ```

4. **Сайты IIS** (PowerShell от имени администратора, из корня репозитория):

   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy\native\iis-setup.ps1
   ```

   Скрипт делает следующее:
   - создаёт пул `SnowCraft` без .NET Framework. Пул запущен всегда: без простоя, без перезапуска по расписанию и без перекрывающегося перезапуска;
   - создаёт сайт `SnowCraft` на порту 8090;
   - создаёт сайт `SnowCraft-embed-test` на порту 8091 со страницей проверки встраивания;
   - даёт пулам права на чтение папок.

   Повторный запуск безопасен. Ключи скрипта: `-Port`, `-EmbedPort`, `-HostName`, `-SitePath`, `-NoEmbedTest`, `-InstallIisFeatures`.

5. **Проверка:**
   - <http://localhost:8091/> — страница «сайта» со встроенной игрой. Открывайте именно `localhost`: адрес `127.0.0.1` встраиванию не разрешён;
   - «Пригласить друга» — ссылку открыть во второй вкладке, обе вкладки попадут в одну дуэль;
   - сыграть с компьютером, сохранить рекорд под ником, проверить таблицу;
   - <http://localhost:8090/> — игра на собственном адресе;
   - <http://localhost:8090/health> — `Healthy`.

Без строки подключения к PostgreSQL рекорды хранятся в памяти пула и пропадают при его перезапуске. Для проверки этого достаточно. Как подключить базу, описано в разделе 4.

### Встроить локальную игру на другой сайт (например, тестовый)

Можно проверить, как игра выглядит на настоящей странице сайта, не выкладывая её на сервер. Игра при этом открывается только на этом компьютере.

1. В `deploy/native/out/snowcraft/web.config` разрешите сайту показывать игру. Добавьте строку рядом с `GameBox__EmbedSites__main__0`, указав origin сайта — схему и домен без пути, например `https://test.example.ru`:

   ```xml
   <environmentVariable name="GameBox__EmbedSites__main__1" value="https://test.example.ru" />
   ```

   IIS сам перезапустит приложение после сохранения файла. Рекорды в памяти при этом пропадут.

2. На страницу сайта вставьте код встраивания:

   ```html
   <div data-gamebox-game="snowcraft" data-gamebox-site="main"></div>
   <script src="http://localhost:8090/embed.js" defer></script>
   ```

3. Если у сайта есть Content-Security-Policy, добавьте `http://localhost:8090` в `script-src` и `frame-src`. Иначе браузер не загрузит скрипт или фрейм; ошибка видна в консоли браузера.

Страница на HTTPS может подключать `http://localhost`: браузеры считают этот адрес безопасным. Ссылка-приглашение в дуэль ведёт на страницу сайта, но открыть дуэль по ней получится только на этом же компьютере. Чтобы игру видели коллеги, она должна работать на сервере с собственным доменом и HTTPS (раздел 3 или [STANDALONE.md](STANDALONE.md)).

## 3. Сервер Windows с IIS

Последовательность та же, что в разделе 2, но:

- соберите папку с адресами боевого сайта:

  ```powershell
  node deploy/native/build-package.mjs --site https://snowcraft.example.ru/ --embed https://example.ru --admin-token <длинный случайный токен>
  ```

- скопируйте `out/snowcraft` на сервер и запустите `iis-setup.ps1 -SitePath <папка> -HostName snowcraft.example.ru -Port 80 -NoEmbedTest`;
- **HTTPS** — привязка 443 с сертификатом в диспетчере IIS. Затем замените `http` на `https` в `GameBox__Frontend__Games__snowcraft` и `GameBox__AllowedOrigins__0`, если сборка шла с другим адресом;
- второй адрес сайта (например, с `www`) — строка `GameBox__EmbedSites__main__1` в `web.config`;
- `web.config` содержит секреты. Доступ к нему — только администраторам и пулу `IIS AppPool\SnowCraft`;
- служебные адреса (`/metrics`, `/swagger`, `/openapi`, скрытие ников `/hidden`) IIS отдаёт как 404 (`denyUrlSequences` в `web.config`). Чтобы скрыть ник через этот сайт, временно уберите строку `/hidden`: токен всё равно обязателен;
- **обновление версии:** соберите папку заново в ту же папку на сервере (`--out`) или скопируйте поверх всё, кроме `web.config`. При копировании вручную положите в папку `app_offline.htm`, а после копирования удалите его;
- **журнал запуска,** если сайт отвечает 500.30 или 500.31: `stdoutLogEnabled="true"` в `web.config`, папка `logs` с правом записи для пула. Также журнал «Приложение» Windows, источник «IIS AspNetCore Module V2».

## 4. PostgreSQL без Docker

Нужен PostgreSQL 15 или новее, на этой же машине или в сети:

```sql
CREATE USER snowcraft WITH PASSWORD '…';
CREATE DATABASE snowcraft OWNER snowcraft;
```

Строка подключения:

- IIS — `ConnectionStrings__GameBox` в `web.config`;
- Linux — `snowcraft.env`.

Формат: `Host=localhost;Database=snowcraft;Username=snowcraft;Password=…`.

Таблицы сервер игр создаёт и обновляет сам при запуске (миграции EF Core).

**Копии базы.** Здесь их делает не контейнер `backup`, а планировщик:

| Система | Команда | Расписание |
| --- | --- | --- |
| Windows | `pg_dump -Fc -h localhost -U snowcraft -f D:\backups\snowcraft-%date%.dump snowcraft` | Планировщик заданий, раз в сутки. Пароль — в `%APPDATA%\postgresql\pgpass.conf` пользователя задания |
| Linux | `pg_dump -Fc snowcraft > /var/backups/snowcraft/snowcraft-$(date +%F).dump` | cron, раз в сутки, от пользователя `postgres` |

Старые копии удаляйте по возрасту, например 14 дней, как в Docker-варианте. Восстановление — `pg_restore --clean --if-exists -d snowcraft <файл>` ([STANDALONE.md](STANDALONE.md), раздел о копиях).

## 5. Linux без Docker (systemd + nginx)

1. Установите ASP.NET Core Runtime 10 (`aspnetcore-runtime-10.0` из репозитория Microsoft или дистрибутива) и PostgreSQL (раздел 4).
2. Соберите папку на любой машине (`node deploy/native/build-package.mjs`). На сервер скопируйте содержимое `out/snowcraft` в `/opt/snowcraft`, кроме `web.config`: он нужен только IIS.
3. Создайте пользователя и файл настроек:

   ```bash
   sudo useradd --system --no-create-home --shell /usr/sbin/nologin snowcraft
   sudo chown -R root:snowcraft /opt/snowcraft && sudo chmod -R o-rwx /opt/snowcraft
   sudo mkdir -p /etc/snowcraft
   sudo cp deploy/native/snowcraft.env.example /etc/snowcraft/snowcraft.env
   sudo chmod 600 /etc/snowcraft/snowcraft.env
   ```

   Затем заполните `snowcraft.env`.

4. Запустите сервис ([`deploy/native/snowcraft.service`](../deploy/native/snowcraft.service)):

   ```bash
   sudo cp deploy/native/snowcraft.service /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now snowcraft
   ```

5. **nginx** — [`deploy/nginx/snowcraft.conf`](../deploy/nginx/snowcraft.conf) без изменений. Сервер игр слушает `127.0.0.1:8080`, nginx на этой машине для него доверенный прокси.
6. Проверка: `curl -s http://127.0.0.1:8080/health`. Журнал: `journalctl -u snowcraft -f`.

## 6. Чем отличается от варианта с Docker

| | Docker ([STANDALONE.md](STANDALONE.md)) | Без Docker |
| --- | --- | --- |
| Что ставить на сервер | Docker | ASP.NET Core Runtime 10 (IIS — Hosting Bundle), PostgreSQL |
| Копии базы | контейнер `backup` | планировщик заданий или cron (раздел 4) |
| Настройки | `.env` | `web.config` (IIS) или `/etc/snowcraft/snowcraft.env` (Linux) |
| Обновление .NET | пересборка образа | обновление Runtime или Hosting Bundle на сервере |
| Проверка в CI | задача «Отдельная версия SnowCraft» | «…в IIS без Docker» (Windows, настоящий IIS, WebSocket) и «…в Linux без Docker» (systemd, PostgreSQL, nginx — ровно по разделам 4–5) |
