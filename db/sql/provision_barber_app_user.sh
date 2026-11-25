#!/usr/bin/env bash
set -euo pipefail

: "${MSSQL_SA_PASSWORD:?MSSQL_SA_PASSWORD must be configured}"
: "${BARBER_APP_PASSWORD:?BARBER_APP_PASSWORD must be configured}"
: "${DB_NAME:?DB_NAME must be configured}"

if [[ ! "$DB_NAME" =~ ^[A-Za-z0-9_]+$ ]]; then
    printf 'DB_NAME may contain only letters, digits, and underscores.\n' >&2
    exit 1
fi

if (( ${#BARBER_APP_PASSWORD} < 12 || ${#BARBER_APP_PASSWORD} > 128 )); then
    printf 'BARBER_APP_PASSWORD must contain between 12 and 128 characters.\n' >&2
    exit 1
fi

password_hex="$(printf '%s' "$BARBER_APP_PASSWORD" | iconv -f UTF-8 -t UTF-16LE | od -An -v -tx1 | tr -d ' \n')"
{
    printf ':setvar BarberAppPasswordHex "%s"\n' "$password_hex"
    printf ':setvar DatabaseName "%s"\n' "$DB_NAME"
    cat /scripts/provision_barber_app_user.sql
} | SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd \
    -C -S "${SQLSERVER_HOST:-db}" -U sa -d master -b
