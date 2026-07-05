-- Deterministic development/demo seed data for the audit database.
-- This file intentionally generates a clean hash-linked audit chain for local
-- development. It uses the same canonical field order as AuditCanonicalizationService.
-- Verification must never repair or mutate audit.audit_log; only this dev seed writes rows.

CREATE EXTENSION IF NOT EXISTS pgcrypto;

CREATE OR REPLACE FUNCTION pg_temp.seed_norm(value text)
RETURNS text
LANGUAGE sql
IMMUTABLE
AS $$ SELECT COALESCE(NULLIF(btrim(value), ''), '<NULL>') $$;

CREATE OR REPLACE FUNCTION pg_temp.seed_ts(value timestamptz)
RETURNS text
LANGUAGE sql
IMMUTABLE
AS $$ SELECT to_char(value AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS"Z"') $$;

CREATE OR REPLACE FUNCTION pg_temp.seed_sha256(value text)
RETURNS char(64)
LANGUAGE sql
IMMUTABLE
AS $$ SELECT encode(digest(convert_to(value, 'UTF8'), 'sha256'), 'hex')::char(64) $$;

CREATE OR REPLACE FUNCTION pg_temp.seed_signature(entry_hash text, signing_key_id text)
RETURNS bytea
LANGUAGE sql
IMMUTABLE
AS $$ SELECT digest(convert_to(entry_hash || '|' || signing_key_id || '|AegisVault development audit seed signature v1', 'UTF8'), 'sha512') $$;

CREATE OR REPLACE FUNCTION pg_temp.seed_entry_payload(
  sequence_no bigint,
  actor_id uuid,
  actor_role text,
  event_type audit.event_type,
  severity audit.severity,
  target_type audit.target_type,
  target_id uuid,
  event_summary text,
  payload_hash text,
  source_ip_hash text,
  user_agent_hash text,
  created_at timestamptz,
  previous_hash text
)
RETURNS text
LANGUAGE sql
IMMUTABLE
AS $$
  SELECT array_to_string(ARRAY[
    'AEGIS-AUDIT-V1',
    sequence_no::text,
    lower(actor_id::text),
    pg_temp.seed_norm(actor_role),
    pg_temp.seed_norm(event_type::text),
    pg_temp.seed_norm(severity::text),
    pg_temp.seed_norm(target_type::text),
    COALESCE(lower(target_id::text), '<NULL>'),
    pg_temp.seed_norm(event_summary),
    pg_temp.seed_norm(payload_hash),
    pg_temp.seed_norm(source_ip_hash),
    pg_temp.seed_norm(user_agent_hash),
    pg_temp.seed_ts(created_at),
    pg_temp.seed_norm(previous_hash)
  ], '|')
$$;

CREATE OR REPLACE FUNCTION pg_temp.seed_entry_hash(
  sequence_no bigint,
  actor_id uuid,
  actor_role text,
  event_type audit.event_type,
  severity audit.severity,
  target_type audit.target_type,
  target_id uuid,
  event_summary text,
  payload_hash text,
  source_ip_hash text,
  user_agent_hash text,
  created_at timestamptz,
  previous_hash text
)
RETURNS char(64)
LANGUAGE sql
IMMUTABLE
AS $$
  SELECT pg_temp.seed_sha256(pg_temp.seed_entry_payload(
    sequence_no,
    actor_id,
    actor_role,
    event_type,
    severity,
    target_type,
    target_id,
    event_summary,
    payload_hash,
    source_ip_hash,
    user_agent_hash,
    created_at,
    previous_hash
  ))
$$;

CREATE OR REPLACE FUNCTION pg_temp.seed_anchor_hash(
  anchor_height bigint,
  first_sequence_no bigint,
  last_sequence_no bigint,
  audit_tip_hash text,
  anchor_root_hash text,
  prev_anchor_hash text,
  pow_nonce bigint,
  difficulty_bits int
)
RETURNS char(64)
LANGUAGE sql
IMMUTABLE
AS $$
  SELECT pg_temp.seed_sha256(array_to_string(ARRAY[
    'AEGIS-AUDIT-V1',
    anchor_height::text,
    first_sequence_no::text,
    last_sequence_no::text,
    pg_temp.seed_norm(audit_tip_hash),
    pg_temp.seed_norm(anchor_root_hash),
    pg_temp.seed_norm(prev_anchor_hash),
    COALESCE(pow_nonce::text, '<NULL>'),
    COALESCE(difficulty_bits::text, '<NULL>')
  ], '|'))
$$;

CREATE TEMP TABLE seed_audit_rows AS
WITH RECURSIVE generated AS (
  SELECT
    sequence_no,
    ((sequence_no - 900) % 40) + 1 AS actor_no
  FROM generate_series(900, 1056) AS sequence_no
),
base_rows AS (
  SELECT
    CASE
      WHEN sequence_no >= 1047 THEN ('90000000-0000-0000-0000-' || lpad(to_hex(sequence_no), 12, '0'))::uuid
      ELSE ('91000000-0000-0000-0000-' || lpad(to_hex(sequence_no), 12, '0'))::uuid
    END AS audit_log_id,
    sequence_no::bigint,
    CASE
      WHEN sequence_no >= 1047 THEN
        CASE sequence_no
          WHEN 1048 THEN '22222222-2222-2222-2222-222222222222'::uuid
          WHEN 1051 THEN '33333333-3333-3333-3333-333333333333'::uuid
          WHEN 1052 THEN '22222222-2222-2222-2222-222222222222'::uuid
          WHEN 1056 THEN '44444444-4444-4444-4444-444444444444'::uuid
          ELSE '11111111-1111-1111-1111-111111111111'::uuid
        END
      ELSE ('60000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid
    END AS actor_id,
    CASE
      WHEN sequence_no >= 1047 THEN
        CASE WHEN sequence_no IN (1048, 1052) THEN 'ADMINISTRATOR' WHEN sequence_no = 1051 THEN 'AUDITOR' ELSE 'USER' END
      WHEN actor_no IN (7, 21, 35) THEN 'AUDITOR'
      WHEN actor_no IN (5, 20, 30) THEN 'ADMINISTRATOR'
      ELSE 'USER'
    END AS actor_role,
    CASE
      WHEN sequence_no = 1047 THEN 'Transaction risk evaluation completed for imported transaction.'
      WHEN sequence_no = 1048 THEN 'Administrator unlocked a locked user account.'
      WHEN sequence_no = 1049 THEN 'Wallet ownership verification completed.'
      WHEN sequence_no = 1050 THEN 'Failed login attempt recorded.'
      WHEN sequence_no = 1051 THEN 'Auditor viewed audit log details.'
      WHEN sequence_no = 1052 THEN 'System risk parameter updated.'
      WHEN sequence_no = 1053 THEN 'Successful user login.'
      WHEN sequence_no = 1054 THEN 'High-risk transaction reauthentication completed.'
      WHEN sequence_no = 1055 THEN 'High-risk transaction submitted and awaiting approval.'
      WHEN sequence_no = 1056 THEN 'Account lockout triggered after repeated failed login attempts.'
      WHEN sequence_no % 13 = 0 THEN 'Seed account lockout after repeated failed login attempts.'
      WHEN sequence_no % 11 = 0 THEN 'Seed high-risk transaction was flagged for review.'
      WHEN sequence_no % 7 = 0 THEN 'Seed risk evaluation completed.'
      WHEN sequence_no % 5 = 0 THEN 'Seed audit export activity recorded.'
      WHEN sequence_no % 3 = 0 THEN 'Seed wallet verification event recorded.'
      ELSE 'Seed successful login recorded.'
    END AS event_description,
    CASE
      WHEN sequence_no = 1047 THEN 'RISK_EVALUATION_COMPLETED'::audit.event_type
      WHEN sequence_no = 1048 THEN 'ACCOUNT_RECOVERY'::audit.event_type
      WHEN sequence_no = 1049 THEN 'WALLET_VERIFIED'::audit.event_type
      WHEN sequence_no = 1050 THEN 'LOGIN_FAILURE'::audit.event_type
      WHEN sequence_no = 1051 THEN 'AUDIT_LOG_VIEWED'::audit.event_type
      WHEN sequence_no = 1052 THEN 'RISK_PARAMETER_UPDATED'::audit.event_type
      WHEN sequence_no = 1053 THEN 'LOGIN_SUCCESS'::audit.event_type
      WHEN sequence_no = 1054 THEN 'TRANSACTION_APPROVAL_ATTEMPTED'::audit.event_type
      WHEN sequence_no = 1055 THEN 'HIGH_RISK_TRANSACTION'::audit.event_type
      WHEN sequence_no = 1056 THEN 'ACCOUNT_LOCKOUT'::audit.event_type
      WHEN sequence_no % 13 = 0 THEN 'ACCOUNT_LOCKOUT'::audit.event_type
      WHEN sequence_no % 11 = 0 THEN 'HIGH_RISK_TRANSACTION'::audit.event_type
      WHEN sequence_no % 7 = 0 THEN 'RISK_EVALUATION_COMPLETED'::audit.event_type
      WHEN sequence_no % 5 = 0 THEN 'AUDIT_EXPORT_REQUESTED'::audit.event_type
      WHEN sequence_no % 3 = 0 THEN 'WALLET_VERIFIED'::audit.event_type
      ELSE 'LOGIN_SUCCESS'::audit.event_type
    END AS event_type,
    CASE
      WHEN sequence_no IN (1055) OR sequence_no % 13 = 0 THEN 'CRITICAL'::audit.severity
      WHEN sequence_no IN (1048, 1052, 1056) OR sequence_no % 11 = 0 THEN 'HIGH'::audit.severity
      WHEN sequence_no IN (1047, 1050, 1054) OR sequence_no % 7 = 0 THEN 'MEDIUM'::audit.severity
      ELSE 'LOW'::audit.severity
    END AS severity,
    CASE
      WHEN sequence_no IN (1048, 1056) OR sequence_no % 13 = 0 THEN 'USER_ACCOUNT'::audit.target_type
      WHEN sequence_no IN (1047, 1054, 1055) OR sequence_no % 11 = 0 OR sequence_no % 7 = 0 THEN 'TRANSACTION_RECORD'::audit.target_type
      WHEN sequence_no = 1052 THEN 'RISK_PARAMETER'::audit.target_type
      WHEN sequence_no = 1051 THEN 'AUDIT_LOG'::audit.target_type
      WHEN sequence_no % 5 = 0 THEN 'AUDIT_EXPORT'::audit.target_type
      WHEN sequence_no % 3 = 0 THEN 'WALLET_PROFILE'::audit.target_type
      ELSE 'SESSION'::audit.target_type
    END AS target_type,
    CASE
      WHEN sequence_no IN (1047, 1054, 1055) THEN 'cccccccc-cccc-cccc-cccc-ccccccccccc2'::uuid
      WHEN sequence_no IN (1048, 1056) THEN '44444444-4444-4444-4444-444444444444'::uuid
      WHEN sequence_no = 1049 THEN 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1'::uuid
      WHEN sequence_no = 1051 THEN '90000000-0000-0000-0000-000000001050'::uuid
      WHEN sequence_no % 13 = 0 THEN ('60000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid
      WHEN sequence_no % 11 = 0 OR sequence_no % 7 = 0 THEN ('63000000-0000-0000-0000-' || lpad(to_hex(((sequence_no - 899) % 160) + 1), 12, '0'))::uuid
      WHEN sequence_no % 3 = 0 THEN ('61000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid
      ELSE NULL
    END AS target_id,
    lpad(to_hex(1100000 + sequence_no), 64, '0')::char(64) AS payload_hash,
    ('10.88.20.' || (((sequence_no - 900) % 200) + 1))::inet AS source_ip,
    lpad(to_hex(1400000 + sequence_no), 64, '0')::char(64) AS source_ip_hash,
    lpad(to_hex(1500000 + sequence_no), 64, '0')::char(64) AS user_agent_hash,
    ('2026-06-01 00:00:00+00'::timestamptz + make_interval(mins => (sequence_no - 900) * 67)) AS created_at,
    'DEV-AUDIT-SEED-KEY-2026-001' AS signing_key_id
  FROM generated
),
chain AS (
  SELECT
    base_rows.*,
    NULL::character(64) AS previous_hash,
    pg_temp.seed_entry_hash(
      sequence_no, actor_id, actor_role, event_type, severity, target_type, target_id,
      event_description, payload_hash, source_ip_hash, user_agent_hash, created_at, NULL
    ) AS current_hash
  FROM base_rows
  WHERE sequence_no = 900

  UNION ALL

  SELECT
    next_row.*,
    chain.current_hash::character(64) AS previous_hash,
    pg_temp.seed_entry_hash(
      next_row.sequence_no, next_row.actor_id, next_row.actor_role, next_row.event_type,
      next_row.severity, next_row.target_type, next_row.target_id, next_row.event_description,
      next_row.payload_hash, next_row.source_ip_hash, next_row.user_agent_hash,
      next_row.created_at, chain.current_hash
    ) AS current_hash
  FROM chain
  JOIN base_rows AS next_row ON next_row.sequence_no = chain.sequence_no + 1
)
SELECT * FROM chain;

DELETE FROM audit.audit_exports
WHERE (first_sequence_no BETWEEN 900 AND 1056)
   OR (last_sequence_no BETWEEN 900 AND 1056)
   OR (first_sequence_no <= 900 AND last_sequence_no >= 1056);

DELETE FROM audit.audit_verification
WHERE (first_sequence_no BETWEEN 900 AND 1056)
   OR (last_sequence_no BETWEEN 900 AND 1056)
   OR (first_sequence_no <= 900 AND last_sequence_no >= 1056);

DELETE FROM audit.audit_log_reviews
WHERE audit_log_id IN (
  SELECT audit_log_id
  FROM audit.audit_log
  WHERE sequence_no BETWEEN 900 AND 1056
);

DELETE FROM audit.audit_anchor
WHERE (first_sequence_no BETWEEN 900 AND 1056)
   OR (last_sequence_no BETWEEN 900 AND 1056)
   OR (first_sequence_no <= 900 AND last_sequence_no >= 1056);

DELETE FROM audit.audit_log
WHERE sequence_no BETWEEN 900 AND 1056;

INSERT INTO audit.audit_log (
  audit_log_id,
  sequence_no,
  actor_id,
  actor_role,
  event_description,
  event_type,
  severity,
  target_type,
  target_id,
  payload_hash,
  current_hash,
  previous_hash,
  ed25519_signature,
  signing_key_id,
  source_ip,
  source_ip_hash,
  user_agent_hash,
  timestamp
)
SELECT
  audit_log_id,
  sequence_no,
  actor_id,
  actor_role,
  event_description,
  event_type,
  severity,
  target_type,
  target_id,
  payload_hash,
  current_hash,
  previous_hash,
  pg_temp.seed_signature(current_hash, signing_key_id),
  signing_key_id,
  source_ip,
  source_ip_hash,
  user_agent_hash,
  created_at
FROM seed_audit_rows
ON CONFLICT (audit_log_id) DO UPDATE SET
  sequence_no = EXCLUDED.sequence_no,
  actor_id = EXCLUDED.actor_id,
  actor_role = EXCLUDED.actor_role,
  event_description = EXCLUDED.event_description,
  event_type = EXCLUDED.event_type,
  severity = EXCLUDED.severity,
  target_type = EXCLUDED.target_type,
  target_id = EXCLUDED.target_id,
  payload_hash = EXCLUDED.payload_hash,
  current_hash = EXCLUDED.current_hash,
  previous_hash = EXCLUDED.previous_hash,
  ed25519_signature = EXCLUDED.ed25519_signature,
  signing_key_id = EXCLUDED.signing_key_id,
  source_ip = EXCLUDED.source_ip,
  source_ip_hash = EXCLUDED.source_ip_hash,
  user_agent_hash = EXCLUDED.user_agent_hash,
  timestamp = EXCLUDED.timestamp;

CREATE TEMP TABLE seed_anchor_rows AS
WITH RECURSIVE anchor_groups AS (
  SELECT
    group_no,
    900 + group_no * 21 AS first_sequence_no,
    LEAST(900 + group_no * 21 + 20, 1056) AS last_sequence_no,
    35 + group_no AS anchor_height,
    ('2026-06-07 00:00:00+00'::timestamptz + make_interval(days => group_no * 3)) AS anchor_time,
    (700000 + group_no)::bigint AS pow_nonce,
    18::int AS difficulty_bits
  FROM generate_series(0, 7) AS group_no
),
anchor_material AS (
  SELECT
    CASE
      WHEN group_no = 7 THEN '99999999-9999-9999-9999-999999999999'::uuid
      ELSE ('92000000-0000-0000-0000-' || lpad(to_hex(group_no + 1), 12, '0'))::uuid
    END AS anchor_id,
    group_no,
    anchor_height,
    anchor_time,
    first_sequence_no,
    last_sequence_no,
    pow_nonce,
    difficulty_bits,
    (SELECT current_hash FROM seed_audit_rows WHERE sequence_no = last_sequence_no) AS audit_tip_hash,
    pg_temp.seed_sha256((SELECT string_agg(current_hash::text, '|' ORDER BY sequence_no) FROM seed_audit_rows WHERE sequence_no BETWEEN first_sequence_no AND last_sequence_no)) AS anchor_root_hash,
    (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = first_sequence_no) AS start_audit_log_id,
    (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = last_sequence_no) AS end_audit_log_id
  FROM anchor_groups
),
anchor_chain AS (
  SELECT
    anchor_material.*,
    NULL::character(64) AS prev_anchor_hash,
    pg_temp.seed_anchor_hash(anchor_height, first_sequence_no, last_sequence_no, audit_tip_hash, anchor_root_hash, NULL, pow_nonce, difficulty_bits) AS anchor_hash
  FROM anchor_material
  WHERE group_no = 0

  UNION ALL

  SELECT
    next_anchor.*,
    anchor_chain.anchor_hash::character(64) AS prev_anchor_hash,
    pg_temp.seed_anchor_hash(next_anchor.anchor_height, next_anchor.first_sequence_no, next_anchor.last_sequence_no, next_anchor.audit_tip_hash, next_anchor.anchor_root_hash, anchor_chain.anchor_hash, next_anchor.pow_nonce, next_anchor.difficulty_bits) AS anchor_hash
  FROM anchor_chain
  JOIN anchor_material AS next_anchor ON next_anchor.group_no = anchor_chain.group_no + 1
)
SELECT * FROM anchor_chain;

INSERT INTO audit.audit_anchor (
  anchor_id,
  anchor_height,
  anchor_time,
  first_sequence_no,
  last_sequence_no,
  audit_tip_hash,
  anchor_root_hash,
  anchor_hash,
  prev_anchor_hash,
  pow_nonce,
  difficulty_bits,
  start_audit_log_id,
  end_audit_log_id
)
SELECT
  anchor_id,
  anchor_height,
  anchor_time,
  first_sequence_no,
  last_sequence_no,
  audit_tip_hash,
  anchor_root_hash,
  anchor_hash,
  prev_anchor_hash,
  pow_nonce,
  difficulty_bits,
  start_audit_log_id,
  end_audit_log_id
FROM seed_anchor_rows
ON CONFLICT (anchor_id) DO UPDATE SET
  anchor_height = EXCLUDED.anchor_height,
  anchor_time = EXCLUDED.anchor_time,
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  audit_tip_hash = EXCLUDED.audit_tip_hash,
  anchor_root_hash = EXCLUDED.anchor_root_hash,
  anchor_hash = EXCLUDED.anchor_hash,
  prev_anchor_hash = EXCLUDED.prev_anchor_hash,
  pow_nonce = EXCLUDED.pow_nonce,
  difficulty_bits = EXCLUDED.difficulty_bits,
  start_audit_log_id = EXCLUDED.start_audit_log_id,
  end_audit_log_id = EXCLUDED.end_audit_log_id;

UPDATE audit.audit_log AS log
SET anchor_id = anchor.anchor_id
FROM seed_anchor_rows AS anchor
WHERE log.sequence_no BETWEEN anchor.first_sequence_no AND anchor.last_sequence_no;

INSERT INTO audit.audit_verification (
  verification_id,
  start_audit_log_id,
  end_audit_log_id,
  first_sequence_no,
  last_sequence_no,
  verification_time,
  verified_by_auditor_id,
  verification_result,
  checked_log_count,
  failed_sequence_no,
  report_hash,
  remarks,
  created_at,
  completed_at
)
VALUES (
  '88888888-8888-8888-8888-888888888888',
  (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = 900),
  (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = 1056),
  900,
  1056,
  '2026-06-27 12:05:00+00',
  '33333333-3333-3333-3333-333333333333',
  'VALID',
  157,
  NULL,
  pg_temp.seed_sha256('seeded full-chain verification report'),
  'Seeded verification confirms development audit-chain continuity.',
  '2026-06-27 12:05:00+00',
  '2026-06-27 12:06:34+00'
)
ON CONFLICT (verification_id) DO UPDATE SET
  start_audit_log_id = EXCLUDED.start_audit_log_id,
  end_audit_log_id = EXCLUDED.end_audit_log_id,
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  verification_time = EXCLUDED.verification_time,
  verified_by_auditor_id = EXCLUDED.verified_by_auditor_id,
  verification_result = EXCLUDED.verification_result,
  checked_log_count = EXCLUDED.checked_log_count,
  failed_sequence_no = EXCLUDED.failed_sequence_no,
  report_hash = EXCLUDED.report_hash,
  remarks = EXCLUDED.remarks,
  completed_at = EXCLUDED.completed_at;

WITH generated_exports AS (
  SELECT
    n,
    900 + ((n - 1) * 9) AS first_sequence_no,
    900 + ((n - 1) * 9) + 8 AS last_sequence_no
  FROM generate_series(1, 16) AS n
)
INSERT INTO audit.audit_exports (
  export_id,
  start_audit_log_id,
  end_audit_log_id,
  first_sequence_no,
  last_sequence_no,
  export_time,
  exported_by_auditor_id,
  filter_hash,
  purpose,
  case_ref,
  filter_json,
  entry_count,
  signature_count,
  anchor_count,
  export_file_hash,
  export_signature,
  export_format,
  export_status,
  created_at,
  completed_at,
  expires_at,
  failure_reason
)
SELECT
  ('94000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid,
  (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = first_sequence_no),
  (SELECT audit_log_id FROM seed_audit_rows WHERE sequence_no = last_sequence_no),
  first_sequence_no,
  last_sequence_no,
  ('2026-06-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)),
  ('60000000-0000-0000-0000-' || lpad(to_hex(CASE WHEN n % 3 = 0 THEN 7 WHEN n % 3 = 1 THEN 21 ELSE 35 END), 12, '0'))::uuid,
  pg_temp.seed_sha256('filter-' || n::text),
  'Seed evidence export #' || n::text,
  'CASE-SEED-' || lpad(n::text, 3, '0'),
  jsonb_build_object('from', NULL, 'to', NULL, 'category', 'All', 'severity', 'All', 'format', CASE WHEN n % 2 = 0 THEN 'JSON' ELSE 'CSV' END),
  last_sequence_no - first_sequence_no + 1,
  last_sequence_no - first_sequence_no + 1,
  (SELECT count(*) FROM seed_anchor_rows AS anchor WHERE anchor.last_sequence_no >= generated_exports.first_sequence_no AND anchor.first_sequence_no <= generated_exports.last_sequence_no),
  pg_temp.seed_sha256('export-file-' || n::text),
  NULL,
  CASE WHEN n % 2 = 0 THEN 'JSON'::audit.export_format ELSE 'CSV'::audit.export_format END,
  CASE WHEN n % 8 = 0 THEN 'FAILED'::audit.export_status WHEN n % 5 = 0 THEN 'PENDING'::audit.export_status WHEN n % 7 = 0 THEN 'EXPIRED'::audit.export_status ELSE 'READY'::audit.export_status END,
  ('2026-06-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)),
  CASE WHEN n % 8 = 0 OR n % 5 = 0 THEN NULL ELSE ('2026-06-08 03:04:00+00'::timestamptz + make_interval(hours => n * 11)) END,
  CASE WHEN n % 8 = 0 OR n % 5 = 0 THEN NULL WHEN n % 7 = 0 THEN '2026-06-28 00:00:00+00'::timestamptz ELSE ('2026-07-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)) END,
  CASE WHEN n % 8 = 0 THEN 'Seeded export failure for UI coverage.' ELSE NULL END
FROM generated_exports
ON CONFLICT (export_id) DO UPDATE SET
  start_audit_log_id = EXCLUDED.start_audit_log_id,
  end_audit_log_id = EXCLUDED.end_audit_log_id,
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  export_time = EXCLUDED.export_time,
  exported_by_auditor_id = EXCLUDED.exported_by_auditor_id,
  filter_hash = EXCLUDED.filter_hash,
  purpose = EXCLUDED.purpose,
  case_ref = EXCLUDED.case_ref,
  filter_json = EXCLUDED.filter_json,
  entry_count = EXCLUDED.entry_count,
  signature_count = EXCLUDED.signature_count,
  anchor_count = EXCLUDED.anchor_count,
  export_file_hash = EXCLUDED.export_file_hash,
  export_signature = EXCLUDED.export_signature,
  export_format = EXCLUDED.export_format,
  export_status = EXCLUDED.export_status,
  created_at = EXCLUDED.created_at,
  completed_at = EXCLUDED.completed_at,
  expires_at = EXCLUDED.expires_at,
  failure_reason = EXCLUDED.failure_reason;
