import { NotificationCategory, RiskLevel, SeverityLevel, type AppNotification, type AuditEvent, type TransactionRecord, type TrustedRecipient, type WalletProfile, Role } from "../types/domain";

export const wallets: WalletProfile[] = [
  { id: "wal-1", label: "Ledger Main", maskedAddress: "0x7f3a...4c2e", network: "Ethereum", status: "Active", verificationStatus: "Verified", lastActivity: "2h ago", description: "Primary hardware wallet" },
  { id: "wal-2", label: "Cold Storage A", maskedAddress: "bc1q...7xp9", network: "Bitcoin", status: "Active", verificationStatus: "Verified", lastActivity: "1d ago" },
  { id: "wal-3", label: "Hot Wallet", maskedAddress: "0x3b1d...a8f0", network: "Ethereum", status: "Active", verificationStatus: "Pending", lastActivity: "3d ago" },
  { id: "wal-4", label: "Archive Wallet", maskedAddress: "TQ9s...19aa", network: "Tron", status: "Inactive", verificationStatus: "Unverified", lastActivity: "30d ago" },
];

export const recipients: TrustedRecipient[] = [
  { id: "rec-1", label: "Payroll Vendor", address: "0x9e2c00000000000000000000000000000000b3a1", maskedAddress: "0x9e2c...b3a1", network: "Ethereum", dateAdded: "2026-06-10", remarks: "Monthly vendor payments" },
  { id: "rec-2", label: "Savings Address", address: "0x8a4d00000000000000000000000000000000c8e2", maskedAddress: "0x8a4d...c8e2", network: "Ethereum", dateAdded: "2026-05-22", remarks: "Self-owned cold wallet" },
  { id: "rec-3", label: "Operations Wallet", address: "0xf12a0000000000000000000000000000000093bc", maskedAddress: "0xf12a...93bc", network: "Ethereum", dateAdded: "2026-04-18", remarks: "Operational transfers" },
];

export const transactions: TransactionRecord[] = [
  { id: "tx-1", date: "25 Jun - 14:23", wallet: "Ledger Main", recipient: "0x7f3a...4c2e", amount: "2.340 ETH", network: "Ethereum", risk: RiskLevel.Low, approvalStatus: "Successful", source: "Manual", hash: "0xabcd...9121" },
  { id: "tx-2", date: "25 Jun - 11:07", wallet: "Cold Storage A", recipient: "bc1q...7xp9", amount: "0.045 BTC", network: "Bitcoin", risk: RiskLevel.Medium, approvalStatus: "Pending", source: "Import", hash: "0x7421...ab90" },
  { id: "tx-3", date: "24 Jun - 20:51", wallet: "Hot Wallet", recipient: "0x3b1d...a8f0", amount: "15,000 USDC", network: "Ethereum", risk: RiskLevel.High, approvalStatus: "Needs Approval", source: "Manual", hash: "0x9823...ff11" },
  { id: "tx-4", date: "24 Jun - 16:30", wallet: "Ledger Main", recipient: "0x9e2c...b3a1", amount: "0.820 ETH", network: "Ethereum", risk: RiskLevel.Low, approvalStatus: "Successful", source: "Manual", hash: "0x0012...44fa" },
];

export const notifications: AppNotification[] = [
  { id: "n-1", category: NotificationCategory.AccountSecurity, title: "New login detected", message: "A new browser session signed in.", severity: SeverityLevel.Medium, timestamp: "2h ago", unread: true, actionLabel: "Review sessions" },
  { id: "n-2", category: NotificationCategory.Transactions, title: "High-risk transaction pending", message: "A transaction record requires re-authentication.", severity: SeverityLevel.Critical, timestamp: "4h ago", unread: true, actionLabel: "Review transaction" },
  { id: "n-3", category: NotificationCategory.WalletRecipients, title: "Trusted recipient added", message: "A recipient was added to your trusted list.", severity: SeverityLevel.Info, timestamp: "1d ago", unread: false },
  { id: "n-4", category: NotificationCategory.System, title: "Risk settings updated", message: "Your risk thresholds were saved.", severity: SeverityLevel.Low, timestamp: "5d ago", unread: false },
];

export const auditEvents: AuditEvent[] = [
  { id: "aud-1056", sequence: 1056, timestamp: "2026-06-27 11:42", actor: "USR-0x4f2a", role: Role.User, eventType: "ACCOUNT_LOCKED", category: "Authentication", target: "Account", severity: SeverityLevel.High, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "71ac9e5b2f8d...a21f", entryHash: "d91f34aa09cc...7b84" },
  { id: "aud-1055", sequence: 1055, timestamp: "2026-06-27 09:31", actor: "USR-0x7c1b", role: Role.User, eventType: "HIGH_RISK_APPROVED", category: "Transaction", target: "Transaction", severity: SeverityLevel.Critical, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "8aa231ff00de...7710", entryHash: "9cce23b91ab0...1200" },
  { id: "aud-1054", sequence: 1054, timestamp: "2026-06-27 09:30", actor: "ADM-0001", role: Role.Administrator, eventType: "RISK_CONFIG_CHANGED", category: "Administration", target: "System", severity: SeverityLevel.High, result: "Successful", chain: "Verified", review: "Reviewed", previousHash: "0911bca7e9dd...ca10", entryHash: "1200cd88af44...901a" },
  { id: "aud-1053", sequence: 1053, timestamp: "2026-06-27 08:15", actor: "AUD-0001", role: Role.Auditor, eventType: "AUDIT_LOG_VIEWED", category: "Audit Access", target: "Audit Log", severity: SeverityLevel.Info, result: "Successful", chain: "Not Yet Verified", review: "Reviewed", previousHash: "a0a0b0198271...981a", entryHash: "8100fabcd778...1ef0" },
];

export const backupCodes = ["AV-9K2M-11QZ", "AV-3F8P-77NA", "AV-6V1C-22LM", "AV-4T9X-88BB", "AV-2Q7D-14RT", "AV-8H3S-90PL", "AV-5M2J-31AS", "AV-1N6K-64QE", "AV-7C4V-02YU", "AV-0B9L-55WX"];
