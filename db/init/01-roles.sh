#!/bin/sh
# PostgreSQL también puede cargar este archivo dentro del shell de inicialización.
: "${FINGENIUS_MIGRADOR_PASSWORD:?}" "${FINGENIUS_APP_PASSWORD:?}" "${FINGENIUS_TRABAJOS_PASSWORD:?}"
if [ "$FINGENIUS_TRABAJOS_PASSWORD" = "${POSTGRES_PASSWORD:-}" ] ||
   [ "$FINGENIUS_TRABAJOS_PASSWORD" = "$FINGENIUS_APP_PASSWORD" ] ||
   [ "$FINGENIUS_TRABAJOS_PASSWORD" = "$FINGENIUS_MIGRADOR_PASSWORD" ] ||
   [ "$FINGENIUS_MIGRADOR_PASSWORD" = "$FINGENIUS_APP_PASSWORD" ] ||
   [ "$FINGENIUS_MIGRADOR_PASSWORD" = "${POSTGRES_PASSWORD:-}" ] ||
   [ "$FINGENIUS_APP_PASSWORD" = "${POSTGRES_PASSWORD:-}" ]; then
    echo 'Asigna contraseñas distintas a los cuatro roles.' >&2
    exit 1
fi

# Aplica estas opciones al abrir la sesión, antes de que PostgreSQL muestree la transacción.
# Solo un superusuario puede cambiarlas. En Azure no lo hay y el servidor no registra sentencias por defecto.
superusuario=$(psql -X -tA --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
    -c 'SELECT rolsuper FROM pg_roles WHERE rolname = current_user') || exit 1
if [ "$superusuario" = t ]; then
    PGOPTIONS="${PGOPTIONS:-} -c log_statement=none -c log_min_error_statement=panic
        -c log_min_duration_statement=-1 -c log_min_duration_sample=-1 -c log_transaction_sample_rate=0"
    export PGOPTIONS
fi
psql -X --single-transaction -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -f - <<'SQL'
\getenv migrador_password FINGENIUS_MIGRADOR_PASSWORD
\getenv app_password FINGENIUS_APP_PASSWORD
\getenv trabajos_password FINGENIUS_TRABAJOS_PASSWORD
SELECT NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'fingenius_migrador') AS crear \gset
\if :crear
CREATE ROLE fingenius_migrador LOGIN PASSWORD :'migrador_password';
\endif
SELECT NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'fingenius_app') AS crear \gset
\if :crear
CREATE ROLE fingenius_app LOGIN PASSWORD :'app_password';
\endif
SELECT NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'fingenius_trabajos') AS crear \gset
\if :crear
CREATE ROLE fingenius_trabajos LOGIN PASSWORD :'trabajos_password';
\endif
-- Un administrador que no es superusuario debe pertenecer a los roles para asignarles esquemas.
GRANT fingenius_migrador, fingenius_trabajos TO CURRENT_USER;
SELECT current_database() AS base \gset
REVOKE CREATE, TEMPORARY ON DATABASE :"base" FROM PUBLIC;
ALTER SCHEMA public OWNER TO fingenius_migrador;
REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO fingenius_app;
CREATE SCHEMA IF NOT EXISTS hangfire AUTHORIZATION fingenius_trabajos;
REVOKE ALL ON SCHEMA hangfire FROM PUBLIC;
REVOKE fingenius_migrador, fingenius_trabajos FROM CURRENT_USER;
SQL
