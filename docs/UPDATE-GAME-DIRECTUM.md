# Как обновить «Снежную битву» на game.directum.ru

Сейчас на https://game.directum.ru/ крутится сборка от 7 декабря — та, где в заголовке вкладки ещё «SnowCraft». Её нужно заменить на версию из ветки `release/snowballs-only` (https://github.com/uodrone/gamebox).

Сама игра при переключении будет недоступна меньше минуты. Старую версию по дороге не трогаем, так что если что-то пойдёт не так, откатиться можно за пару команд (раздел 8).

Если нужно больше подробностей про вариант без Docker, они в [STANDALONE-NATIVE.md](STANDALONE-NATIVE.md), разделы 4 и 5. Здесь — только то, что касается именно этого сервера.

## 1. Почему просто скопировать файлы не получится

Новая версия устроена немного иначе, и пять вещей придётся настроить:

- **Секрет подписи.** В старой сборке он был зашит прямо в код. Теперь его нужно задать в настройках, иначе сервер просто не запустится.
- **Адрес прокси.** Раньше игрок определялся по IP, и все коллеги из одного офиса для игры были одним человеком — отсюда и не работала быстрая игра. Теперь у каждого браузера свой гость, а IP нужен только для защиты от флуда. Но если не сказать серверу, что перед ним стоит nginx, он решит, что все игроки — это один IP самого nginx, и на всех разом будет 16 соединений и 30 входов в минуту. Игра встанет при первом же наплыве.
- **Рекорды.** Раньше были выключены, теперь работают, и им нужна база PostgreSQL.
- **База.** Старую базу новая версия не поймёт, поэтому заводим новую пустую. Терять там нечего: рекорды не сохранялись.
- **nginx.** Сейчас он сам отдаёт страницу, а на сервер шлёт только запросы API. Теперь всё, включая страницу, отдаёт сервер игры, а nginx только передаёт запросы. Конфиг надо заменить.

## 2. Сначала проверим сервер

```bash
lsb_release -ds          # нужна Ubuntu 22.04 или 24.04 — на 20.04 .NET 10 не работает
nginx -v                 # сейчас там 1.18, это учтём в разделе 5
dotnet --list-runtimes   # нужен Microsoft.AspNetCore.App 10.0.x, лучше 10.0.16 или новее
psql --version           # PostgreSQL 15 или новее
```

Если .NET 10 нет или он старше 10.0.16, поставьте `aspnetcore-runtime-10.0` через `apt` — в новых версиях закрыты уязвимости.

И заодно запишите, где сейчас лежит старая сборка и как она запущена — это пригодится для отката:

```bash
systemctl list-units | grep -i -E "snow|game"
ls /etc/nginx/sites-enabled /etc/nginx/conf.d
```

## 3. Заводим базу

Новая пустая база, таблицы сервер создаст сам при первом запуске:

```bash
sudo -u postgres psql -c "CREATE USER snowcraft WITH PASSWORD '<пароль>';"
sudo -u postgres psql -c "CREATE DATABASE snowcraft OWNER snowcraft;"
```

Старую базу, если она есть, пока не удаляйте — пусть лежит до тех пор, пока не убедимся, что новая версия работает. И не подключайте к ней новую версию: она там не стартует.

Про ежедневные копии базы через cron — в [STANDALONE-NATIVE.md](STANDALONE-NATIVE.md), раздел 4.

## 4. Собираем и ставим

**Сборка.** Делается на любой машине, где есть Node.js 24, .NET SDK 10 и git — сам сервер для этого не нужен:

```bash
git clone -b release/snowballs-only https://github.com/uodrone/gamebox.git
cd gamebox
node deploy/native/build-package.mjs --out ./out/snowcraft --site https://game.directum.ru/ --embed https://test-www.directum.ru
```

Получится папка `out/snowcraft` с сервером и страницей игры (она в `wwwroot`). Файл `web.config` в ней нужен только для Windows, на Linux его не копируем.

**Установка.** Кладём в отдельную папку, чтобы не задеть старую сборку:

```bash
sudo mkdir -p /opt/snowcraft
sudo rsync -a --delete --exclude web.config ./out/snowcraft/ /opt/snowcraft/   # или через scp
sudo useradd --system --no-create-home --shell /usr/sbin/nologin snowcraft     # если такого пользователя ещё нет
sudo chown -R root:snowcraft /opt/snowcraft && sudo chmod -R o-rwx /opt/snowcraft
```

**Настройки.** Лежат в `/etc/snowcraft/snowcraft.env`, в нём будут пароли, поэтому права только у root:

```bash
sudo mkdir -p /etc/snowcraft
sudo cp deploy/native/snowcraft.env.example /etc/snowcraft/snowcraft.env
sudo chmod 600 /etc/snowcraft/snowcraft.env
```

Внутри должно получиться примерно так:

```ini
# секрет: openssl rand -base64 36 (не короче 32 символов), больше нигде его не храним
GameBox__TokenSecret=<секрет>
GameBox__Frontend__Games__snowcraft=https://game.directum.ru/
GameBox__AllowedOrigins__0=https://game.directum.ru
# сайты, на которые встраивается игра; main — тот же ключ, что в data-gamebox-site на странице сайта
GameBox__EmbedSites__main__0=https://test-www.directum.ru
GameBox__EmbedSites__main__1=https://www.directum.ru
ConnectionStrings__GameBox=Host=localhost;Database=snowcraft;Username=snowcraft;Password=<пароль из раздела 3>
# токен, чтобы прятать неприличные ники (openssl rand -hex 32); оставите пустым — прятать будет нельзя
GameBox__NickScores__AdminToken=<токен>
GameBox__Season=s1
Observability__MetricsEnabled=true
```

Остальное уже прописано в `deploy/native/snowcraft.service`: сервер слушает `127.0.0.1:8080`, рекорды включены, а nginx на этой же машине считается доверенным прокси (`GameBox__TrustedProxies__0=127.0.0.1`). Если nginx стоит на другой машине, поменяйте там `127.0.0.1` на её IP.

**Сервис:**

```bash
sudo cp deploy/native/snowcraft.service /etc/systemd/system/
sudo systemctl daemon-reload
```

Запускать пока не нужно: если старая сборка тоже сидит на порту 8080, они подерутся. Запустим в разделе 6.

## 5. nginx

Берём за основу `deploy/nginx/snowcraft.conf` и правим три вещи:

1. `snowcraft.example.ru` меняем на `game.directum.ru` — в обоих `server_name` и в путях к сертификату.
2. Пути `ssl_certificate` и `ssl_certificate_key` ставим те же, что сейчас у game.directum.ru.
3. На сервере nginx 1.18, а он не знает директиву `http2 on;` — она появилась только в 1.25. Поэтому вместо

   ```nginx
   listen 443 ssl;
   http2 on;
   ```

   пишем

   ```nginx
   listen 443 ssl http2;
   ```

   и то же самое для строки `listen [::]:443 ssl;`.

Новый файл заменяет текущий блок `server` для game.directum.ru. Старый не удаляйте, а переложите куда-нибудь вне `sites-enabled` и `conf.d` — он понадобится для отката. Включёнными одновременно оба быть не могут: у них один и тот же `server_name`.

В этом конфиге уже закрыты снаружи служебные адреса (`/metrics`, `/swagger`, `/openapi`, скрытие ников), настроен WebSocket для дуэлей с долгими таймаутами, и серверу передаётся настоящий IP игрока.

## 6. Переключаемся

```bash
sudo nginx -t                                   # проверить, что nginx принимает новый конфиг
sudo systemctl stop <старый сервис>             # если он занимает 127.0.0.1:8080
sudo systemctl enable --now snowcraft
curl -s http://127.0.0.1:8080/health            # должно ответить Healthy
journalctl -u snowcraft -n 50 --no-pager        # «Применена миграция …» и никаких ошибок
sudo systemctl reload nginx
```

Игра недоступна только между остановкой старого сервиса и перезагрузкой nginx — обычно это меньше минуты.

## 7. Проверяем, что всё работает

С любого компьютера:

```bash
curl -s https://game.directum.ru/ | grep -o '<title>[^<]*'                       # <title>Снежная битва
curl -s https://game.directum.ru/config.json                                     # JSON с адресом игры
curl -s https://game.directum.ru/api/v1/nick-scores/snowcraft                    # {"game":"snowcraft",…,"total":0}
curl -s -o /dev/null -w '%{http_code}\n' https://game.directum.ru/metrics        # 404 — так и должно быть
curl -sI "https://game.directum.ru/?site=main&embed=1" | grep -i frame-ancestors  # 'self' https://test-www.directum.ru https://www.directum.ru
```

И руками в браузере:

1. Открыть https://game.directum.ru/ — должен быть экран выбора режима с карточками. Если вид старый, нажмите Ctrl+F5.
2. «С компьютером» — доиграть партию, ввести ник, нажать «Сохранить». Ник должен появиться в «Рекордах».
3. «Быстрая игра» — запустить **в двух разных браузерах** (или в обычном окне и в инкогнито). Две вкладки одного браузера — это один и тот же игрок, он сам с собой не встретится. У обоих должен крутиться индикатор со счётчиком, а через несколько секунд начаться дуэль.
4. «Пригласить друга» — открыть ссылку во втором браузере, дуэль должна начаться.
5. На странице https://test-www.directum.ru/clients/congratulations/happy-new-year-2026 игра встроена и работает.

Отдельно стоит проверить прокси. Сервер не пишет IP игроков в журнал, поэтому по логам ошибку не увидеть — а без этой настройки игроки начнут получать «Слишком много запросов» и не смогут попасть в дуэли:

```bash
systemctl show snowcraft -p Environment | grep -o 'GameBox__TrustedProxies__0=[^ ]*'   # 127.0.0.1 или IP машины с nginx
grep -c 'X-Forwarded-For' /etc/nginx/sites-enabled/* /etc/nginx/conf.d/* 2>/dev/null   # в файле игры должно быть 2
```

## 8. Если что-то пошло не так

```bash
sudo systemctl disable --now snowcraft
# вернуть на место старый файл nginx
sudo nginx -t && sudo systemctl reload nginx
sudo systemctl start <старый сервис>
```

Старая сборка и её база всё это время лежали нетронутыми, так что после этого всё будет как раньше. Новая база `snowcraft` при этом никому не мешает — её можно удалить потом или оставить для следующей попытки.

## 9. Как обновлять дальше

Когда в ветке появится что-то новое: собрать заново (раздел 4), залить через `rsync` в `/opt/snowcraft` — пользователя и настройки заново создавать не нужно — и выполнить `sudo systemctl restart snowcraft`. Изменения в базе сервер применит сам. Чистить кэш игрокам тоже не придётся: у файлов страницы в ссылках стоит метка версии, и браузер сам подтянет новые.
