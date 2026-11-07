#!/bin/sh
# Запуск Alertmanager: подставляет токен бота и id чата Telegram в конфигурацию.
# Без них Alertmanager работает «тихо» (алерты видны в интерфейсе, но никуда не уходят).
set -eu

CONFIG=/tmp/alertmanager.yml
TOKEN="${TELEGRAM_BOT_TOKEN:-}"
CHAT="${TELEGRAM_CHAT_ID:-}"
API="${TELEGRAM_API_URL:-https://api.telegram.org}"

if [ -n "$TOKEN" ] && [ -n "$CHAT" ]; then
  # строгая проверка формата: значения подставляются в YAML, лишние символы недопустимы
  echo "$TOKEN" | grep -Eq '^[0-9]+:[A-Za-z0-9_-]+$' || { echo "TELEGRAM_BOT_TOKEN: неверный формат (ожидается 123456:ABC…)" >&2; exit 1; }
  echo "$CHAT" | grep -Eq '^-?[0-9]+$' || { echo "TELEGRAM_CHAT_ID: ожидается число (у групп — отрицательное)" >&2; exit 1; }
  echo "$API" | grep -Eq '^https?://[A-Za-z0-9.:_-]+/?$' || { echo "TELEGRAM_API_URL: неверный адрес" >&2; exit 1; }
  sed -e "s|__TELEGRAM_BOT_TOKEN__|$TOKEN|g" \
      -e "s|__TELEGRAM_CHAT_ID__|$CHAT|g" \
      -e "s|__TELEGRAM_API_URL__|$API|g" \
      /etc/alertmanager/alertmanager.yml > "$CONFIG"
  echo "Уведомления в Telegram включены (чат $CHAT)" >&2
else
  echo "TELEGRAM_BOT_TOKEN или TELEGRAM_CHAT_ID не заданы: уведомления не отправляются" >&2
  cp /etc/alertmanager/alertmanager.silent.yml "$CONFIG"
fi

exec /bin/alertmanager --config.file="$CONFIG" --storage.path=/alertmanager "$@"
