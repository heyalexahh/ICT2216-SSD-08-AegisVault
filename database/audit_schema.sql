CREATE SCHEMA IF NOT EXISTS audit;

CREATE TYPE audit.event_type AS ENUM (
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
	'RISK_PARAMETER_UPDATED'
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


CREATE TABLE audit.audit_anchor (
	anchor_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	anchor_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	anchor_root_hash CHAR(64) NOT NULL,
	anchor_hash CHAR(64) NOT NULL,
	prev_anchor_hash CHAR(64),
	pow_nonce BIGINT,
	difficulty_bits INT,
	start_audit_log_id UUID,
	end_audit_log_id UUID
);

CREATE TABLE audit.audit_log (
	audit_log_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	anchor_id UUID NOT NULL,
	actor_id UUID NOT NULL,
	actor_role VARCHAR(50),
	event_description VARCHAR(500),
	event_type audit.event_type NOT NULL,
	severity audit.severity NOT NULL,
	target_type audit.target_type,
	target_id UUID,
	current_hash CHAR(64) NOT NULL UNIQUE,
	previous_hash CHAR(64),
	ed25519_signature BYTEA NOT NULL,
	source_ip INET,
	timestamp TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_audit_log_anchor
		FOREIGN KEY (anchor_id)
		REFERENCES audit.audit_anchor(anchor_id)
		ON DELETE RESTRICT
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

CREATE TABLE audit.audit_export (
	export_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	start_audit_log_id UUID NOT NULL,
	end_audit_log_id UUID NOT NULL,
	export_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	exported_by_auditor_id UUID NOT NULL,
	export_file_hash CHAR(64) NOT NULL,
	export_format audit.export_format NOT NULL,
	export_status audit.export_status NOT NULL DEFAULT 'PENDING',
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_audit_export_start_log
		FOREIGN KEY (start_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_audit_export_end_log
		FOREIGN KEY (end_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT
);

CREATE TABLE audit.audit_verification (
	verification_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
	start_audit_log_id UUID NOT NULL,
	end_audit_log_id UUID NOT NULL,
	verification_time TIMESTAMPTZ NOT NULL DEFAULT now(),
	verified_by_auditor_id UUID NOT NULL,
	verification_result VARCHAR(50),
	checked_log_count INT,
	remarks VARCHAR(500),
	created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

	CONSTRAINT fk_audit_verification_start_log
		FOREIGN KEY (start_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT,

	CONSTRAINT fk_audit_verification_end_log
		FOREIGN KEY (end_audit_log_id)
		REFERENCES audit.audit_log(audit_log_id)
		ON DELETE RESTRICT
);
