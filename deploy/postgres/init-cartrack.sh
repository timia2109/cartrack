#!/bin/sh
set -eu

: "${CARTRACK_DB_PASSWORD:?The application database password is required.}"

psql --no-psqlrc --set ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
\getenv app_password CARTRACK_DB_PASSWORD
\getenv app_db POSTGRES_DB

CREATE ROLE cartrack LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'app_password';
GRANT CONNECT, TEMPORARY ON DATABASE :"app_db" TO cartrack;
GRANT USAGE, CREATE ON SCHEMA public TO cartrack;
SQL
