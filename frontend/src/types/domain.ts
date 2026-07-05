export enum Role {
  User = "User",
  Administrator = "Administrator",
  Auditor = "Auditor",
}

export enum AccountStatus {
  Active = "Active",
  Locked = "Locked",
  Disabled = "Disabled",
  PasswordResetRequired = "Password reset required",
  PendingVerification = "Pending verification",
}

export enum RiskLevel {
  Low = "Low",
  Medium = "Medium",
  High = "High",
}

export enum SeverityLevel {
  Info = "Info",
  Low = "Low",
  Medium = "Medium",
  High = "High",
  Critical = "Critical",
}

export enum VerificationStatus {
  Idle = "Idle",
  Running = "Running",
  Successful = "Successful",
  Failed = "Failed",
}

export enum ExportStatus {
  Draft = "Draft",
  Processing = "Processing",
  Ready = "Ready",
  Failed = "Failed",
}

export enum NotificationCategory {
  AccountSecurity = "Account Security",
  Transactions = "Transactions",
  WalletRecipients = "Wallet & Recipients",
  System = "System",
}

export interface CurrentUser {
  id: string;
  displayName: string;
  email: string;
  role: Role;
  status: AccountStatus;
}

export interface AdminUserHistoryEntry {
  label: string;
  at: string;
}

export interface AdminUser {
  id: string;
  displayName: string;
  maskedEmail: string;
  role: Role;
  status: AccountStatus;
  failedLogins: number;
  lastLogin: string;
  passwordResetRequired: boolean;
  createdAt: string;
  activeSessions: number;
  lockedAt?: string;
  disabledAt?: string;
  disabledReason?: string;
  attentionReason?: string;
  isCurrentAdmin?: boolean;
  history?: AdminUserHistoryEntry[];
}

export interface AdminActionRecord {
  id: string;
  actionType: string;
  maskedTargetUser: string;
  administratorId: string;
  relativeTime: string;
  result: "Success" | "Failed";
}

export interface RiskConfiguration {
  highValueThreshold: number;
  repeatedTransactionCount: number;
  repeatedActivityWindowHours: number;
  mediumRiskThreshold: number;
  highRiskThreshold: number;
  minimumUserThreshold: number;
  maximumUserThreshold: number;
  minimumRepeatedTransactionCount: number;
  maximumRepeatedTransactionCount: number;
  minimumTimeWindowHours: number;
  maximumTimeWindowHours: number;
  lastUpdated: string;
}

export interface WalletProfile {
  id: string;
  label: string;
  maskedAddress: string;
  network: string;
  status: "Active" | "Inactive";
  verificationStatus: "Verified" | "Unverified" | "Pending";
  lastActivity: string;
  description?: string;
}

export interface TrustedRecipient {
  id: string;
  label: string;
  maskedAddress: string;
  network: string;
  dateAdded: string;
  remarks: string;
}

export interface TransactionRecord {
  id: string;
  date: string;
  wallet: string;
  recipient: string;
  amount: string;
  network: string;
  risk: RiskLevel;
  approvalStatus: "Successful" | "Pending" | "Needs Approval" | "Cancelled";
  source: "Manual" | "Import";
  hash: string;
}

export interface AppNotification {
  id: string;
  category: NotificationCategory;
  title: string;
  message: string;
  severity: SeverityLevel;
  timestamp: string;
  unread: boolean;
  actionLabel?: string;
}

export interface AuditEvent {
  id: string;
  sequence: number;
  timestamp: string;
  actor: string;
  role: Role;
  eventType: string;
  category: string;
  target: string;
  severity: SeverityLevel;
  result: "Successful" | "Failed";
  chain: "Verified" | "Not Yet Verified" | "Failed";
  review: "Reviewed" | "Unreviewed";
  previousHash: string;
  entryHash: string;
  eventSummary?: string;
  targetEntityType?: string | null;
  targetEntityId?: string | null;
  signatureStatus?: string | null;
  signingKeyId?: string | null;
  anchorReference?: string | null;
  latestIntegrityVerificationResult?: string | null;
  reviewStatus?: string;
  reviewedAt?: string | null;
}
