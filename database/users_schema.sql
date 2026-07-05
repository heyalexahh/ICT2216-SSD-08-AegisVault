CREATE SCHEMA IF NOT EXISTS users;

CREATE TYPE users.user_role AS ENUM (
	'USER',
	'ADMINISTRATOR',
	'AUDITOR'
);

CREATE TYPE users.account_status AS ENUM (
	'PENDING_VERIFICATION',
	'ACTIVE',
	'LOCKED',
	'DISABLED'
);

CREATE TYPE users.client_type AS ENUM (
	'WEB'
);

CREATE TYPE users.recovery_code_type AS ENUM (
	'EMAIL_OTP',
	'BACKUP_CODE'
);

CREATE TYPE users.reauth_purpose AS ENUM (
	'HIGH_RISK_TRANSACTION_APPROVAL',
	'PASSWORD_CHANGE',
	'TOTP_REGENERATION'
);

CREATE TYPE users.severity_level AS ENUM (
	'LOW',
	'MEDIUM',
	'HIGH',
	'CRITICAL'
);

CREATE TYPE users.challenge_status AS ENUM (
	'PENDING',
	'VERIFIED',
	'FAILED',
	'EXPIRED'
);

CREATE TYPE users.notification_event_type AS ENUM (
	'LOGIN_FAILURE',
	'ACCOUNT_RECOVERY',
	'PASSWORD_CHANGED',
	'TOTP_REGENERATED',
	'TRUSTED_RECIPIENT_ADDED',
	'TRUSTED_RECIPIENT_REMOVED',
	'WALLET_VERIFIED',
	'TRANSACTION_SUBMITTED',
	'HIGH_RISK_TRANSACTION',
	'TRANSACTION_APPROVED',
	'RISK_PARAMETER_UPDATED',
	'ACCOUNT_RECOVERY_COMPLETED',
	'TOTP_CHANGED',
	'HIGH_RISK_TRANSACTION_DETECTED',
	'HIGH_RISK_TRANSACTION_APPROVED',
	'HIGH_RISK_TRANSACTION_REJECTED',
	'AUDIT_VERIFICATION_FAILED',
	'AUDIT_VERIFICATION_COMPLETED'
);

CREATE TYPE users.notification_channel AS ENUM (
	'WEB',
	'EMAIL'
);

CREATE TYPE users.delivery_status AS ENUM (
	'PENDING',
	'SENT',
	'FAILED'
);

CREATE TYPE users.scope_type AS ENUM (
	'IP',
	'ACCOUNT',
	'EMAIL',
	'USER'
);

CREATE TYPE users.action_type AS ENUM (
	'LOGIN',
	'TOTP_VERIFY',
	'ACCOUNT_RECOVERY',
	'REGISTER',
	'AUDIT_EXPORT',
	'TRANSACTION_SUBMIT'
);

CREATE TYPE users.risk_parameter_data_type AS ENUM (
	'INTEGER',
	'DECIMAL',
	'BOOLEAN',
	'STRING',
	'DURATION'
);

CREATE TYPE users.network_type AS ENUM (
	'SEPOLIA',
	'HOLESKY'
);

CREATE TYPE users.recipient_status AS ENUM (
	'ACTIVE',
	'REMOVED',
	'DISABLED'
);

CREATE TYPE users.wallet_ownership_status AS ENUM (
	'UNVERIFIED',
	'VERIFIED',
	'FAILED',
	'REVOKED'
);

CREATE TYPE users.import_status AS ENUM (
	'PENDING',
	'IN_PROGRESS',
	'COMPLETED',
	'FAILED'
);

CREATE TYPE users.transaction_source_type AS ENUM (
	'MANUAL',
	'BLOCK_EXPLORER_IMPORT'
);

CREATE TYPE users.transaction_status AS ENUM (
	'SUBMITTED',
	'PENDING_APPROVAL',
	'APPROVED',
	'REJECTED',
	'FLAGGED'
);

CREATE TYPE users.risk_level AS ENUM (
	'LOW',
	'MEDIUM',
	'HIGH',
	'CRITICAL'
);

CREATE TYPE users.approval_status AS ENUM (
	'PENDING',
	'APPROVED',
	'REJECTED',
	'EXPIRED'
);


CREATE TABLE users.user_account (
	user_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	email VARCHAR(255) NOT NULL UNIQUE,
	display_name VARCHAR(255),
	role users.user_role NOT NULL,
	account_status users.account_status NOT NULL,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	last_login_at TIMESTAMPTZ
);

CREATE TABLE users.user_credentials (
	credential_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL UNIQUE,
	password_hash VARCHAR(255) NOT NULL,
	totp_secret_encrypted VARCHAR(255),
	totp_enabled BOOLEAN NOT NULL DEFAULT false,
	failed_login_count INT NOT NULL DEFAULT 0,
	locked_until TIMESTAMPTZ,
	password_changed_at TIMESTAMPTZ,
	totp_rotated_at TIMESTAMPTZ,

	CONSTRAINT fk_user_credentials_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.user_sessions (
	session_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	jwt_id VARCHAR(255),
	token_hash VARCHAR(255) NOT NULL,
	client_type users.client_type NOT NULL,
	ip_address INET,
	user_agent VARCHAR(500),
	issued_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	expires_at TIMESTAMPTZ NOT NULL,
	revoked_at TIMESTAMPTZ,
	last_reauth_at TIMESTAMPTZ,

	CONSTRAINT fk_user_sessions_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.recovery_codes (
	recovery_code_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	code_type users.recovery_code_type NOT NULL,
	code_hash VARCHAR(255) NOT NULL,
	expires_at TIMESTAMPTZ,
	consumed_at TIMESTAMPTZ,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_recovery_codes_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.rate_limit_counters (
	rate_limit_counter_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID,
	scope_type users.scope_type NOT NULL,
	scope_key VARCHAR(255),
	action_type users.action_type NOT NULL,
	attempt_count INT NOT NULL DEFAULT 0,
	window_start_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	expires_at TIMESTAMPTZ NOT NULL,
	last_attempt_at TIMESTAMPTZ,

	CONSTRAINT fk_rate_limit_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.wallet_profiles (
	wallet_profile_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	wallet_label VARCHAR(255) NOT NULL,
	wallet_address VARCHAR(255) NOT NULL,
	network_type users.network_type NOT NULL,
	metadata JSONB,
	ownership_status users.wallet_ownership_status NOT NULL DEFAULT 'UNVERIFIED',
	is_active BOOLEAN NOT NULL DEFAULT true,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	deactivated_at TIMESTAMPTZ,

	CONSTRAINT fk_wallet_profiles_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.wallet_verification_challenges (
	challenge_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	wallet_profile_id UUID NOT NULL,
	challenge_nonce_hash VARCHAR(255) NOT NULL,
	signed_message_hash VARCHAR(255),
	signature VARCHAR(500),
	recovered_address VARCHAR(255),
	status users.challenge_status NOT NULL DEFAULT 'PENDING',
	issued_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	expires_at TIMESTAMPTZ NOT NULL,
	verified_at TIMESTAMPTZ,

	CONSTRAINT fk_wallet_verification_wallet
		FOREIGN KEY (wallet_profile_id)
		REFERENCES users.wallet_profiles(wallet_profile_id)
		ON DELETE CASCADE
);

CREATE TABLE users.trusted_recipients (
	trusted_recipient_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	recipient_label VARCHAR(255) NOT NULL,
	recipient_address VARCHAR(255) NOT NULL,
	network_type users.network_type NOT NULL,
	remarks TEXT,
	status users.recipient_status NOT NULL DEFAULT 'ACTIVE',
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	removed_at TIMESTAMPTZ,

	CONSTRAINT fk_trusted_recipients_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE
);

CREATE TABLE users.system_risk_parameters (
	parameter_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	parameter_code VARCHAR(100) NOT NULL UNIQUE,
	parameter_name VARCHAR(255) NOT NULL,
	default_value VARCHAR(255),
	min_value VARCHAR(255),
	max_value VARCHAR(255),
	data_type users.risk_parameter_data_type NOT NULL,
	updated_by_admin_id UUID,
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_system_risk_parameters_admin
		FOREIGN KEY (updated_by_admin_id)
		REFERENCES users.user_account(user_id)
		ON DELETE SET NULL
);

CREATE TABLE users.user_risk_thresholds (
	threshold_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	parameter_id UUID NOT NULL,
	threshold_value VARCHAR(255) NOT NULL,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_user_risk_thresholds_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_user_risk_thresholds_parameter
		FOREIGN KEY (parameter_id)
		REFERENCES users.system_risk_parameters(parameter_id)
		ON DELETE CASCADE,

	CONSTRAINT uq_user_parameter
		UNIQUE (user_id, parameter_id)
);

CREATE TABLE users.block_explorer_import (
	import_batch_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	wallet_profile_id UUID NOT NULL,
	initiated_by_user_id UUID NOT NULL,
	provider_name VARCHAR(255),
	import_status users.import_status NOT NULL DEFAULT 'PENDING',
	imported_count INT NOT NULL DEFAULT 0,
	started_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	completed_at TIMESTAMPTZ,

	CONSTRAINT fk_block_explorer_wallet
		FOREIGN KEY (wallet_profile_id)
		REFERENCES users.wallet_profiles(wallet_profile_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_block_explorer_user
		FOREIGN KEY (initiated_by_user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE RESTRICT
);

CREATE TABLE users.transaction_records (
	transaction_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	wallet_profile_id UUID NOT NULL,
	submitted_by_user_id UUID NOT NULL,
	import_batch_id UUID,
	amount NUMERIC(20, 8) NOT NULL,
	network_type users.network_type NOT NULL,
	transaction_hash VARCHAR(255) UNIQUE,
	recipient_address VARCHAR(255),
	transaction_timestamp TIMESTAMPTZ,
	source_type users.transaction_source_type NOT NULL,
	transaction_status users.transaction_status NOT NULL DEFAULT 'SUBMITTED',
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_transaction_wallet
		FOREIGN KEY (wallet_profile_id)
		REFERENCES users.wallet_profiles(wallet_profile_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_transaction_submitter
		FOREIGN KEY (submitted_by_user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_transaction_import_batch
		FOREIGN KEY (import_batch_id)
		REFERENCES users.block_explorer_import(import_batch_id)
		ON DELETE SET NULL
);

CREATE TABLE users.risk_rule_definitions (
	risk_rule_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	rule_code VARCHAR(100) NOT NULL UNIQUE,
	rule_name VARCHAR(255) NOT NULL,
	rule_description TEXT,
	default_severity users.severity_level,
	is_enabled BOOLEAN NOT NULL DEFAULT true,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE users.risk_evaluation (
	risk_evaluation_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	transaction_id UUID NOT NULL,
	risk_level users.risk_level NOT NULL,
	risk_score NUMERIC(10, 2),
	rule_version VARCHAR(100),
	reason_summary TEXT,
	threshold_snapshot JSONB,
	is_current BOOLEAN NOT NULL DEFAULT true,
	evaluated_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_risk_evaluation_transaction
		FOREIGN KEY (transaction_id)
		REFERENCES users.transaction_records(transaction_id)
		ON DELETE CASCADE
);

CREATE TABLE users.risk_evaluation_rule_results (
	rule_result_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	risk_evaluation_id UUID NOT NULL,
	risk_rule_id UUID NOT NULL,
	matched BOOLEAN NOT NULL DEFAULT false,
	score_contribution NUMERIC(10, 2),
	reason TEXT,

	CONSTRAINT fk_rule_result_evaluation
		FOREIGN KEY (risk_evaluation_id)
		REFERENCES users.risk_evaluation(risk_evaluation_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_rule_result_rule
		FOREIGN KEY (risk_rule_id)
		REFERENCES users.risk_rule_definitions(risk_rule_id)
		ON DELETE CASCADE
);

CREATE TABLE users.reauthentication_challenges (
	reauth_challenge_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	transaction_id UUID,
	challenge_token_hash VARCHAR(255) NOT NULL,
	purpose users.reauth_purpose NOT NULL,
	status users.challenge_status NOT NULL DEFAULT 'PENDING',
	expires_at TIMESTAMPTZ NOT NULL,
	consumed_at TIMESTAMPTZ,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_reauth_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_reauth_transaction
		FOREIGN KEY (transaction_id)
		REFERENCES users.transaction_records(transaction_id)
		ON DELETE CASCADE
);

CREATE TABLE users.transaction_approvals (
	approval_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	transaction_id UUID NOT NULL,
	approved_by_user_id UUID NOT NULL,
	reauth_challenge_id UUID,
	approval_status users.approval_status NOT NULL DEFAULT 'PENDING',
	approval_signature_hash VARCHAR(255),
	approved_at TIMESTAMPTZ,
	expires_at TIMESTAMPTZ,
	remarks TEXT,

	CONSTRAINT fk_transaction_approval_transaction
		FOREIGN KEY (transaction_id)
		REFERENCES users.transaction_records(transaction_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_transaction_approval_user
		FOREIGN KEY (approved_by_user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_transaction_approval_reauth
		FOREIGN KEY (reauth_challenge_id)
		REFERENCES users.reauthentication_challenges(reauth_challenge_id)
		ON DELETE SET NULL
);

CREATE TABLE users.notifications (
	notification_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	user_id UUID NOT NULL,
	related_transaction_id UUID,
	related_wallet_profile_id UUID,
	event_type users.notification_event_type NOT NULL,
	channel users.notification_channel NOT NULL,
	title VARCHAR(255),
	masked_message TEXT,
	delivery_status users.delivery_status NOT NULL DEFAULT 'PENDING',
	retry_count INT NOT NULL DEFAULT 0,
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	sent_at TIMESTAMPTZ,
	failed_at TIMESTAMPTZ,
	read_at TIMESTAMPTZ,

	CONSTRAINT fk_notification_user
		FOREIGN KEY (user_id)
		REFERENCES users.user_account(user_id)
		ON DELETE CASCADE,

	CONSTRAINT fk_notification_transaction
		FOREIGN KEY (related_transaction_id)
		REFERENCES users.transaction_records(transaction_id)
		ON DELETE SET NULL,

	CONSTRAINT fk_notification_wallet
		FOREIGN KEY (related_wallet_profile_id)
		REFERENCES users.wallet_profiles(wallet_profile_id)
		ON DELETE SET NULL
);

CREATE INDEX idx_notifications_user_created_at
	ON users.notifications(user_id, created_at DESC);

CREATE INDEX idx_notifications_user_unread
	ON users.notifications(user_id)
	WHERE read_at IS NULL;

CREATE INDEX idx_notifications_retry_candidates
	ON users.notifications(channel, delivery_status, retry_count, created_at);
