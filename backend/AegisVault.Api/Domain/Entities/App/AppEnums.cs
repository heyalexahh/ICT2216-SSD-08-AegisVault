namespace AegisVault.Api.Domain.Entities.App;

public enum UserRole { USER, ADMINISTRATOR, AUDITOR }
public enum AccountStatus { PENDING_VERIFICATION, ACTIVE, LOCKED, DISABLED }
public enum ClientType { WEB }
public enum RecoveryCodeType { EMAIL_OTP, BACKUP_CODE }
public enum ReauthPurpose { HIGH_RISK_TRANSACTION_APPROVAL, PASSWORD_CHANGE, TOTP_REGENERATION }
public enum SeverityLevel { LOW, MEDIUM, HIGH, CRITICAL }
public enum ChallengeStatus { PENDING, VERIFIED, FAILED, EXPIRED }
public enum NotificationEventType { LOGIN_FAILURE, ACCOUNT_RECOVERY, PASSWORD_CHANGED, TOTP_REGENERATED, TRUSTED_RECIPIENT_ADDED, TRUSTED_RECIPIENT_REMOVED, WALLET_VERIFIED, TRANSACTION_SUBMITTED, HIGH_RISK_TRANSACTION, TRANSACTION_APPROVED, RISK_PARAMETER_UPDATED }
public enum NotificationChannel { IN_WEB, EMAIL }
public enum DeliveryStatus { PENDING, SENT, FAILED }
public enum ScopeType { IP, ACCOUNT, EMAIL, USER }
public enum ActionType { LOGIN, TOTP_VERIFY, ACCOUNT_RECOVERY, REGISTER, AUDIT_EXPORT, TRANSACTION_SUBMIT }
public enum RiskParameterDataType { INTEGER, DECIMAL, BOOLEAN, STRING, DURATION }
public enum NetworkType { SEPOLIA, HOLESKY }
public enum RecipientStatus { ACTIVE, REMOVED, DISABLED }
public enum WalletOwnershipStatus { UNVERIFIED, VERIFIED, FAILED, REVOKED }
public enum ImportStatus { PENDING, IN_PROGRESS, COMPLETED, FAILED }
public enum TransactionSourceType { MANUAL, BLOCK_EXPLORER_IMPORT }
public enum TransactionStatus { SUBMITTED, PENDING_APPROVAL, APPROVED, REJECTED, FLAGGED }
public enum RiskLevel { LOW, MEDIUM, HIGH, CRITICAL }
public enum ApprovalStatus { PENDING, APPROVED, REJECTED, EXPIRED }
