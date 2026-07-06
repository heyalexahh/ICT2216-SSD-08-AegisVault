-- Deterministic development/demo seed data for the audit database.
-- Safe to run repeatedly. These rows make the auditor dashboard meaningful
-- while real audit-write integration is still being completed.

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
VALUES
  ('90000000-0000-0000-0000-000000001047', 1047, '11111111-1111-1111-1111-111111111111', 'USER', 'Transaction risk evaluation completed for imported transaction.', 'RISK_EVALUATION_COMPLETED', 'MEDIUM', 'TRANSACTION_RECORD', 'cccccccc-cccc-cccc-cccc-ccccccccccc4', repeat('a', 64), repeat('1', 64), NULL, decode(repeat('11', 64), 'hex'), 'KEY-2026-001', '10.88.10.10', repeat('b', 64), repeat('c', 64), '2026-06-26 14:00:05+00'),
  ('90000000-0000-0000-0000-000000001048', 1048, '22222222-2222-2222-2222-222222222222', 'ADMINISTRATOR', 'Administrator unlocked a locked user account.', 'ACCOUNT_RECOVERY', 'HIGH', 'USER_ACCOUNT', '44444444-4444-4444-4444-444444444444', repeat('d', 64), repeat('2', 64), repeat('1', 64), decode(repeat('22', 64), 'hex'), 'KEY-2026-001', '10.88.10.11', repeat('e', 64), repeat('f', 64), '2026-06-26 15:22:40+00'),
  ('90000000-0000-0000-0000-000000001049', 1049, '11111111-1111-1111-1111-111111111111', 'USER', 'Wallet ownership verification completed.', 'WALLET_VERIFIED', 'LOW', 'WALLET_PROFILE', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', repeat('0', 64), repeat('3', 64), repeat('2', 64), decode(repeat('33', 64), 'hex'), 'KEY-2026-001', '10.88.10.12', repeat('1', 64), repeat('2', 64), '2026-06-26 17:30:00+00'),
  ('90000000-0000-0000-0000-000000001050', 1050, '11111111-1111-1111-1111-111111111111', 'USER', 'Failed login attempt recorded.', 'LOGIN_FAILURE', 'MEDIUM', 'SESSION', NULL, repeat('3', 64), repeat('4', 64), repeat('3', 64), decode(repeat('44', 64), 'hex'), 'KEY-2026-001', '10.88.10.13', repeat('4', 64), repeat('5', 64), '2026-06-26 18:44:12+00'),
  ('90000000-0000-0000-0000-000000001051', 1051, '33333333-3333-3333-3333-333333333333', 'AUDITOR', 'Auditor viewed audit log details.', 'AUDIT_LOG_VIEWED', 'LOW', 'AUDIT_LOG', '90000000-0000-0000-0000-000000001050', repeat('5', 64), repeat('5', 64), repeat('4', 64), decode(repeat('55', 64), 'hex'), 'KEY-2026-001', '10.88.10.14', repeat('6', 64), repeat('7', 64), '2026-06-26 20:14:55+00'),
  ('90000000-0000-0000-0000-000000001052', 1052, '22222222-2222-2222-2222-222222222222', 'ADMINISTRATOR', 'System risk parameter updated.', 'RISK_PARAMETER_UPDATED', 'HIGH', 'RISK_PARAMETER', NULL, repeat('8', 64), repeat('6', 64), repeat('5', 64), decode(repeat('66', 64), 'hex'), 'KEY-2026-001', '10.88.10.15', repeat('9', 64), repeat('a', 64), '2026-06-26 22:07:33+00'),
  ('90000000-0000-0000-0000-000000001053', 1053, '11111111-1111-1111-1111-111111111111', 'USER', 'Successful user login.', 'LOGIN_SUCCESS', 'LOW', 'SESSION', NULL, repeat('b', 64), repeat('7', 64), repeat('6', 64), decode(repeat('77', 64), 'hex'), 'KEY-2026-001', '10.88.10.16', repeat('c', 64), repeat('d', 64), '2026-06-27 08:15:01+00'),
  ('90000000-0000-0000-0000-000000001054', 1054, '11111111-1111-1111-1111-111111111111', 'USER', 'High-risk transaction reauthentication completed.', 'TRANSACTION_APPROVAL_ATTEMPTED', 'MEDIUM', 'TRANSACTION_RECORD', 'cccccccc-cccc-cccc-cccc-ccccccccccc2', repeat('e', 64), repeat('8', 64), repeat('7', 64), decode(repeat('88', 64), 'hex'), 'KEY-2026-001', '10.88.10.17', repeat('f', 64), repeat('0', 64), '2026-06-27 09:30:44+00'),
  ('90000000-0000-0000-0000-000000001055', 1055, '11111111-1111-1111-1111-111111111111', 'USER', 'High-risk transaction submitted and awaiting approval.', 'HIGH_RISK_TRANSACTION', 'CRITICAL', 'TRANSACTION_RECORD', 'cccccccc-cccc-cccc-cccc-ccccccccccc2', repeat('1', 64), repeat('9', 64), repeat('8', 64), decode(repeat('99', 64), 'hex'), 'KEY-2026-001', '10.88.10.18', repeat('2', 64), repeat('3', 64), '2026-06-27 09:31:08+00'),
  ('90000000-0000-0000-0000-000000001056', 1056, '44444444-4444-4444-4444-444444444444', 'USER', 'Account lockout triggered after repeated failed login attempts.', 'ACCOUNT_LOCKOUT', 'HIGH', 'USER_ACCOUNT', '44444444-4444-4444-4444-444444444444', repeat('4', 64), repeat('a', 64), repeat('9', 64), decode(repeat('aa', 64), 'hex'), 'KEY-2026-001', '10.88.10.19', repeat('5', 64), repeat('6', 64), '2026-06-27 11:14:22+00')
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
  signing_key_id = EXCLUDED.signing_key_id,
  timestamp = EXCLUDED.timestamp;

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
VALUES (
  '99999999-9999-9999-9999-999999999999',
  42,
  '2026-06-27 12:00:00+00',
  1047,
  1056,
  repeat('a', 64),
  repeat('b', 64),
  repeat('c', 64),
  repeat('d', 64),
  827364,
  18,
  '90000000-0000-0000-0000-000000001047',
  '90000000-0000-0000-0000-000000001056'
)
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

UPDATE audit.audit_log
SET anchor_id = '99999999-9999-9999-9999-999999999999'
WHERE sequence_no BETWEEN 1047 AND 1056;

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
  '90000000-0000-0000-0000-000000001047',
  '90000000-0000-0000-0000-000000001056',
  1047,
  1056,
  '2026-06-27 12:05:00+00',
  '33333333-3333-3333-3333-333333333333',
  'VALID',
  10,
  NULL,
  repeat('e', 64),
  'Seeded verification confirms demo audit-chain continuity.',
  '2026-06-27 12:05:00+00',
  '2026-06-27 12:06:34+00'
)
ON CONFLICT (verification_id) DO UPDATE SET
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  verification_time = EXCLUDED.verification_time,
  verification_result = EXCLUDED.verification_result,
  checked_log_count = EXCLUDED.checked_log_count,
  report_hash = EXCLUDED.report_hash,
  remarks = EXCLUDED.remarks,
  completed_at = EXCLUDED.completed_at;

INSERT INTO audit.audit_export (
  export_id,
  start_audit_log_id,
  end_audit_log_id,
  first_sequence_no,
  last_sequence_no,
  export_time,
  exported_by_auditor_id,
  filter_hash,
  entry_count,
  export_file_hash,
  export_format,
  export_status,
  created_at,
  completed_at,
  expires_at,
  failure_reason
)
VALUES
  ('77777777-7777-7777-7777-777777777771', '90000000-0000-0000-0000-000000001047', '90000000-0000-0000-0000-000000001056', 1047, 1056, '2026-06-27 12:10:00+00', '33333333-3333-3333-3333-333333333333', repeat('1', 64), 10, repeat('2', 64), 'CSV', 'COMPLETED', '2026-06-27 12:10:00+00', '2026-06-27 12:10:09+00', '2026-07-27 12:10:00+00', NULL),
  ('77777777-7777-7777-7777-777777777772', '90000000-0000-0000-0000-000000001052', '90000000-0000-0000-0000-000000001056', 1052, 1056, '2026-06-27 12:20:00+00', '33333333-3333-3333-3333-333333333333', repeat('3', 64), 5, repeat('4', 64), 'JSON', 'FAILED', '2026-06-27 12:20:00+00', NULL, NULL, 'Demo failed export for UI status coverage')
ON CONFLICT (export_id) DO UPDATE SET
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  export_time = EXCLUDED.export_time,
  exported_by_auditor_id = EXCLUDED.exported_by_auditor_id,
  entry_count = EXCLUDED.entry_count,
  export_format = EXCLUDED.export_format,
  export_status = EXCLUDED.export_status,
  created_at = EXCLUDED.created_at,
  completed_at = EXCLUDED.completed_at,
  expires_at = EXCLUDED.expires_at,
  failure_reason = EXCLUDED.failure_reason;

-- Bulk deterministic audit data for richer dashboards and longer audit tables.
-- Sequences 900-1046 intentionally sit before the handpicked 1047-1056 examples.

WITH generated_logs AS (
  SELECT
    sequence_no,
    ((sequence_no - 900) % 40) + 1 AS actor_no
  FROM generate_series(900, 1046) AS sequence_no
)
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
  ('91000000-0000-0000-0000-' || lpad(to_hex(sequence_no), 12, '0'))::uuid,
  sequence_no,
  ('60000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid,
  CASE
    WHEN actor_no IN (7, 21, 35) THEN 'AUDITOR'
    WHEN actor_no IN (5, 20, 30) THEN 'ADMINISTRATOR'
    ELSE 'USER'
  END,
  CASE
    WHEN sequence_no % 13 = 0 THEN 'Seed account lockout after repeated failed login attempts.'
    WHEN sequence_no % 11 = 0 THEN 'Seed high-risk transaction was flagged for review.'
    WHEN sequence_no % 7 = 0 THEN 'Seed risk evaluation completed.'
    WHEN sequence_no % 5 = 0 THEN 'Seed audit export activity recorded.'
    WHEN sequence_no % 3 = 0 THEN 'Seed wallet verification event recorded.'
    ELSE 'Seed successful login recorded.'
  END,
  CASE
    WHEN sequence_no % 13 = 0 THEN 'ACCOUNT_LOCKOUT'::audit.event_type
    WHEN sequence_no % 11 = 0 THEN 'HIGH_RISK_TRANSACTION'::audit.event_type
    WHEN sequence_no % 7 = 0 THEN 'RISK_EVALUATION_COMPLETED'::audit.event_type
    WHEN sequence_no % 5 = 0 THEN 'AUDIT_EXPORT_REQUESTED'::audit.event_type
    WHEN sequence_no % 3 = 0 THEN 'WALLET_VERIFIED'::audit.event_type
    ELSE 'LOGIN_SUCCESS'::audit.event_type
  END,
  CASE
    WHEN sequence_no % 13 = 0 THEN 'CRITICAL'::audit.severity
    WHEN sequence_no % 11 = 0 THEN 'HIGH'::audit.severity
    WHEN sequence_no % 7 = 0 THEN 'MEDIUM'::audit.severity
    ELSE 'LOW'::audit.severity
  END,
  CASE
    WHEN sequence_no % 13 = 0 THEN 'USER_ACCOUNT'::audit.target_type
    WHEN sequence_no % 11 = 0 OR sequence_no % 7 = 0 THEN 'TRANSACTION_RECORD'::audit.target_type
    WHEN sequence_no % 5 = 0 THEN 'AUDIT_EXPORT'::audit.target_type
    WHEN sequence_no % 3 = 0 THEN 'WALLET_PROFILE'::audit.target_type
    ELSE 'SESSION'::audit.target_type
  END,
  CASE
    WHEN sequence_no % 13 = 0 THEN ('60000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid
    WHEN sequence_no % 11 = 0 OR sequence_no % 7 = 0 THEN ('63000000-0000-0000-0000-' || lpad(to_hex(((sequence_no - 899) % 160) + 1), 12, '0'))::uuid
    WHEN sequence_no % 5 = 0 THEN NULL
    WHEN sequence_no % 3 = 0 THEN ('61000000-0000-0000-0000-' || lpad(to_hex(actor_no), 12, '0'))::uuid
    ELSE NULL
  END,
  lpad(to_hex(1100000 + sequence_no), 64, '0'),
  lpad(to_hex(1200000 + sequence_no), 64, '0'),
  CASE WHEN sequence_no = 900 THEN NULL ELSE lpad(to_hex(1200000 + sequence_no - 1), 64, '0') END,
  decode(lpad(to_hex(1300000 + sequence_no), 128, '0'), 'hex'),
  'KEY-2026-001',
  ('10.88.20.' || (((sequence_no - 900) % 200) + 1))::inet,
  lpad(to_hex(1400000 + sequence_no), 64, '0'),
  lpad(to_hex(1500000 + sequence_no), 64, '0'),
  ('2026-06-01 00:00:00+00'::timestamptz + make_interval(mins => (sequence_no - 900) * 67))
FROM generated_logs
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
  signing_key_id = EXCLUDED.signing_key_id,
  timestamp = EXCLUDED.timestamp;

WITH generated_anchors AS (
  SELECT
    group_no,
    900 + (group_no * 21) AS first_sequence_no,
    LEAST(900 + (group_no * 21) + 20, 1046) AS last_sequence_no
  FROM generate_series(0, 6) AS group_no
)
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
  ('92000000-0000-0000-0000-' || lpad(to_hex(group_no + 1), 12, '0'))::uuid,
  35 + group_no,
  ('2026-06-07 00:00:00+00'::timestamptz + make_interval(days => group_no * 3)),
  first_sequence_no,
  last_sequence_no,
  lpad(to_hex(1600000 + group_no), 64, '0'),
  lpad(to_hex(1700000 + group_no), 64, '0'),
  lpad(to_hex(1800000 + group_no), 64, '0'),
  CASE WHEN group_no = 0 THEN NULL ELSE lpad(to_hex(1800000 + group_no - 1), 64, '0') END,
  700000 + group_no,
  18,
  ('91000000-0000-0000-0000-' || lpad(to_hex(first_sequence_no), 12, '0'))::uuid,
  ('91000000-0000-0000-0000-' || lpad(to_hex(last_sequence_no), 12, '0'))::uuid
FROM generated_anchors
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

WITH generated_anchors AS (
  SELECT
    ('92000000-0000-0000-0000-' || lpad(to_hex(group_no + 1), 12, '0'))::uuid AS anchor_id,
    900 + (group_no * 21) AS first_sequence_no,
    LEAST(900 + (group_no * 21) + 20, 1046) AS last_sequence_no
  FROM generate_series(0, 6) AS group_no
)
UPDATE audit.audit_log AS log
SET anchor_id = anchor.anchor_id
FROM generated_anchors AS anchor
WHERE log.sequence_no BETWEEN anchor.first_sequence_no AND anchor.last_sequence_no;

WITH generated_verifications AS (
  SELECT
    group_no,
    900 + (group_no * 21) AS first_sequence_no,
    LEAST(900 + (group_no * 21) + 20, 1046) AS last_sequence_no
  FROM generate_series(0, 6) AS group_no
)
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
SELECT
  ('93000000-0000-0000-0000-' || lpad(to_hex(group_no + 1), 12, '0'))::uuid,
  ('91000000-0000-0000-0000-' || lpad(to_hex(first_sequence_no), 12, '0'))::uuid,
  ('91000000-0000-0000-0000-' || lpad(to_hex(last_sequence_no), 12, '0'))::uuid,
  first_sequence_no,
  last_sequence_no,
  ('2026-06-07 01:00:00+00'::timestamptz + make_interval(days => group_no * 3)),
  ('60000000-0000-0000-0000-' || lpad(to_hex(CASE WHEN group_no % 3 = 0 THEN 7 WHEN group_no % 3 = 1 THEN 21 ELSE 35 END), 12, '0'))::uuid,
  CASE WHEN group_no = 4 THEN 'INVALID_SIGNATURE'::audit.verification_result ELSE 'VALID'::audit.verification_result END,
  last_sequence_no - first_sequence_no + 1,
  CASE WHEN group_no = 4 THEN first_sequence_no + 8 ELSE NULL END,
  lpad(to_hex(1900000 + group_no), 64, '0'),
  CASE WHEN group_no = 4 THEN 'Seeded failed verification for negative-path UI coverage.' ELSE 'Seeded scheduled verification completed.' END,
  ('2026-06-07 01:00:00+00'::timestamptz + make_interval(days => group_no * 3)),
  ('2026-06-07 01:02:00+00'::timestamptz + make_interval(days => group_no * 3))
FROM generated_verifications
ON CONFLICT (verification_id) DO UPDATE SET
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  verification_time = EXCLUDED.verification_time,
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
INSERT INTO audit.audit_export (
  export_id,
  start_audit_log_id,
  end_audit_log_id,
  first_sequence_no,
  last_sequence_no,
  export_time,
  exported_by_auditor_id,
  filter_hash,
  entry_count,
  export_file_hash,
  export_format,
  export_status,
  created_at,
  completed_at,
  expires_at,
  failure_reason
)
SELECT
  ('94000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid,
  ('91000000-0000-0000-0000-' || lpad(to_hex(first_sequence_no), 12, '0'))::uuid,
  ('91000000-0000-0000-0000-' || lpad(to_hex(last_sequence_no), 12, '0'))::uuid,
  first_sequence_no,
  last_sequence_no,
  ('2026-06-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)),
  ('60000000-0000-0000-0000-' || lpad(to_hex(CASE WHEN n % 3 = 0 THEN 7 WHEN n % 3 = 1 THEN 21 ELSE 35 END), 12, '0'))::uuid,
  lpad(to_hex(2000000 + n), 64, '0'),
  last_sequence_no - first_sequence_no + 1,
  lpad(to_hex(2100000 + n), 64, '0'),
  CASE WHEN n % 2 = 0 THEN 'JSON'::audit.export_format ELSE 'CSV'::audit.export_format END,
  CASE WHEN n % 8 = 0 THEN 'FAILED'::audit.export_status WHEN n % 5 = 0 THEN 'PENDING'::audit.export_status ELSE 'COMPLETED'::audit.export_status END,
  ('2026-06-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)),
  CASE WHEN n % 8 = 0 OR n % 5 = 0 THEN NULL ELSE ('2026-06-08 03:04:00+00'::timestamptz + make_interval(hours => n * 11)) END,
  CASE WHEN n % 8 = 0 OR n % 5 = 0 THEN NULL ELSE ('2026-07-08 03:00:00+00'::timestamptz + make_interval(hours => n * 11)) END,
  CASE WHEN n % 8 = 0 THEN 'Seeded export failure for UI coverage.' ELSE NULL END
FROM generated_exports
ON CONFLICT (export_id) DO UPDATE SET
  first_sequence_no = EXCLUDED.first_sequence_no,
  last_sequence_no = EXCLUDED.last_sequence_no,
  export_time = EXCLUDED.export_time,
  exported_by_auditor_id = EXCLUDED.exported_by_auditor_id,
  entry_count = EXCLUDED.entry_count,
  export_format = EXCLUDED.export_format,
  export_status = EXCLUDED.export_status,
  created_at = EXCLUDED.created_at,
  completed_at = EXCLUDED.completed_at,
  expires_at = EXCLUDED.expires_at,
  failure_reason = EXCLUDED.failure_reason;
