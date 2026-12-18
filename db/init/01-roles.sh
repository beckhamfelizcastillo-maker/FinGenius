#!/bin/sh
# PostgreSQL también puede cargar este archivo dentro del shell de inicialización.
: "${FINGENIUS_MIGRADOR_PASSWORD:?}" "${FINGENIUS_APP_PASSWORD:?}"
if [ "$FINGENIUS_MIGRADOR_PASSWORD" = "$FINGENIUS_APP_PASSWORD" ] ||
   [ "$FINGENIUS_MIGRADOR_PASSWORD" = "${POSTGRES_PASSWORD:-}" ] ||
   [ "$FINGENIUS_APP_PASSWORD" = "${POSTGRES_PASSWORD:-}" ]; then
    echo 'Asigna contraseñas distintas al inicializador, al migrador y a la aplicación.' >&2
    exit 1
fi

# Aplica estas opciones al abrir la sesión, antes de que PostgreSQL muestree la transacción.
PGOPTIONS="${PGOPTIONS:-} -c log_statement=none -c log_min_error_statement=panic
    -c log_min_duration_statement=-1 -c log_min_duration_sample=-1 -c log_transaction_sample_rate=0" \
psql -X --single-transaction -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -f - <<'SQL'
\getenv migrador_password FINGENIUS_MIGRADOR_PASSWORD
\getenv app_password FINGENIUS_APP_PASSWORD
CREATE ROLE fingenius_migrador LOGIN PASSWORD :'migrador_password';
CREATE ROLE fingenius_app LOGIN PASSWORD :'app_password';
SELECT current_database() AS base \gset
REVOKE CREATE, TEMPORARY ON DATABASE :"base" FROM PUBLIC;
ALTER SCHEMA public OWNER TO fingenius_migrador;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO fingenius_app;
SQL
