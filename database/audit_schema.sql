CREATE SCHEMA IF NOT EXISTS audit;

CREATE TYPE audit.event_type AS ENUM (
	'LOGIN_SUCCESS',
	'LOGIN_FAILURE',
	'ACCOUNT_LOCKOUT',
	'ACCOUNT_RECOVERY',
	'PASSWORD_CHANGED',
	'TOTP_REGENERATED',
	'SESSION_CREATED',
	'SESSION_REVOKED',
	'WALLET_CREATED',
	'WALLET_UPDATED',
	'WALLET_DEACTIVATED',
	'WALLET_VERIFIED',
	'TRUSTED_RECIPIENT_ADDED',
	'TRUSTED_RECIPIENT_UPDATED',
	'TRUSTED_RECIPIENT_REMOVED',
	'TRANSACTION_SUBMITTED',
	'TRANSACTION_STATUS_CHANGED',
	'RISK_EVALUATION_COMPLETED',
	'TRANSACTION_STATUS_CHANGED',
	'RISK_EVALUATION_COMPLETED',
	'HIGH_RISK_TRANSACTION',
	'TRANSACTION_APPROVAL_ATTEMPTED',
	'TRANSACTION_APPROVAL_ATTEMPTED',
	'TRANSACTION_APPROVED',
	'TRANSACTION_REJECTED',
	'RISK_PARAMETER_UPDATED',
	'AUDIT_LOG_VIEWED',
	'AUDIT_EXPORT_REQUESTED',
	'AUDIT_EXPORT_COMPLETED',
	'AUDIT_EXPORT_FAILED',
	'AUDIT_EXPORT_DOWNLOADED',
	'AUDIT_VERIFICATION_REQUESTED',
	'AUDIT_VERIFICATION_COMPLETED',
	'AUDIT_ANCHOR_CREATED',
	'ADMIN_ACCOUNT_DISABLED',
	'ADMIN_ACCOUNT_ENABLED',
	'ADMIN_ACCOUNT_UNLOCKED',
	'ADMIN_PASSWORD_RESET_FORCED',
	'ADMIN_ACTION'
);

CREATE TYPE audit.severity AS ENUM (
	'LOW',
	'MEDIUM',
	'HIGH',
	'CRITICAL'
);

CREATE TYPE audit.target_type AS ENUM (
	'USER_ACCOUNT',
	'WALLET_PROFILE',
	'TRUSTED_RECIPIENT',
	'TRANSACTION_RECORD',
	'RISK_PARAMETER',
	'AUDIT_LOG',
	'AUDIT_EXPORT',
	'AUDIT_CHAIN',
	'SESSION',
	'SYSTEM'
);

CREATE TYPE audit.export_format AS ENUM (
	'CSV',
	'JSON'
);

CREATE TYPE audit.export_status AS ENUM (
	'PENDING',
	'COMPLETED',
	'FAILED'
);

CREATE TYPE audit.verification_result AS ENUM (
	'PENDING',
	'VALID',
	'INVALID_HASH',
	'INVALID_SIGNATURE',
	'BROKEN_PREVIOUS_HASH',
	'MISSING_SEQUENCE',
	'INVALID_ANCHOR',
	'INCOMPLETE_RANGE',
	'VERIFICATION_ERROR'
);

CREATE TABLE audit.audit_anchor (
	anchor_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	anchor_height BIGINT NOT NULL,
	anchor_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	first_sequence_no BIGINT NOT NULL,
	last_sequence_no BIGINT NOT NULL,
	audit_tip_hash CHAR(64) NOT NULL,
	anchor_root_hash CHAR(64) NOT NULL,
	anchor_hash CHAR(64) NOT NULL,
	prev_anchor_hash CHAR(64),
	pow_nonce BIGINT,
	difficulty_bits INT,
	start_audit_log_id UUID,
	end_audit_log_id UUID,

	CONSTRAINT uq_audit_anchor_height UNIQUE (anchor_height),
	CONSTRAINT uq_audit_anchor_range UNIQUE (first_sequence_no, last_sequence_no),
	CONSTRAINT uq_audit_anchor_hash UNIQUE (anchor_hash),
	CONSTRAINT ck_audit_anchor_range CHECK (first_sequence_no <= last_sequence_no)
);

CREATE TABLE audit.audit_log (
	audit_log_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	sequence_no BIGINT NOT NULL,
	anchor_id UUID,
	actor_id UUID NOT NULL,
	actor_role VARCHAR(50),
	event_description VARCHAR(500) NOT NULL,
	event_type audit.event_type NOT NULL,
	severity audit.severity NOT NULL,
	target_type audit.target_type,
	target_id UUID,
	payload_hash CHAR(64),
	current_hash CHAR(64) NOT NULL,
	previous_hash CHAR(64),
	ed25519_signature BYTEA NOT NULL,
	signing_key_id VARCHAR(100) NOT NULL,
	source_ip INET,
	source_ip_hash CHAR(64),
	user_agent_hash CHAR(64),
	timestamp TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT uq_audit_log_sequence_no UNIQUE (sequence_no),
	CONSTRAINT uq_audit_log_current_hash UNIQUE (current_hash),
	CONSTRAINT fk_audit_log_anchor
		FOREIGN KEY (anchor_id)
		REFERENCES audit.audit_anchor(anchor_id)
		ON DELETE SET NULL
);

ALTER TABLE audit.audit_anchor
	ADD CONSTRAINT fk_audit_anchor_start_log
		FOREIGN KEY (start_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE SET NULL,
	ADD CONSTRAINT fk_audit_anchor_end_log
		FOREIGN KEY (end_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE SET NULL;

CREATE TABLE audit.audit_log_reviews (
	review_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	audit_log_id UUID NOT NULL,
	reviewed_by_auditor_id UUID NOT NULL,
	reviewed_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	review_status VARCHAR(50) NOT NULL DEFAULT 'REVIEWED',
	notes VARCHAR(500),

	CONSTRAINT uq_audit_log_reviews_auditor UNIQUE (audit_log_id, reviewed_by_auditor_id),
	CONSTRAINT fk_audit_log_reviews_log
		FOREIGN KEY (audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT
);

CREATE TABLE audit.audit_export (
	export_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	start_audit_log_id UUID,
	end_audit_log_id UUID,
	first_sequence_no BIGINT,
	last_sequence_no BIGINT,
	export_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	exported_by_auditor_id UUID NOT NULL,
	filter_hash CHAR(64),
	purpose VARCHAR(120) NOT NULL DEFAULT 'Audit evidence export',
	case_ref VARCHAR(80),
	filter_json JSONB NOT NULL DEFAULT '{}'::jsonb,
	entry_count INT NOT NULL DEFAULT 0,
	signature_count INT NOT NULL DEFAULT 0,
	anchor_count INT NOT NULL DEFAULT 0,
	export_file_hash CHAR(64) NOT NULL,
	export_signature VARCHAR(256),
	export_format audit.export_format NOT NULL,
	export_status audit.export_status NOT NULL DEFAULT 'PENDING',
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	completed_at TIMESTAMPTZ,
	expires_at TIMESTAMPTZ,
	failure_reason VARCHAR(500),

	CONSTRAINT fk_audit_export_start_log
		FOREIGN KEY (start_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_audit_export_end_log
		FOREIGN KEY (end_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT ck_audit_export_range CHECK (
		first_sequence_no IS NULL
		OR last_sequence_no IS NULL
		OR first_sequence_no <= last_sequence_no
	)
);

CREATE TABLE audit.audit_verification (
	verification_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	start_audit_log_id UUID,
	end_audit_log_id UUID,
	first_sequence_no BIGINT,
	last_sequence_no BIGINT,
	verification_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	verified_by_auditor_id UUID NOT NULL,
	verification_result audit.verification_result NOT NULL DEFAULT 'PENDING',
	checked_log_count INT,
	failed_sequence_no BIGINT,
	report_hash CHAR(64),
	remarks VARCHAR(500),
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
	completed_at TIMESTAMPTZ,

	CONSTRAINT fk_audit_verification_start_log
		FOREIGN KEY (start_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_audit_verification_end_log
		FOREIGN KEY (end_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT ck_audit_verification_range CHECK (
		first_sequence_no IS NULL
		OR last_sequence_no IS NULL
		OR first_sequence_no <= last_sequence_no
	)
);

CREATE INDEX idx_audit_log_timestamp ON audit.audit_log(timestamp);
CREATE INDEX idx_audit_log_actor ON audit.audit_log(actor_id);
CREATE INDEX idx_audit_log_event_type ON audit.audit_log(event_type);
CREATE INDEX idx_audit_log_severity ON audit.audit_log(severity);
CREATE INDEX idx_audit_log_target_type ON audit.audit_log(target_type);
CREATE INDEX idx_audit_log_range ON audit.audit_log(sequence_no, timestamp);

CREATE INDEX idx_audit_anchor_range ON audit.audit_anchor(first_sequence_no, last_sequence_no);
CREATE INDEX idx_audit_export_auditor ON audit.audit_export(exported_by_auditor_id);
CREATE INDEX idx_audit_export_status ON audit.audit_export(export_status);
CREATE INDEX idx_audit_export_range ON audit.audit_export(first_sequence_no, last_sequence_no);
CREATE INDEX idx_audit_verification_auditor ON audit.audit_verification(verified_by_auditor_id);
CREATE INDEX idx_audit_verification_result ON audit.audit_verification(verification_result);
CREATE INDEX idx_audit_verification_range ON audit.audit_verification(first_sequence_no, last_sequence_no);
