<<<<<<< HEAD
import { auditEvents, notifications, recipients, transactions, wallets } from "../mocks/appFixtures";
import { apiFileRequest, apiRequest } from "./apiClient";
import { NotificationCategory, RiskLevel, SeverityLevel, type AppNotification, type AuditEvent, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../types/domain";
=======
import { auditEvents, backupCodes, notifications, recipients, transactions, wallets } from "../mocks/appFixtures";
import { apiFileRequest, apiRequest } from "./apiClient";
import { RiskLevel, type AppNotification, type AuditEvent, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../types/domain";

function assertMockMode() {
  // Real endpoints for wallet/transaction/notification/audit data aren't wired yet, so mocks
  // stay active in every build. Restore a VITE_USE_MOCK_API gate once real services exist.
}
>>>>>>> origin/dev

function delay<T>(value: T, ms = 70): Promise<T> {
  return new Promise((resolve) => window.setTimeout(() => resolve(structuredClone(value)), ms));
}

let mutableNotifications = structuredClone(notifications);
let mutableExports = [
  { exportId: "exp-test-001", reference: "EXP-2026-001", requestedBy: "AUD-0001", purpose: "Quarterly compliance review", dateRange: "All", records: 142, created: "2026-06-20", expires: "2026-07-20", status: "READY" },
];

export const userDashboardService = {
  async getDashboard() {
    if (isTestEnv) {
      return delay({
        wallets,
        recipients,
        transactions,
        alerts: mutableNotifications.slice(0, 3),
        metrics: {
          activeWallets: wallets.filter((wallet) => wallet.status === "Active").length,
          trustedRecipients: recipients.length,
          monthTransactions: transactions.length,
          pendingHighRisk: transactions.filter((transaction) => transaction.approvalStatus === "Needs Approval" || transaction.approvalStatus === "Pending").length,
          activeNetworks: new Set(wallets.filter((wallet) => wallet.status === "Active").map((wallet) => wallet.network)).size,
          spentThisMonth: sumTransactionAmounts(transactions),
        },
      });
    }

    const [loadedWallets, loadedRecipients, loadedTransactions] = await Promise.all([
      walletService.getWallets(),
      recipientService.getRecipients(),
      transactionService.getTransactions(),
    ]);

    const currentMonthTransactions = loadedTransactions.filter(isCurrentMonthTransaction);
    const pendingHighRisk = loadedTransactions.filter((transaction) =>
      (transaction.risk === RiskLevel.High || transaction.risk === RiskLevel.Critical)
      && (transaction.approvalStatus === "Needs Approval" || transaction.approvalStatus === "Pending")
    );
    const activeWallets = loadedWallets.filter((wallet) => wallet.status === "Active");

    return {
      wallets: loadedWallets,
      recipients: loadedRecipients,
      transactions: loadedTransactions.slice(0, 5),
      alerts: [],
      metrics: {
        activeWallets: activeWallets.length,
        trustedRecipients: loadedRecipients.length,
        monthTransactions: currentMonthTransactions.length,
        pendingHighRisk: pendingHighRisk.length,
        activeNetworks: new Set(activeWallets.map((wallet) => wallet.network)).size,
        spentThisMonth: sumTransactionAmounts(currentMonthTransactions),
      },
    };
  },
};

// vitest keeps using fixtures so tests stay offline, dev/prod hit the real API
const isTestEnv = import.meta.env.MODE === "test";

interface WalletProfileApi {
  walletProfileId: string;
  userId: string;
  walletLabel: string;
  walletAddress: string;
  networkType: string;
  metadata: string | null;
  ownershipStatus: string;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
  deactivatedAt: string | null;
}

interface TrustedRecipientApi {
  trustedRecipientId: string;
  userId: string;
  recipientLabel: string;
  recipientAddress: string;
  networkType: string;
  remarks: string | null;
  status: string;
  createdAt: string;
  updatedAt: string;
  removedAt: string | null;
}

export interface NewWalletInput {
  walletLabel: string;
  walletAddress: string;
  network: string;
  metadata?: string;
}

export interface EditWalletInput {
  walletLabel: string;
  metadata?: string;
}

export interface VerifyWalletInput {
  signature: string;
  recoveredAddress: string;
  signedMessageHash?: string;
}

export interface WalletChallenge {
  challengeId: string;
  walletProfileId: string;
  messageToSign: string;
  expiresAt: string;
}

export interface WalletVerificationResult {
  walletProfileId: string;
  ownershipStatus: string;
  challengeStatus: string;
  verifiedAt: string | null;
}

export interface ImportResult {
  importBatchId: string;
  walletProfileId: string;
  initiatedByUserId: string;
  providerName: string | null;
  importStatus: string;
  importedCount: number;
  startedAt: string;
  completedAt: string | null;
}

export interface NewRecipientInput {
  recipientLabel: string;
  recipientAddress: string;
  network: string;
  remarks?: string;
}

export interface EditRecipientInput {
  recipientLabel: string;
  remarks?: string;
}

function maskAddress(address: string): string {
  return address.length <= 12 ? address : `${address.slice(0, 6)}...${address.slice(-4)}`;
}

function networkLabel(network: string): string {
  if (network === "SEPOLIA") return "Ethereum Sepolia";
  if (network === "HOLESKY") return "Ethereum Holesky";
  return network;
}

function verificationLabel(ownershipStatus: string): WalletProfile["verificationStatus"] {
  return ownershipStatus === "VERIFIED" ? "Verified" : "Unverified";
}

function formatDate(iso: string): string {
  const parsed = new Date(iso);
  return Number.isNaN(parsed.getTime()) ? iso : parsed.toLocaleDateString();
}

function parseTransactionAmount(amount: string): number {
  const parsed = Number.parseFloat(amount.replace(/[^\d.-]/g, ""));
  return Number.isFinite(parsed) ? parsed : 0;
}

function sumTransactionAmounts(records: TransactionRecord[]): number {
  return records.reduce((total, transaction) => total + parseTransactionAmount(transaction.amount), 0);
}

function isCurrentMonthTransaction(transaction: TransactionRecord): boolean {
  const parsed = new Date(transaction.date);
  if (Number.isNaN(parsed.getTime())) return false;

  const now = new Date();
  return parsed.getFullYear() === now.getFullYear() && parsed.getMonth() === now.getMonth();
}

<<<<<<< HEAD
// metadata is jsonb, descriptions live in {"note": "..."} so unwrap for display
=======
// wallet_profiles.metadata is a jsonb column, so free-text descriptions are
// stored as {"note": "..."}. Unwrap it back to plain text for display.
>>>>>>> origin/dev
function walletDescription(metadata: string | null): string | undefined {
  if (!metadata) return undefined;
  try {
    const parsed = JSON.parse(metadata) as { note?: unknown };
    return typeof parsed.note === "string" ? parsed.note : metadata;
  } catch {
    return metadata;
  }
}

function toWalletProfile(wallet: WalletProfileApi): WalletProfile {
  return {
    id: wallet.walletProfileId,
    label: wallet.walletLabel,
    maskedAddress: maskAddress(wallet.walletAddress),
    network: networkLabel(wallet.networkType),
    status: wallet.isActive ? "Active" : "Inactive",
    verificationStatus: verificationLabel(wallet.ownershipStatus),
    lastActivity: formatDate(wallet.updatedAt),
    description: walletDescription(wallet.metadata),
  };
}

function toTrustedRecipient(recipient: TrustedRecipientApi): TrustedRecipient {
  return {
    id: recipient.trustedRecipientId,
    label: recipient.recipientLabel,
    address: recipient.recipientAddress,
    maskedAddress: maskAddress(recipient.recipientAddress),
    network: networkLabel(recipient.networkType),
    dateAdded: formatDate(recipient.createdAt),
    remarks: recipient.remarks ?? "",
  };
}

export const walletService = {
  getWallets(): Promise<WalletProfile[]> {
    if (isTestEnv) return delay(wallets);
    // deactivation is a soft delete, keep inactive wallets visible and filter client-side
    return apiRequest<WalletProfileApi[]>("/api/wallets?includeInactive=true").then((rows) => rows.map(toWalletProfile));
  },
  getWallet(walletId: string): Promise<WalletProfile> {
    if (isTestEnv) return delay(wallets.find((wallet) => wallet.id === walletId) ?? wallets[0]);
    return apiRequest<WalletProfileApi>(`/api/wallets/${walletId}`).then(toWalletProfile);
  },
  createWallet(input: NewWalletInput): Promise<WalletProfile> {
    return apiRequest<WalletProfileApi, NewWalletInput>("/api/wallets", {
      method: "POST",
      body: input,
    }).then(toWalletProfile);
  },
  updateWallet(walletId: string, input: EditWalletInput): Promise<WalletProfile> {
    return apiRequest<WalletProfileApi, EditWalletInput>(`/api/wallets/${walletId}`, {
      method: "PUT",
      body: input,
    }).then(toWalletProfile);
  },
  deactivateWallet(walletId: string): Promise<WalletProfile> {
    return apiRequest<WalletProfileApi>(`/api/wallets/${walletId}/deactivate`, { method: "PATCH" }).then(toWalletProfile);
  },
  requestVerificationChallenge(walletId: string): Promise<WalletChallenge> {
    return apiRequest<WalletChallenge>(`/api/wallets/${walletId}/challenge`, { method: "POST" });
  },
  verifyWallet(walletId: string, input: VerifyWalletInput): Promise<WalletVerificationResult> {
    return apiRequest<WalletVerificationResult, VerifyWalletInput>(`/api/wallets/${walletId}/verify`, {
      method: "POST",
      body: input,
    });
  },
  importHistory(walletId: string): Promise<ImportResult> {
    return apiRequest<ImportResult, { providerName?: string }>(`/api/wallets/${walletId}/import`, {
      method: "POST",
      body: { providerName: "Etherscan" },
    });
  },
};

export const recipientService = {
  getRecipients(): Promise<TrustedRecipient[]> {
    if (isTestEnv) return delay(recipients);
    return apiRequest<TrustedRecipientApi[]>("/api/recipients").then((rows) => rows.map(toTrustedRecipient));
  },
  addRecipient(input: NewRecipientInput): Promise<TrustedRecipient> {
    return apiRequest<TrustedRecipientApi, NewRecipientInput>("/api/recipients", {
      method: "POST",
      body: input,
    }).then(toTrustedRecipient);
  },
  updateRecipient(recipientId: string, input: EditRecipientInput): Promise<TrustedRecipient> {
    return apiRequest<TrustedRecipientApi, EditRecipientInput>(`/api/recipients/${recipientId}`, {
      method: "PUT",
      body: input,
    }).then(toTrustedRecipient);
  },
  removeRecipient(recipientId: string): Promise<TrustedRecipient> {
    return apiRequest<TrustedRecipientApi>(`/api/recipients/${recipientId}`, { method: "DELETE" }).then(toTrustedRecipient);
  },
};

<<<<<<< HEAD
// GET endpoints always return riskLevel/riskScore as null (only the submit response has them),
// so risk is derived from transactionStatus below
=======
// Real backend shape from TransactionController (POST/GET /api/transactions,
// GET /api/transactions/{id}). Two known gaps vs. the UI's TransactionRecord shape:
//   - no recipient-address field on the backend entity yet, so `recipient` can't be
//     populated from real data (mapped to "—" below)
//   - riskLevel/riskScore only come back non-null on the response from the initial
//     submit call; GET endpoints always return them as null, so `risk` below is
//     derived from transactionStatus instead, which the backend does keep current
>>>>>>> origin/dev
interface TransactionApi {
  transactionId: string;
  walletProfileId: string;
  amount: number;
  networkType: string;
  transactionHash: string | null;
  recipientAddress: string | null;
  transactionTimestamp: string | null;
  transactionStatus: "SUBMITTED" | "PENDING_APPROVAL" | "APPROVED" | "REJECTED" | "FLAGGED";
  riskLevel: string | null;
  riskScore: number | null;
  pendingReauthChallengeId: string | null;
}

export interface SubmitTransactionInput {
  walletProfileId: string;
  amount: number;
  networkType: string;
  recipientAddress: string;
  transactionTimestamp: string; // ISO 8601
}

export interface SubmitTransactionResult {
  record: TransactionRecord;
  pendingReauthChallengeId: string | null;
}

export interface ApproveTransactionInput {
  reauthChallengeId: string;
<<<<<<< HEAD
  // FR-4.4: high-risk approval needs password + TOTP
  password: string;
=======
>>>>>>> origin/dev
  authenticatorCode: string;
  remarks?: string;
}

<<<<<<< HEAD
// FR-5.1: filters are applied server-side
export interface TransactionHistoryFilters {
  walletProfileId?: string;
  fromDate?: string; // ISO 8601
  toDate?: string; // ISO 8601
  riskLevel?: "LOW" | "MEDIUM" | "HIGH" | "CRITICAL";
}

=======
>>>>>>> origin/dev
export interface RejectTransactionInput {
  reauthChallengeId: string;
  remarks?: string;
}

function riskFromTransaction(tx: TransactionApi): RiskLevel {
  if (tx.riskLevel === "CRITICAL") return RiskLevel.Critical;
  if (tx.riskLevel === "HIGH") return RiskLevel.High;
  if (tx.riskLevel === "MEDIUM") return RiskLevel.Medium;
  if (tx.transactionStatus === "PENDING_APPROVAL" || tx.transactionStatus === "FLAGGED") return RiskLevel.High;
  return RiskLevel.Low;
}

function approvalStatusFromStatus(status: TransactionApi["transactionStatus"]): TransactionRecord["approvalStatus"] {
  if (status === "APPROVED" || status === "SUBMITTED") return "Successful";
  if (status === "PENDING_APPROVAL" || status === "FLAGGED") return "Needs Approval";
  if (status === "REJECTED") return "Cancelled";
  return "Pending";
}

function toTransactionRecord(tx: TransactionApi): TransactionRecord {
  return {
    id: tx.transactionId,
    date: tx.transactionTimestamp ? formatDate(tx.transactionTimestamp) : "—",
<<<<<<< HEAD
    wallet: tx.walletProfileId, // TODO resolve to a wallet label later
=======
    wallet: tx.walletProfileId, // TODO: resolve to a wallet label via walletService.getWallets() once cross-referenced lookups are wired
>>>>>>> origin/dev
    recipient: tx.recipientAddress ? maskAddress(tx.recipientAddress) : "—",
    amount: tx.amount.toLocaleString(),
    network: networkLabel(tx.networkType),
    risk: riskFromTransaction(tx),
    approvalStatus: approvalStatusFromStatus(tx.transactionStatus),
<<<<<<< HEAD
    source: "Manual", // backend doesn't expose sourceType yet
=======
    source: "Manual", // backend doesn't expose sourceType (MANUAL/IMPORTED) in this DTO yet
>>>>>>> origin/dev
    hash: tx.transactionHash ?? "—",
  };
}

export const transactionService = {
<<<<<<< HEAD
  getTransactions(filters?: TransactionHistoryFilters): Promise<TransactionRecord[]> {
    if (isTestEnv) return delay(transactions);
    const params = new URLSearchParams();
    if (filters?.walletProfileId) params.set("walletProfileId", filters.walletProfileId);
    if (filters?.fromDate) params.set("fromDate", filters.fromDate);
    if (filters?.toDate) params.set("toDate", filters.toDate);
    if (filters?.riskLevel) params.set("riskLevel", filters.riskLevel);
    const suffix = params.size > 0 ? `?${params.toString()}` : "";
    return apiRequest<TransactionApi[]>(`/api/transactions${suffix}`).then((rows) => rows.map(toTransactionRecord));
=======
  getTransactions(): Promise<TransactionRecord[]> {
    if (isTestEnv) return delay(transactions);
    return apiRequest<TransactionApi[]>("/api/transactions").then((rows) => rows.map(toTransactionRecord));
>>>>>>> origin/dev
  },
  getTransaction(transactionId: string): Promise<TransactionRecord> {
    if (isTestEnv) return delay(transactions.find((tx) => tx.id === transactionId) ?? transactions[0]);
    return apiRequest<TransactionApi>(`/api/transactions/${transactionId}`).then(toTransactionRecord);
  },
  submitTransaction(input: SubmitTransactionInput): Promise<SubmitTransactionResult> {
    return apiRequest<TransactionApi, SubmitTransactionInput>("/api/transactions", {
      method: "POST",
      body: input,
    }).then((tx) => ({
      record: toTransactionRecord(tx),
      pendingReauthChallengeId: tx.pendingReauthChallengeId,
    }));
  },
  approveTransaction(transactionId: string, input: ApproveTransactionInput): Promise<void> {
    return apiRequest<void, ApproveTransactionInput>(`/api/transactions/${transactionId}/approve`, {
      method: "POST",
      body: input,
    });
  },
  rejectTransaction(transactionId: string, input: RejectTransactionInput): Promise<void> {
    return apiRequest<void, RejectTransactionInput>(`/api/transactions/${transactionId}/reject`, {
      method: "POST",
      body: input,
    });
  },
<<<<<<< HEAD
  // unused for now, risk-evaluation UI is out of scope
=======
  // NOTE: left in place since risk-evaluation UI is intentionally out of scope
  // for this pass (see SubmitTransactionPage) — nothing currently calls this.
>>>>>>> origin/dev
  evaluate: () => delay({ risk: RiskLevel.High, score: 86, rules: ["Untrusted recipient", "Amount exceeds high-risk threshold"], explanation: "This record needs explicit re-authentication before approval." }),
};

export interface UserRiskThresholdItem {
  parameterId: string;
  parameterCode: string;
  parameterName: string;
  effectiveValue: string;
  systemDefaultValue?: string | null;
  minValue?: string | null;
  maxValue?: string | null;
  isUserOverride: boolean;
  updatedAt: string;
}

export interface UserRiskThresholdResponse {
  userId: string;
  thresholds: UserRiskThresholdItem[];
}

export interface UpdateUserRiskThresholdRequest {
  parameterCode: string;
  thresholdValue: string;
}

export const userRiskSettingsService = {
  getThresholds(userId: string): Promise<UserRiskThresholdResponse> {
    return apiRequest<UserRiskThresholdResponse>(`/api/users/${userId}/risk-thresholds`);
  },

  updateThresholds(userId: string, thresholds: UpdateUserRiskThresholdRequest[]): Promise<UserRiskThresholdResponse> {
    return apiRequest<UserRiskThresholdResponse, UpdateUserRiskThresholdRequest[]>(`/api/users/${userId}/risk-thresholds`, {
      method: "PUT",
      body: thresholds,
    });
  },
};

// FR-5.2: in-app notifications from /api/notifications
interface NotificationApi {
  notificationId: string;
  eventType: string;
  channel: "WEB" | "EMAIL";
  title: string | null;
  message: string | null;
  deliveryStatus: string;
  createdAt: string;
  readAt: string | null;
}

function notificationCategory(eventType: string): NotificationCategory {
  if (eventType.includes("TRANSACTION") || eventType.includes("HIGH_RISK")) return NotificationCategory.Transactions;
  if (eventType.includes("RECIPIENT") || eventType.includes("WALLET")) return NotificationCategory.WalletRecipients;
  if (eventType.includes("LOGIN") || eventType.includes("PASSWORD") || eventType.includes("TOTP") || eventType.includes("RECOVERY")) return NotificationCategory.AccountSecurity;
  return NotificationCategory.System;
}

function notificationSeverity(eventType: string): SeverityLevel {
  if (eventType.includes("HIGH_RISK") || eventType.includes("RECOVERY")) return SeverityLevel.Critical;
  if (eventType.includes("LOGIN_FAILURE") || eventType.includes("TOTP") || eventType.includes("PASSWORD")) return SeverityLevel.High;
  return SeverityLevel.Low;
}

function toAppNotification(item: NotificationApi): AppNotification {
  return {
    id: item.notificationId,
    category: notificationCategory(item.eventType),
    title: item.title ?? item.eventType,
    message: item.message ?? "",
    severity: notificationSeverity(item.eventType),
    timestamp: new Date(item.createdAt).toLocaleString(),
    unread: item.readAt === null,
  };
}

export const notificationService = {
  getNotifications(): Promise<AppNotification[]> {
    if (isTestEnv) return delay(mutableNotifications);
    // only show WEB-channel rows, EMAIL rows are just the delivery ledger
    return apiRequest<NotificationApi[]>("/api/notifications?pageSize=50")
      .then((rows) => rows.filter((row) => row.channel === "WEB").map(toAppNotification));
  },
  getUnreadCount(): Promise<number> {
    if (isTestEnv) return delay(mutableNotifications.filter((item) => item.unread).length);
    return apiRequest<{ unreadCount: number }>("/api/notifications/unread-count").then((r) => r.unreadCount);
  },
  markRead(id: string): Promise<void> {
    if (isTestEnv) {
      mutableNotifications = mutableNotifications.map((item) => item.id === id ? { ...item, unread: false } : item);
      return delay(undefined);
    }
    return apiRequest<void>(`/api/notifications/${id}/read`, { method: "POST" });
  },
  async markAllRead(ids?: string[]): Promise<void> {
    if (isTestEnv) {
      mutableNotifications = mutableNotifications.map((item) => ({ ...item, unread: false }));
      return delay(undefined);
    }
    await Promise.all((ids ?? []).map((id) => apiRequest<void>(`/api/notifications/${id}/read`, { method: "POST" })));
  },
};

export interface AuditCount {
  label: string;
  count: number;
}

export interface AuditIntegritySummary {
  totalEntries: number;
  firstSequence: number | null;
  latestSequence: number | null;
  lastVerifiedSequence: number | null;
  signingKey: string | null;
  hashContinuity: string;
  lastVerifiedAt: string | null;
}

export interface AuditHealthItem {
  label: string;
  value: string;
}

export interface AuditOverview {
  total: number;
  critical: number;
  chainStatus: string;
  latestAnchor: string | null;
  latestAnchorDetail: string;
  lastVerifiedAt: string | null;
  failedAuthEvents: number;
  highRiskApprovals: number;
  exportActivity: number;
  failedExportActivity: number;
  auditorAccessActivity: number;
  events: AuditEvent[];
  attentionEvents: AuditEvent[];
  severityDistribution: AuditCount[];
  eventTypeDistribution: AuditCount[];
  integrity: AuditIntegritySummary;
  health: AuditHealthItem[];
}

interface AuditLogListResponse {
  items: AuditEvent[];
  total: number;
  page: number;
  pageSize: number;
}

export interface AuditVerificationRecord {
  verificationId: string;
  reference: string;
  startedBy: string;
  scope: string;
  range: string;
  startTime: string;
  duration: string;
  result: string;
  failedSequence: string;
}

export interface AuditIntegrityLiveSummary {
  totalEntries: number;
  firstSequence: number | null;
  latestSequence: number | null;
  firstTimestamp: string | null;
  latestTimestamp: string | null;
  anchoredEntries: number;
  anchorCount: number;
  lastVerification: AuditVerificationDetail | null;
  chainStatus: string;
}

export interface AuditVerificationDetail {
  verificationId: string;
  reference: string;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  startedAt: string;
  completedAt: string | null;
  checkedLogCount: number;
  result: string;
  failedSequenceNo: number | null;
  remarks: string | null;
  reportHash: string | null;
}

export interface AuditVerificationRequest {
  scopeType: "ENTIRE_CHAIN" | "NEW_SINCE_LAST" | "CUSTOM_RANGE" | "DATE_RANGE";
  firstSequenceNo?: number | null;
  lastSequenceNo?: number | null;
  from?: string | null;
  to?: string | null;
}

export interface AuditExportRecord {
  exportId: string;
  reference: string;
  requestedBy: string;
  purpose: string;
  dateRange: string;
  records: number;
  created: string;
  expires: string | null;
  status: string;
}

export interface AuditExportPreview {
  recordCount: number;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  signatureCount: number;
  anchorCount: number;
  estimatedFileSize: string;
  selectedFilters: AuditExportRequest;
}

export interface AuditExportRequest {
  purpose: string;
  caseRef?: string | null;
  from?: string | null;
  to?: string | null;
  category?: string | null;
  severity?: string | null;
  format?: "JSON";
}

export interface AuditExportDetail extends AuditExportRecord {
  caseRef: string | null;
  signatureCount: number;
  anchorCount: number;
  completed: string | null;
  filterHash: string | null;
  exportFileHash: string | null;
  packageJson: string | null;
}

export interface AuditLogQuery {
  search?: string;
  from?: string;
  to?: string;
  eventType?: string;
  severity?: string;
  page?: number;
  pageSize?: number;
}

function queryString(params: Record<string, string | number | undefined | null>) {
  const search = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== "") search.set(key, String(value));
  });
  const text = search.toString();
  return text ? `?${text}` : "";
}

function saveBlobDownload(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

export const auditService = {
  getOverview(): Promise<AuditOverview> {
    if (isTestEnv) {
      return delay({
        events: auditEvents,
        attentionEvents: auditEvents.slice(0, 3),
        total: 1036,
        critical: 23,
        chainStatus: "Healthy",
        latestAnchor: "ANC-042",
        latestAnchorDetail: "Seq 1000-1056 | Jun 27",
        lastVerifiedAt: "2026-06-27T09:00:00Z",
        failedAuthEvents: 47,
        highRiskApprovals: 31,
        exportActivity: 8,
        failedExportActivity: 0,
        auditorAccessActivity: 94,
        severityDistribution: [
          { label: "Critical", count: 23 },
          { label: "High", count: 87 },
          { label: "Medium", count: 234 },
          { label: "Low", count: 398 },
          { label: "Informational", count: 294 },
        ],
        eventTypeDistribution: [
          { label: "Authentication", count: 920 },
          { label: "Tx Risk Evaluation", count: 800 },
          { label: "High-Risk Approval", count: 720 },
          { label: "Administration", count: 610 },
          { label: "Audit Access", count: 540 },
          { label: "Other", count: 420 },
        ],
        integrity: {
          totalEntries: 1056,
          firstSequence: 1,
          latestSequence: 1056,
          lastVerifiedSequence: 1056,
          signingKey: "KEY-2026-001",
          hashContinuity: "Intact",
          lastVerifiedAt: "2026-06-27T09:00:00Z",
        },
        health: [
          { label: "Audit Service", value: "Operational" },
          { label: "Audit Database Connection", value: "Operational" },
        ],
      });
    }
    return apiRequest<AuditOverview>("/api/audit/overview");
  },
  getLogs(params: AuditLogQuery = {}): Promise<AuditLogListResponse> {
    if (isTestEnv) return delay({ items: auditEvents, total: auditEvents.length, page: params.page ?? 1, pageSize: params.pageSize ?? auditEvents.length });
    return apiRequest<AuditLogListResponse>(`/api/audit/logs${queryString({
      search: params.search,
      from: params.from,
      to: params.to,
      eventType: params.eventType,
      severity: params.severity,
      page: params.page ?? 1,
      pageSize: params.pageSize ?? 100,
    })}`);
  },
  getLog(auditId: string): Promise<AuditEvent> {
    if (isTestEnv) return delay(auditEvents.find((event) => event.id === auditId) ?? auditEvents[0]);
    return apiRequest<AuditEvent>(`/api/audit/logs/${encodeURIComponent(auditId)}`);
  },
  markReviewed(auditId: string): Promise<AuditEvent> {
    return apiRequest<AuditEvent>(`/api/audit/logs/${encodeURIComponent(auditId)}/mark-reviewed`, { method: "POST" });
  },
  getVerificationHistory(): Promise<AuditVerificationRecord[]> {
    if (isTestEnv) return delay([{ verificationId: "ver-test", reference: "VER-042", startedBy: "AUD-0001", scope: "Entire Chain", range: "1-1056", startTime: "2026-06-27T09:00:00Z", result: "Successful", duration: "18s", failedSequence: "-" }]);
    return apiRequest<AuditVerificationRecord[]>("/api/audit/verifications");
  },
  getIntegritySummary(): Promise<AuditIntegrityLiveSummary> {
    if (isTestEnv) return delay({
      totalEntries: 1056,
      firstSequence: 1,
      latestSequence: 1056,
      firstTimestamp: "2026-06-01T00:00:00Z",
      latestTimestamp: "2026-06-27T09:00:00Z",
      anchoredEntries: 1056,
      anchorCount: 42,
      chainStatus: "Healthy",
      lastVerification: null,
    });
    return apiRequest<AuditIntegrityLiveSummary>("/api/audit/integrity/summary");
  },
  runVerification(input: AuditVerificationRequest): Promise<AuditVerificationDetail> {
    if (isTestEnv) return delay({
      verificationId: "ver-test-run",
      reference: "VER-TEST-RUN",
      firstSequenceNo: 1,
      lastSequenceNo: 1056,
      startedAt: new Date().toISOString(),
      completedAt: new Date().toISOString(),
      checkedLogCount: 1056,
      result: "VALID",
      failedSequenceNo: null,
      remarks: `Test verification completed for ${input.scopeType}.`,
      reportHash: "test-report-hash",
    });
    return apiRequest<AuditVerificationDetail, AuditVerificationRequest>("/api/audit/verifications", { method: "POST", body: input });
  },
  async downloadVerificationReport(verificationId: string): Promise<void> {
    if (isTestEnv) return;
    const file = await apiFileRequest(`/api/audit/verifications/${encodeURIComponent(verificationId)}/report`);
    saveBlobDownload(file.blob, file.filename);
  },
  previewExport(input: AuditExportRequest): Promise<AuditExportPreview> {
    if (isTestEnv) return delay({ recordCount: 142, firstSequenceNo: 914, lastSequenceNo: 1056, signatureCount: 142, anchorCount: 4, estimatedFileSize: "2.4 MB", selectedFilters: input });
    return apiRequest<AuditExportPreview>(`/api/audit/exports/preview${queryString({ ...input })}`);
  },
  generateExport: (input: AuditExportRequest) => {
    if (isTestEnv) {
      const item = { exportId: `exp-test-${mutableExports.length + 1}`, reference: `EXP-2026-00${mutableExports.length + 1}`, requestedBy: "AUD-0001", purpose: input.purpose, dateRange: "All", records: 142, created: "2026-06-28", expires: "2026-07-28", status: "READY" };
      mutableExports = [item, ...mutableExports];
      return delay(item);
    }
    return apiRequest<AuditExportDetail, AuditExportRequest>("/api/audit/exports", { method: "POST", body: input });
  },
  getExports(): Promise<AuditExportRecord[]> {
    if (isTestEnv) return delay(mutableExports);
    return apiRequest<AuditExportRecord[]>("/api/audit/exports");
  },
  async downloadExport(exportId: string): Promise<void> {
    if (isTestEnv) return;
    const file = await apiFileRequest(`/api/audit/exports/${encodeURIComponent(exportId)}/download`);
    saveBlobDownload(file.blob, file.filename);
  },
};

<<<<<<< HEAD
=======
export const authSkeletonService = {
  getBackupCodes: () => delay(backupCodes),
};
>>>>>>> origin/dev
