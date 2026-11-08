#!/bin/sh
# Резервные копии PostgreSQL: pg_dump баз gamebox и identity в формате custom (-Fc) раз в сутки, с ротацией.
# Выполняется в контейнере postgres:15-alpine (тот же pg_dump, что и сервер).
#
#   без аргументов — ждать BACKUP_HOUR_UTC и делать копию каждые сутки (режим сервиса);
#   once           — сделать копию сейчас и выйти:  docker compose run --rm backup once
#
# Переменные: PGHOST, PGUSER, PGPASSWORD (подключение), BACKUP_DATABASES (по умолчанию "gamebox identity"),
#             BACKUP_HOUR_UTC (0–23, по умолчанию 0 — это 03:00 по Москве), BACKUP_KEEP_DAYS (по умолчанию 14).
# Файлы: /backups/<база>-<UTC-время>.dump. Незаконченная копия пишется в .part и не попадает в ротацию.
set -eu

DATABASES="${BACKUP_DATABASES:-gamebox identity}"
HOUR="${BACKUP_HOUR_UTC:-0}"
KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
DIR=/backups

log() {
  echo "$(date -u '+%Y-%m-%dT%H:%M:%SZ') backup: $*"
}

backup_once() {
  stamp=$(date -u '+%Y-%m-%dT%H%M%SZ')
  failed=0
  for db in $DATABASES; do
    target="$DIR/$db-$stamp.dump"
    if pg_dump --format=custom --dbname="$db" --file="$target.part"; then
      mv "$target.part" "$target"
      log "$db → $(basename "$target") ($(du -h "$target" | cut -f1))"
    else
      rm -f "$target.part"
      log "ОШИБКА: не удалось сохранить $db"
      failed=1
    fi
  done
  # ротация: только законченные копии старше KEEP_DAYS суток
  find "$DIR" -maxdepth 1 -name '*.dump' -type f -mtime +"$KEEP_DAYS" -print -delete | while read -r old; do
    log "удалена старая копия $(basename "$old")"
  done
  return "$failed"
}

seconds_until_next_run() {
  # ведущие нули убираются, иначе sh прочтёт 08 и 09 как восьмеричные числа
  set -- $(date -u '+%H %M %S')
  now=$(( ${1#0} * 3600 + ${2#0} * 60 + ${3#0} ))
  wait=$(( (HOUR * 3600 - now + 86400) % 86400 ))
  [ "$wait" -eq 0 ] && wait=86400
  echo "$wait"
}

mkdir -p "$DIR"

until pg_isready --quiet; do
  log "жду PostgreSQL ($PGHOST)…"
  sleep 5
done

if [ "${1:-}" = "once" ]; then
  backup_once
  exit $?
fi

log "копии баз ($DATABASES) ежедневно в $HOUR:00 UTC, храню $KEEP_DAYS сут."
while true; do
  wait=$(seconds_until_next_run)
  log "следующая копия через $(( wait / 3600 )) ч $(( wait % 3600 / 60 )) мин"
  sleep "$wait"
  backup_once || true
done
