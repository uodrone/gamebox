#!/bin/sh
# Отдельные базы и пользователи для GameBox и Identity (ТЗ 2.6, 18.2): единственная связь между ними — player_id.
set -eu
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" <<SQL
CREATE USER gamebox WITH PASSWORD '${GAMEBOX_DB_PASSWORD}';
CREATE DATABASE gamebox OWNER gamebox;
CREATE USER identity WITH PASSWORD '${IDENTITY_DB_PASSWORD}';
CREATE DATABASE identity OWNER identity;
REVOKE ALL ON DATABASE gamebox FROM PUBLIC;
REVOKE ALL ON DATABASE identity FROM PUBLIC;
SQL
