-- Deterministic development/demo seed data for AegisVault.
-- This file is safe to run repeatedly and is mounted into docker-entrypoint-initdb.d
-- so teammates get the same app data on a fresh Docker volume.

INSERT INTO users.user_account (user_id, email, display_name, role, account_status, created_at, updated_at, last_login_at)
VALUES
  ('11111111-1111-1111-1111-111111111111', 'demo.user@aegis.local', 'Demo User', 'USER', 'ACTIVE', '2026-06-01 08:00:00+00', '2026-06-27 10:50:00+00', '2026-06-27 10:45:00+00'),
  ('22222222-2222-2222-2222-222222222222', 'demo.admin@aegis.local', 'Demo Admin', 'ADMINISTRATOR', 'ACTIVE', '2026-06-01 08:05:00+00', '2026-06-27 09:40:00+00', '2026-06-27 09:35:00+00'),
  ('33333333-3333-3333-3333-333333333333', 'demo.auditor@aegis.local', 'Demo Auditor', 'AUDITOR', 'ACTIVE', '2026-06-01 08:10:00+00', '2026-06-27 11:20:00+00', '2026-06-27 11:20:00+00'),
  ('44444444-4444-4444-4444-444444444444', 'locked.user@aegis.local', 'Locked User', 'USER', 'LOCKED', '2026-06-02 08:00:00+00', '2026-06-27 08:30:00+00', '2026-06-26 22:10:00+00'),
  ('55555555-5555-5555-5555-555555555555', 'disabled.user@aegis.local', 'Disabled User', 'USER', 'DISABLED', '2026-06-03 08:00:00+00', '2026-06-26 16:30:00+00', '2026-06-25 17:10:00+00')
ON CONFLICT (user_id) DO UPDATE SET
  email = EXCLUDED.email,
  display_name = EXCLUDED.display_name,
  role = EXCLUDED.role,
  account_status = EXCLUDED.account_status,
  updated_at = EXCLUDED.updated_at,
  last_login_at = EXCLUDED.last_login_at;

INSERT INTO users.wallet_profiles (wallet_profile_id, user_id, wallet_label, wallet_address, network_type, metadata, ownership_status, is_active, created_at, updated_at)
VALUES
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', '11111111-1111-1111-1111-111111111111', 'Ledger Main', '0x4f2a111111111111111111111111111111114f2a', 'SEPOLIA', '{"note":"Primary cold-wallet profile for routine reviews"}', 'VERIFIED', true, '2026-06-02 10:00:00+00', '2026-06-27 08:00:00+00'),
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', '11111111-1111-1111-1111-111111111111', 'Treasury Hot Wallet', '0x7c1b222222222222222222222222222222227c1b', 'HOLESKY', '{"note":"Operational hot wallet"}', 'VERIFIED', true, '2026-06-04 10:00:00+00', '2026-06-26 17:30:00+00'),
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3', '11111111-1111-1111-1111-111111111111', 'Archived Wallet', '0x9a3d333333333333333333333333333333339a3d', 'SEPOLIA', '{"note":"Inactive legacy wallet retained for history"}', 'UNVERIFIED', false, '2026-06-05 10:00:00+00', '2026-06-20 12:00:00+00')
ON CONFLICT (wallet_profile_id) DO UPDATE SET
  wallet_label = EXCLUDED.wallet_label,
  wallet_address = EXCLUDED.wallet_address,
  network_type = EXCLUDED.network_type,
  metadata = EXCLUDED.metadata,
  ownership_status = EXCLUDED.ownership_status,
  is_active = EXCLUDED.is_active,
  updated_at = EXCLUDED.updated_at;

INSERT INTO users.trusted_recipients (trusted_recipient_id, user_id, recipient_label, recipient_address, network_type, remarks, status, created_at, updated_at)
VALUES
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1', '11111111-1111-1111-1111-111111111111', 'Payroll Vendor', '0xpay111111111111111111111111111111111111', 'SEPOLIA', 'Monthly payroll processor', 'ACTIVE', '2026-06-10 09:00:00+00', '2026-06-10 09:00:00+00'),
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2', '11111111-1111-1111-1111-111111111111', 'Cloud Infra', '0xcld222222222222222222222222222222222222', 'HOLESKY', 'Infrastructure payment account', 'ACTIVE', '2026-06-12 09:00:00+00', '2026-06-12 09:00:00+00'),
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb3', '11111111-1111-1111-1111-111111111111', 'Removed Test Recipient', '0xold333333333333333333333333333333333333', 'SEPOLIA', 'Removed during recipient cleanup', 'REMOVED', '2026-06-01 09:00:00+00', '2026-06-22 13:00:00+00')
ON CONFLICT (trusted_recipient_id) DO UPDATE SET
  recipient_label = EXCLUDED.recipient_label,
  recipient_address = EXCLUDED.recipient_address,
  network_type = EXCLUDED.network_type,
  remarks = EXCLUDED.remarks,
  status = EXCLUDED.status,
  updated_at = EXCLUDED.updated_at,
  removed_at = CASE WHEN EXCLUDED.status = 'REMOVED' THEN '2026-06-22 13:00:00+00'::timestamptz ELSE NULL END;

INSERT INTO users.transaction_records (transaction_id, wallet_profile_id, submitted_by_user_id, amount, network_type, transaction_hash, recipient_address, transaction_timestamp, source_type, transaction_status, created_at, updated_at)
VALUES
  ('cccccccc-cccc-cccc-cccc-ccccccccccc1', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', '11111111-1111-1111-1111-111111111111', 1250.50000000, 'SEPOLIA', '0xtx0000000000000000000000000000000000000001', '0xpay111111111111111111111111111111111111', '2026-06-27 11:14:22+00', 'MANUAL', 'APPROVED', '2026-06-27 11:14:22+00', '2026-06-27 11:15:00+00'),
  ('cccccccc-cccc-cccc-cccc-ccccccccccc2', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', '11111111-1111-1111-1111-111111111111', 18400.00000000, 'HOLESKY', '0xtx0000000000000000000000000000000000000002', '0xcld222222222222222222222222222222222222', '2026-06-27 09:31:08+00', 'MANUAL', 'PENDING_APPROVAL', '2026-06-27 09:31:08+00', '2026-06-27 09:31:20+00'),
  ('cccccccc-cccc-cccc-cccc-ccccccccccc3', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', '11111111-1111-1111-1111-111111111111', 420.75000000, 'SEPOLIA', '0xtx0000000000000000000000000000000000000003', '0xpay111111111111111111111111111111111111', '2026-06-26 17:30:00+00', 'MANUAL', 'SUBMITTED', '2026-06-26 17:30:00+00', '2026-06-26 17:31:00+00'),
  ('cccccccc-cccc-cccc-cccc-ccccccccccc4', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', '11111111-1111-1111-1111-111111111111', 9600.00000000, 'HOLESKY', '0xtx0000000000000000000000000000000000000004', '0xnew444444444444444444444444444444444444', '2026-06-25 16:00:00+00', 'BLOCK_EXPLORER_IMPORT', 'REJECTED', '2026-06-25 16:00:00+00', '2026-06-25 16:05:00+00')
ON CONFLICT (transaction_id) DO UPDATE SET
  amount = EXCLUDED.amount,
  network_type = EXCLUDED.network_type,
  transaction_hash = EXCLUDED.transaction_hash,
  recipient_address = EXCLUDED.recipient_address,
  transaction_timestamp = EXCLUDED.transaction_timestamp,
  source_type = EXCLUDED.source_type,
  transaction_status = EXCLUDED.transaction_status,
  updated_at = EXCLUDED.updated_at;

INSERT INTO users.risk_evaluation (risk_evaluation_id, transaction_id, risk_level, risk_score, rule_version, reason_summary, threshold_snapshot, is_current, evaluated_at)
VALUES
  ('dddddddd-dddd-dddd-dddd-ddddddddddd1', 'cccccccc-cccc-cccc-cccc-ccccccccccc1', 'LOW', 18.00, 'demo-2026.06', 'Trusted recipient and normal amount.', '{"highValueThreshold":10000}', true, '2026-06-27 11:14:35+00'),
  ('dddddddd-dddd-dddd-dddd-ddddddddddd2', 'cccccccc-cccc-cccc-cccc-ccccccccccc2', 'HIGH', 86.00, 'demo-2026.06', 'Amount exceeds high-value threshold and requires approval.', '{"highValueThreshold":10000}', true, '2026-06-27 09:31:15+00'),
  ('dddddddd-dddd-dddd-dddd-ddddddddddd3', 'cccccccc-cccc-cccc-cccc-ccccccccccc3', 'LOW', 12.00, 'demo-2026.06', 'Trusted recipient and low amount.', '{"highValueThreshold":10000}', true, '2026-06-26 17:30:12+00'),
  ('dddddddd-dddd-dddd-dddd-ddddddddddd4', 'cccccccc-cccc-cccc-cccc-ccccccccccc4', 'MEDIUM', 58.00, 'demo-2026.06', 'Imported transaction to new recipient.', '{"highValueThreshold":10000}', true, '2026-06-25 16:02:00+00')
ON CONFLICT (risk_evaluation_id) DO UPDATE SET
  risk_level = EXCLUDED.risk_level,
  risk_score = EXCLUDED.risk_score,
  reason_summary = EXCLUDED.reason_summary,
  threshold_snapshot = EXCLUDED.threshold_snapshot,
  is_current = EXCLUDED.is_current,
  evaluated_at = EXCLUDED.evaluated_at;

INSERT INTO users.notifications (notification_id, user_id, related_transaction_id, related_wallet_profile_id, event_type, channel, title, masked_message, delivery_status, retry_count, created_at, sent_at, read_at)
VALUES
  ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee1', '11111111-1111-1111-1111-111111111111', 'cccccccc-cccc-cccc-cccc-ccccccccccc2', NULL, 'HIGH_RISK_TRANSACTION', 'WEB', 'High-risk transaction pending', 'Transaction TX-0002 requires re-authentication.', 'SENT', 0, '2026-06-27 09:31:20+00', '2026-06-27 09:31:22+00', NULL),
  ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee2', '11111111-1111-1111-1111-111111111111', NULL, 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', 'WALLET_VERIFIED', 'WEB', 'Wallet verified', 'Ledger Main ownership verification completed.', 'SENT', 0, '2026-06-26 17:30:00+00', '2026-06-26 17:30:03+00', '2026-06-27 08:00:00+00'),
  ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee3', '22222222-2222-2222-2222-222222222222', NULL, NULL, 'RISK_PARAMETER_UPDATED', 'WEB', 'Risk parameters updated', 'High-value threshold changed by administrator.', 'SENT', 0, '2026-06-26 22:07:33+00', '2026-06-26 22:07:35+00', NULL)
ON CONFLICT (notification_id) DO UPDATE SET
  title = EXCLUDED.title,
  masked_message = EXCLUDED.masked_message,
  delivery_status = EXCLUDED.delivery_status,
  sent_at = EXCLUDED.sent_at,
  read_at = EXCLUDED.read_at;

-- Bulk deterministic demo population for fuller dashboards and tables.
-- IDs are derived from generate_series, so every teammate gets identical rows.

WITH generated_users AS (
  SELECT
    n,
    ('60000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS user_id
  FROM generate_series(1, 40) AS n
)
INSERT INTO users.user_account (user_id, email, display_name, role, account_status, created_at, updated_at, last_login_at)
SELECT
  user_id,
  'seed.user' || lpad(n::text, 2, '0') || '@aegis.local',
  'Seed User ' || lpad(n::text, 2, '0'),
  CASE
    WHEN n IN (7, 21, 35) THEN 'AUDITOR'::users.user_role
    WHEN n IN (5, 20, 30) THEN 'ADMINISTRATOR'::users.user_role
    ELSE 'USER'::users.user_role
  END,
  CASE
    WHEN n IN (9, 18, 27, 36) THEN 'LOCKED'::users.account_status
    WHEN n IN (16, 32) THEN 'DISABLED'::users.account_status
    ELSE 'ACTIVE'::users.account_status
  END,
  ('2026-06-01 00:00:00+00'::timestamptz + make_interval(hours => n)),
  ('2026-06-28 00:00:00+00'::timestamptz + make_interval(mins => n * 3)),
  CASE
    WHEN n IN (16, 32) THEN NULL
    ELSE ('2026-06-28 08:00:00+00'::timestamptz - make_interval(mins => n * 11))
  END
FROM generated_users
ON CONFLICT (user_id) DO UPDATE SET
  email = EXCLUDED.email,
  display_name = EXCLUDED.display_name,
  role = EXCLUDED.role,
  account_status = EXCLUDED.account_status,
  updated_at = EXCLUDED.updated_at,
  last_login_at = EXCLUDED.last_login_at;

WITH generated_wallets AS (
  SELECT
    n,
    ('61000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS wallet_profile_id,
    ('60000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS user_id
  FROM generate_series(1, 40) AS n
)
INSERT INTO users.wallet_profiles (wallet_profile_id, user_id, wallet_label, wallet_address, network_type, metadata, ownership_status, is_active, created_at, updated_at, deactivated_at)
SELECT
  wallet_profile_id,
  user_id,
  'Seed Wallet ' || lpad(n::text, 2, '0'),
  '0x' || lpad(to_hex(700000 + n), 40, '0'),
  CASE WHEN n % 2 = 0 THEN 'HOLESKY'::users.network_type ELSE 'SEPOLIA'::users.network_type END,
  jsonb_build_object('segment', CASE WHEN n % 3 = 0 THEN 'Treasury' ELSE 'Operations' END, 'seedIndex', n),
  CASE WHEN n IN (12, 24, 36) THEN 'UNVERIFIED'::users.wallet_ownership_status ELSE 'VERIFIED'::users.wallet_ownership_status END,
  n NOT IN (12, 24, 36),
  ('2026-06-02 00:00:00+00'::timestamptz + make_interval(hours => n)),
  ('2026-06-28 00:00:00+00'::timestamptz + make_interval(mins => n * 5)),
  CASE WHEN n IN (12, 24, 36) THEN '2026-06-28 12:00:00+00'::timestamptz ELSE NULL END
FROM generated_wallets
ON CONFLICT (wallet_profile_id) DO UPDATE SET
  wallet_label = EXCLUDED.wallet_label,
  wallet_address = EXCLUDED.wallet_address,
  network_type = EXCLUDED.network_type,
  metadata = EXCLUDED.metadata,
  ownership_status = EXCLUDED.ownership_status,
  is_active = EXCLUDED.is_active,
  updated_at = EXCLUDED.updated_at,
  deactivated_at = EXCLUDED.deactivated_at;

WITH generated_recipients AS (
  SELECT
    n,
    r,
    ('62000000-0000-0000-0000-' || lpad(to_hex((n * 10) + r), 12, '0'))::uuid AS trusted_recipient_id,
    ('60000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS user_id
  FROM generate_series(1, 30) AS n
  CROSS JOIN generate_series(1, 2) AS r
)
INSERT INTO users.trusted_recipients (trusted_recipient_id, user_id, recipient_label, recipient_address, network_type, remarks, status, created_at, updated_at, removed_at)
SELECT
  trusted_recipient_id,
  user_id,
  'Seed Recipient ' || lpad(n::text, 2, '0') || '-' || r::text,
  '0x' || lpad(to_hex(800000 + (n * 10) + r), 40, '0'),
  CASE WHEN (n + r) % 2 = 0 THEN 'HOLESKY'::users.network_type ELSE 'SEPOLIA'::users.network_type END,
  CASE WHEN r = 1 THEN 'Recurring vendor payment account' ELSE 'Backup settlement account' END,
  CASE WHEN n % 10 = 0 AND r = 2 THEN 'REMOVED'::users.recipient_status ELSE 'ACTIVE'::users.recipient_status END,
  ('2026-06-05 00:00:00+00'::timestamptz + make_interval(hours => (n * 2) + r)),
  ('2026-06-28 00:00:00+00'::timestamptz + make_interval(mins => (n * 4) + r)),
  CASE WHEN n % 10 = 0 AND r = 2 THEN '2026-06-27 16:00:00+00'::timestamptz ELSE NULL END
FROM generated_recipients
ON CONFLICT (trusted_recipient_id) DO UPDATE SET
  recipient_label = EXCLUDED.recipient_label,
  recipient_address = EXCLUDED.recipient_address,
  network_type = EXCLUDED.network_type,
  remarks = EXCLUDED.remarks,
  status = EXCLUDED.status,
  updated_at = EXCLUDED.updated_at,
  removed_at = EXCLUDED.removed_at;

WITH generated_transactions AS (
  SELECT
    n,
    ((n - 1) % 40) + 1 AS user_no,
    ('63000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS transaction_id
  FROM generate_series(1, 160) AS n
)
INSERT INTO users.transaction_records (transaction_id, wallet_profile_id, submitted_by_user_id, amount, network_type, transaction_hash, recipient_address, transaction_timestamp, source_type, transaction_status, created_at, updated_at)
SELECT
  transaction_id,
  ('61000000-0000-0000-0000-' || lpad(to_hex(user_no), 12, '0'))::uuid,
  ('60000000-0000-0000-0000-' || lpad(to_hex(user_no), 12, '0'))::uuid,
  ((n * 137) % 25000 + 25)::numeric(18, 8),
  CASE WHEN n % 2 = 0 THEN 'HOLESKY'::users.network_type ELSE 'SEPOLIA'::users.network_type END,
  '0x' || lpad(to_hex(900000 + n), 64, '0'),
  '0x' || lpad(to_hex(950000 + n), 40, '0'),
  ('2026-06-01 08:00:00+00'::timestamptz + make_interval(hours => n * 3)),
  CASE WHEN n % 5 = 0 THEN 'BLOCK_EXPLORER_IMPORT'::users.transaction_source_type ELSE 'MANUAL'::users.transaction_source_type END,
  CASE
    WHEN n % 17 = 0 THEN 'REJECTED'::users.transaction_status
    WHEN n % 11 = 0 THEN 'FLAGGED'::users.transaction_status
    WHEN n % 7 = 0 THEN 'PENDING_APPROVAL'::users.transaction_status
    WHEN n % 3 = 0 THEN 'SUBMITTED'::users.transaction_status
    ELSE 'APPROVED'::users.transaction_status
  END,
  ('2026-06-01 08:00:00+00'::timestamptz + make_interval(hours => n * 3)),
  ('2026-06-01 08:15:00+00'::timestamptz + make_interval(hours => n * 3))
FROM generated_transactions
ON CONFLICT (transaction_id) DO UPDATE SET
  amount = EXCLUDED.amount,
  network_type = EXCLUDED.network_type,
  transaction_hash = EXCLUDED.transaction_hash,
  recipient_address = EXCLUDED.recipient_address,
  transaction_timestamp = EXCLUDED.transaction_timestamp,
  source_type = EXCLUDED.source_type,
  transaction_status = EXCLUDED.transaction_status,
  updated_at = EXCLUDED.updated_at;

WITH generated_risk AS (
  SELECT
    n,
    ('64000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS risk_evaluation_id,
    ('63000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS transaction_id
  FROM generate_series(1, 160) AS n
)
INSERT INTO users.risk_evaluation (risk_evaluation_id, transaction_id, risk_level, risk_score, rule_version, reason_summary, threshold_snapshot, is_current, evaluated_at)
SELECT
  risk_evaluation_id,
  transaction_id,
  CASE
    WHEN n % 19 = 0 THEN 'CRITICAL'::users.risk_level
    WHEN n % 7 = 0 OR n % 11 = 0 THEN 'HIGH'::users.risk_level
    WHEN n % 5 = 0 THEN 'MEDIUM'::users.risk_level
    ELSE 'LOW'::users.risk_level
  END,
  CASE
    WHEN n % 19 = 0 THEN 96.00
    WHEN n % 7 = 0 OR n % 11 = 0 THEN 84.00
    WHEN n % 5 = 0 THEN 57.00
    ELSE 18.00
  END,
  'demo-2026.06',
  CASE
    WHEN n % 19 = 0 THEN 'Critical threshold breached by unusual transfer pattern.'
    WHEN n % 7 = 0 OR n % 11 = 0 THEN 'High-risk transaction requires explicit review.'
    WHEN n % 5 = 0 THEN 'Medium-risk transaction imported from block explorer.'
    ELSE 'Low-risk transaction within normal operating limits.'
  END,
  jsonb_build_object('highValueThreshold', 10000, 'velocityWindowHours', 24),
  true,
  ('2026-06-01 08:05:00+00'::timestamptz + make_interval(hours => n * 3))
FROM generated_risk
ON CONFLICT (risk_evaluation_id) DO UPDATE SET
  risk_level = EXCLUDED.risk_level,
  risk_score = EXCLUDED.risk_score,
  reason_summary = EXCLUDED.reason_summary,
  threshold_snapshot = EXCLUDED.threshold_snapshot,
  is_current = EXCLUDED.is_current,
  evaluated_at = EXCLUDED.evaluated_at;

WITH generated_notifications AS (
  SELECT
    n,
    ((n - 1) % 40) + 1 AS user_no,
    ('65000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid AS notification_id
  FROM generate_series(1, 80) AS n
)
INSERT INTO users.notifications (notification_id, user_id, related_transaction_id, related_wallet_profile_id, event_type, channel, title, masked_message, delivery_status, retry_count, created_at, sent_at, read_at)
SELECT
  notification_id,
  ('60000000-0000-0000-0000-' || lpad(to_hex(user_no), 12, '0'))::uuid,
  CASE WHEN n % 4 <> 0 THEN ('63000000-0000-0000-0000-' || lpad(to_hex(n), 12, '0'))::uuid ELSE NULL END,
  CASE WHEN n % 4 = 0 THEN ('61000000-0000-0000-0000-' || lpad(to_hex(user_no), 12, '0'))::uuid ELSE NULL END,
  CASE
    WHEN n % 13 = 0 THEN 'LOGIN_FAILURE'::users.notification_event_type
    WHEN n % 7 = 0 THEN 'HIGH_RISK_TRANSACTION'::users.notification_event_type
    WHEN n % 5 = 0 THEN 'TRANSACTION_APPROVED'::users.notification_event_type
    WHEN n % 4 = 0 THEN 'WALLET_VERIFIED'::users.notification_event_type
    ELSE 'TRANSACTION_SUBMITTED'::users.notification_event_type
  END,
  CASE WHEN n % 6 = 0 THEN 'EMAIL'::users.notification_channel ELSE 'WEB'::users.notification_channel END,
  CASE
    WHEN n % 13 = 0 THEN 'Login attempt blocked'
    WHEN n % 7 = 0 THEN 'High-risk transaction needs review'
    WHEN n % 5 = 0 THEN 'Transaction approved'
    WHEN n % 4 = 0 THEN 'Wallet verification updated'
    ELSE 'Transaction submitted'
  END,
  format('Seed notification %s generated for dashboard and table testing.', n),
  CASE WHEN n % 17 = 0 THEN 'FAILED'::users.delivery_status ELSE 'SENT'::users.delivery_status END,
  CASE WHEN n % 17 = 0 THEN 2 ELSE 0 END,
  ('2026-06-10 08:00:00+00'::timestamptz + make_interval(hours => n)),
  CASE WHEN n % 17 = 0 THEN NULL ELSE ('2026-06-10 08:01:00+00'::timestamptz + make_interval(hours => n)) END,
  CASE WHEN n % 3 = 0 THEN ('2026-06-10 09:00:00+00'::timestamptz + make_interval(hours => n)) ELSE NULL END
FROM generated_notifications
ON CONFLICT (notification_id) DO UPDATE SET
  event_type = EXCLUDED.event_type,
  channel = EXCLUDED.channel,
  title = EXCLUDED.title,
  masked_message = EXCLUDED.masked_message,
  delivery_status = EXCLUDED.delivery_status,
  retry_count = EXCLUDED.retry_count,
  sent_at = EXCLUDED.sent_at,
  read_at = EXCLUDED.read_at;
