namespace AegisVault.Api.Domain.Entities.Audit;

public enum AuditEventType
{
    LOGIN_FAILURE,
    ACCOUNT_RECOVERY,
    PASSWORD_CHANGED,
    TOTP_REGENERATED,
    TRUSTED_RECIPIENT_ADDED,
    TRUSTED_RECIPIENT_REMOVED,
    WALLET_VERIFIED,
    TRANSACTION_SUBMITTED,
    HIGH_RISK_TRANSACTION,
    TRANSACTION_APPROVED,
    RISK_PARAMETER_UPDATED
}

public enum AuditSeverity
{
    LOW,
    MEDIUM,
    HIGH,
    CRITICAL
}

public enum AuditTargetType
{
    USER_ACCOUNT,
    WALLET_PROFILE,
    TRUSTED_RECIPIENT,
    TRANSACTION_RECORD,
    RISK_PARAMETER,
    AUDIT_LOG,
    AUDIT_EXPORT,
    AUDIT_CHAIN,
    SESSION,
    SYSTEM
}

public enum AuditExportFormat
{
    CSV,
    JSON
}

public enum AuditExportStatus
{
    PENDING,
    COMPLETED,
    FAILED
}
