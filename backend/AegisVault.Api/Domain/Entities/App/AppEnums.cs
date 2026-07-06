using NpgsqlTypes;

namespace AegisVault.Api.Domain.Entities.App;

public enum UserRole { [PgName("USER")] USER, [PgName("ADMINISTRATOR")] ADMINISTRATOR, [PgName("AUDITOR")] AUDITOR }
public enum AccountStatus { [PgName("PENDING_VERIFICATION")] PENDING_VERIFICATION, [PgName("ACTIVE")] ACTIVE, [PgName("LOCKED")] LOCKED, [PgName("DISABLED")] DISABLED }
public enum ClientType { [PgName("WEB")] WEB }
public enum RecoveryCodeType { [PgName("EMAIL_OTP")] EMAIL_OTP, [PgName("BACKUP_CODE")] BACKUP_CODE }
public enum ReauthPurpose { [PgName("HIGH_RISK_TRANSACTION_APPROVAL")] HIGH_RISK_TRANSACTION_APPROVAL, [PgName("PASSWORD_CHANGE")] PASSWORD_CHANGE, [PgName("TOTP_REGENERATION")] TOTP_REGENERATION }
public enum SeverityLevel { [PgName("LOW")] LOW, [PgName("MEDIUM")] MEDIUM, [PgName("HIGH")] HIGH, [PgName("CRITICAL")] CRITICAL }
public enum ChallengeStatus { [PgName("PENDING")] PENDING, [PgName("VERIFIED")] VERIFIED, [PgName("FAILED")] FAILED, [PgName("EXPIRED")] EXPIRED }
public enum NotificationEventType { [PgName("LOGIN_FAILURE")] LOGIN_FAILURE, [PgName("ACCOUNT_RECOVERY")] ACCOUNT_RECOVERY, [PgName("PASSWORD_CHANGED")] PASSWORD_CHANGED, [PgName("TOTP_REGENERATED")] TOTP_REGENERATED, [PgName("TRUSTED_RECIPIENT_ADDED")] TRUSTED_RECIPIENT_ADDED, [PgName("TRUSTED_RECIPIENT_REMOVED")] TRUSTED_RECIPIENT_REMOVED, [PgName("WALLET_VERIFIED")] WALLET_VERIFIED, [PgName("TRANSACTION_SUBMITTED")] TRANSACTION_SUBMITTED, [PgName("HIGH_RISK_TRANSACTION")] HIGH_RISK_TRANSACTION, [PgName("TRANSACTION_APPROVED")] TRANSACTION_APPROVED, [PgName("RISK_PARAMETER_UPDATED")] RISK_PARAMETER_UPDATED, [PgName("SECURITY_ALERT")] SECURITY_ALERT }
public enum NotificationChannel { [PgName("WEB")] WEB, [PgName("EMAIL")] EMAIL }
public enum DeliveryStatus { [PgName("PENDING")] PENDING, [PgName("SENT")] SENT, [PgName("FAILED")] FAILED }
public enum ScopeType { [PgName("IP")] IP, [PgName("ACCOUNT")] ACCOUNT, [PgName("EMAIL")] EMAIL, [PgName("USER")] USER }
public enum ActionType { [PgName("LOGIN")] LOGIN, [PgName("TOTP_VERIFY")] TOTP_VERIFY, [PgName("ACCOUNT_RECOVERY")] ACCOUNT_RECOVERY, [PgName("REGISTER")] REGISTER, [PgName("AUDIT_EXPORT")] AUDIT_EXPORT, [PgName("TRANSACTION_SUBMIT")] TRANSACTION_SUBMIT, [PgName("TRUSTED_RECIPIENT_ADD")] TRUSTED_RECIPIENT_ADD }
public enum RiskParameterDataType { [PgName("INTEGER")] INTEGER, [PgName("DECIMAL")] DECIMAL, [PgName("BOOLEAN")] BOOLEAN, [PgName("STRING")] STRING, [PgName("DURATION")] DURATION }
public enum NetworkType { [PgName("SEPOLIA")] SEPOLIA, [PgName("HOLESKY")] HOLESKY }
public enum RecipientStatus { [PgName("ACTIVE")] ACTIVE, [PgName("REMOVED")] REMOVED, [PgName("DISABLED")] DISABLED }
public enum WalletOwnershipStatus { [PgName("UNVERIFIED")] UNVERIFIED, [PgName("VERIFIED")] VERIFIED, [PgName("FAILED")] FAILED, [PgName("REVOKED")] REVOKED }
public enum ImportStatus { [PgName("PENDING")] PENDING, [PgName("IN_PROGRESS")] IN_PROGRESS, [PgName("COMPLETED")] COMPLETED, [PgName("FAILED")] FAILED }
public enum TransactionSourceType { [PgName("MANUAL")] MANUAL, [PgName("BLOCK_EXPLORER_IMPORT")] BLOCK_EXPLORER_IMPORT }
public enum TransactionStatus { [PgName("SUBMITTED")] SUBMITTED, [PgName("PENDING_APPROVAL")] PENDING_APPROVAL, [PgName("APPROVED")] APPROVED, [PgName("REJECTED")] REJECTED, [PgName("FLAGGED")] FLAGGED }
public enum RiskLevel { [PgName("LOW")] LOW, [PgName("MEDIUM")] MEDIUM, [PgName("HIGH")] HIGH, [PgName("CRITICAL")] CRITICAL }
public enum ApprovalStatus { [PgName("PENDING")] PENDING, [PgName("APPROVED")] APPROVED, [PgName("REJECTED")] REJECTED, [PgName("EXPIRED")] EXPIRED }
