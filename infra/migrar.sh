#!/bin/sh
# Requiere PGHOST, PGSSLMODE, POSTGRES_USER, POSTGRES_PASSWORD, POSTGRES_DB y las contraseñas de los roles.
set -eu
PGPASSWORD="$POSTGRES_PASSWORD" sh /migracion/01-roles.sh
PGPASSWORD="$FINGENIUS_MIGRADOR_PASSWORD" psql -X -q -v ON_ERROR_STOP=1 \
    --username fingenius_migrador --dbname "$POSTGRES_DB" -f /migracion/migraciones.sql
echo 'Migraciones aplicadas.'
