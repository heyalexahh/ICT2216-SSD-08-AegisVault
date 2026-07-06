#!/usr/bin/env sh
set -eu

if [ -z "${AUDIT_WRITER_PASSWORD:-}" ] || [ -z "${AUDIT_READER_PASSWORD:-}" ]; then
  echo "AUDIT_WRITER_PASSWORD and AUDIT_READER_PASSWORD must be set for audit DB role bootstrap." >&2
  exit 1
fi

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'audit_writer') THEN
        CREATE ROLE audit_writer LOGIN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'audit_reader') THEN
        CREATE ROLE audit_reader LOGIN;
    END IF;
END
$$;
SQL

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  --set=audit_writer_password="$AUDIT_WRITER_PASSWORD" \
  --set=audit_reader_password="$AUDIT_READER_PASSWORD" <<'SQL'
ALTER ROLE audit_writer WITH PASSWORD :'audit_writer_password' NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOREPLICATION;
ALTER ROLE audit_reader WITH PASSWORD :'audit_reader_password' NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOREPLICATION;

REVOKE ALL ON DATABASE aegisvault_audit FROM PUBLIC;
GRANT CONNECT ON DATABASE aegisvault_audit TO audit_writer;
GRANT CONNECT ON DATABASE aegisvault_audit TO audit_reader;

REVOKE ALL ON SCHEMA audit FROM PUBLIC;
GRANT USAGE ON SCHEMA audit TO audit_writer;
GRANT USAGE ON SCHEMA audit TO audit_reader;

REVOKE ALL ON ALL TABLES IN SCHEMA audit FROM PUBLIC;
REVOKE ALL ON ALL TABLES IN SCHEMA audit FROM audit_writer;
REVOKE ALL ON ALL TABLES IN SCHEMA audit FROM audit_reader;

GRANT SELECT ON audit.audit_log TO audit_writer;
GRANT SELECT ON audit.audit_anchor TO audit_writer;
GRANT SELECT ON audit.audit_export TO audit_writer;
GRANT SELECT ON audit.audit_verification TO audit_writer;
GRANT SELECT ON audit.audit_log_reviews TO audit_writer;
GRANT INSERT ON audit.audit_log TO audit_writer;
-- FSR-6.5: anchoring links covered rows by setting only anchor_id; content columns stay immutable (SFR-7.1)
GRANT UPDATE (anchor_id) ON audit.audit_log TO audit_writer;
GRANT INSERT ON audit.audit_anchor TO audit_writer;
GRANT INSERT, UPDATE ON audit.audit_export TO audit_writer;
GRANT INSERT ON audit.audit_verification TO audit_writer;
GRANT INSERT, UPDATE ON audit.audit_log_reviews TO audit_writer;

GRANT SELECT ON ALL TABLES IN SCHEMA audit TO audit_reader;

ALTER DEFAULT PRIVILEGES FOR ROLE audit_owner IN SCHEMA audit
    GRANT SELECT ON TABLES TO audit_reader;
ALTER DEFAULT PRIVILEGES FOR ROLE audit_owner IN SCHEMA audit
    GRANT SELECT, INSERT ON TABLES TO audit_writer;
SQL
