# Развёртывание на домашнем сервере

Вся платформа на одной физической машине со статическим IP: Caddy с сертификатами Let's Encrypt, статика, сервер игр, Identity, PostgreSQL с ежедневными копиями, Prometheus, Alertmanager и Grafana. Раскладка — [`deploy/home`](../deploy/home/compose.yml). VPS и туннель не нужны; если позже понадобится скрыть домашний IP или защититься от DDoS, перед сервером можно поставить VPS из раскладок `deploy/vps` + `deploy/internal`.

```
игрок ──HTTPS/WSS──▶ роутер :80 :443 ──▶ сервер: proxy (Caddy) ─┬─▶ frontend   (платформа, страница игры)
                                                                 ├─▶ gamebox    (API, WebSocket)
                                                                 └─▶ identity   (вход, аккаунт)
                                         внутри сети Docker: postgres ◀─ backup, prometheus ─▶ alertmanager ─▶ Telegram, grafana
```

## 1. Что понадобится

| Что | Требования |
| --- | --- |
| Сервер | 64-битный x86 или ARM, от 4 ГБ памяти, SSD от 20 ГБ. Включён круглосуточно, подключён кабелем, а не по Wi-Fi |
| ИБП | Для сервера и роутера: внезапное отключение питания — главный риск для базы |
| ОС | Linux, например Ubuntu Server 24.04 LTS, с [Docker Engine и плагином compose](https://docs.docker.com/engine/install/) |
| Интернет | Белый статический IPv4; входящие 80 и 443 не блокируются провайдером; договор разрешает держать сервер |
| Домен | Любой регистратор с удобным редактором DNS |
| Почта | SMTP почтового сервиса для домена (Яндекс 360, Mail.ru для бизнеса, сервис рассылок). Свой почтовый сервер дома не поднимайте: письма с домашних IP попадают в спам |

Трафик игры маленький: кадр состояния дуэли — около 118 байт, десятки одновременных матчей укладываются в несколько Мбит/с исходящей скорости.

## 2. Провайдер

Уточните у провайдера:

- IP действительно белый и статический (не за NAT провайдера). Проверка: адрес в интерфейсе роутера (WAN) совпадает с тем, что показывает `curl -4 ifconfig.me`;
- входящие TCP 80 и 443 открыты. Если 80 закрыт, Caddy получит сертификаты через 443 (TLS-ALPN), но редиректа с `http://` не будет;
- держать сервер по договору разрешено.

## 3. DNS

У регистратора создайте A-записи на статический IP (домены — пример, свои впишете в `.env`):

| Имя | Назначение |
| --- | --- |
| `games.example.ru` | платформа: каталог, `embed.js` |
| `snowcraft.games.example.ru` | страница игры SnowCraft |
| `api.games.example.ru` | API и WebSocket сервера игр |
| `id.games.example.ru` | Identity: вход, регистрация, аккаунт |

Проще — запись на сам домен и wildcard `*.games.example.ru`: новые игры добавятся без правок DNS. Для почты добавьте записи SPF, DKIM и DMARC по инструкции почтового сервиса.

Проверка: `dig +short api.games.example.ru` возвращает ваш IP.

## 4. Роутер

1. Закрепите за сервером постоянный адрес в домашней сети (резервирование DHCP), например `192.168.1.10`.
2. Пробросьте на него TCP **80** и **443**. Больше ничего не пробрасывайте: ни SSH, ни Grafana, ни PostgreSQL.
3. Откройте домен с телефона через мобильный интернет — так проверяется доступ снаружи. Если изнутри дома домен не открывается, а снаружи открывается, роутер не умеет NAT loopback: включите его в настройках или добавьте домены в локальный DNS роутера с адресом `192.168.1.10`.

## 5. Сервер

```bash
sudo apt update && sudo apt full-upgrade -y
# SSH только по ключу: в /etc/ssh/sshd_config  PasswordAuthentication no
sudo systemctl enable --now unattended-upgrades
git clone https://github.com/uodrone/gamebox.git /srv/gamebox
cd /srv/gamebox/deploy/home
```

Docker публикует порты в обход `ufw`, поэтому наружу открыто ровно то, что опубликовано в compose: 80 и 443. Мониторинг слушает только `MONITORING_BIND` (по умолчанию `127.0.0.1`).

## 6. Настройка

```bash
cp env-template.txt .env
chmod 600 .env
nano .env
```

Заполните домены, `ACME_EMAIL`, пароли и SMTP. Пароли и секрет — случайные строки:

```bash
openssl rand -hex 32
```

Ключи подписи и шифрования токенов Identity. Контейнер Identity работает от пользователя с UID 1654, ключи должны быть доступны ему на чтение:

```bash
mkdir -p secrets
openssl genrsa -out secrets/signing.pem 3072
openssl genrsa -out secrets/encryption.pem 3072
sudo chown 1654 secrets/*.pem && sudo chmod 400 secrets/*.pem
```

Ключи и `.env` скопируйте в надёжное место вне сервера (менеджер паролей): без `signing.pem` все выданные токены станут недействительными, без паролей не открыть копии баз.

Уведомления о сбоях в Telegram — `TELEGRAM_BOT_TOKEN` и `TELEGRAM_CHAT_ID`, как получить — в README, раздел «Уведомления в Telegram».

## 7. Запуск

```bash
docker compose up -d --build
docker compose ps        # все сервисы running, gamebox и identity — healthy
docker compose logs -f proxy   # строки «certificate obtained successfully» по каждому домену
```

Первый запуск собирает образы (несколько минут) и создаёт базы; миграции применяются при старте сервисов.

## 8. Проверка

1. `https://games.example.ru` — каталог, замок сертификата в адресной строке.
2. Открыть SnowCraft, сыграть с ботом, создать комнату и войти в неё со второго устройства через мобильный интернет.
3. Зарегистрироваться: письмо подтверждения должно прийти во «Входящие», а не в спам.
4. Дуэль с машины разработчика (Node.js 22+):

   ```bash
   node tools/smoke/duel-smoke.mjs https://api.games.example.ru
   ```

5. Метрики снаружи закрыты: `curl -s -o /dev/null -w '%{http_code}' https://api.games.example.ru/metrics` — `404`.
6. Grafana: с сервера `http://127.0.0.1:3000`, с ноутбука — `ssh -L 3000:127.0.0.1:3000 сервер` и тот же адрес. Панели «GameBox — обзор» показывают данные.
7. Тестовый алерт в Telegram:

   ```bash
   docker compose exec alertmanager amtool alert add TestAlert severity=warning --annotation=summary="Проверка" --alertmanager.url=http://localhost:9093
   ```

## 9. Резервные копии

Контейнер `backup` каждый день в `BACKUP_HOUR_UTC` (по умолчанию 03:00 МСК) сохраняет базы `gamebox` и `identity` в `BACKUP_DIR` (`./backups`) и удаляет копии старше `BACKUP_KEEP_DAYS` суток.

```bash
docker compose logs backup            # когда следующая копия и что сохранено
docker compose run --rm backup once   # копия прямо сейчас (например, перед обновлением)
ls -lh backups
```

**Копии на том же диске не защищают от его поломки, пожара или кражи.** Настройте вывоз за пределы дома, например [rclone](https://rclone.org/) в облачное хранилище. Копии содержат персональные данные (адреса почты, хеши паролей), поэтому храните их зашифрованными — удалённый диск rclone типа `crypt`:

```bash
sudo apt install rclone
rclone config            # облако (например yandex) и поверх него crypt с именем backup-crypt
crontab -e
# 30 1 * * *  rclone copy /srv/gamebox/deploy/home/backups backup-crypt:gamebox --max-age 48h
```

Раз в несколько месяцев проверяйте восстановление на другой машине — непроверенная копия не считается копией.

### Восстановление

```bash
docker compose stop gamebox identity
docker compose exec -T postgres pg_restore -U postgres -d gamebox --clean --if-exists < backups/gamebox-ДАТА.dump
docker compose exec -T postgres pg_restore -U postgres -d identity --clean --if-exists < backups/identity-ДАТА.dump
docker compose start gamebox identity
```

На новой машине: шаги 5–6 с теми же `.env` и ключами, `docker compose up -d postgres`, затем команды выше и `docker compose up -d`.

## 10. Обновление

```bash
cd /srv/gamebox
docker compose -f deploy/home/compose.yml run --rm backup once
git pull
cd deploy/home && docker compose up -d --build
docker image prune -f
```

Во время пересборки сервер игр перезапускается: идущие матчи прервутся, поэтому обновляйтесь, когда игроков мало (Grafana, панель комнат).

## Что важно помнить

- Домашний IP открыт: всё, что направлено на домен, приходит к вам домой. От серьёзной DDoS-атаки дома защиты нет — в этом случае ставится VPS-щит (`deploy/vps` + `deploy/internal`), домены переводятся на его IP.
- Том `caddy_data` хранит сертификаты: `docker compose down -v` удалит их вместе с базой. Останавливайте без `-v`.
- Если подсеть `172.29.0.0/24` занята в вашей сети, поменяйте её в `compose.yml` вместе с адресом прокси (`172.29.0.10`) в `TrustedProxies` обоих сервисов.
