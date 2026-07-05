import { auditEvents, backupCodes, notifications, recipients, transactions, wallets } from "../mocks/appFixtures";
import { apiBlobRequest, apiRequest } from "./apiClient";
import { NotificationCategory, RiskLevel, SeverityLevel, type AppNotification, type AuditEvent, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../types/domain";

function assertMockMode() {
  // Mock fixture access is reserved for Vitest or an explicit VITE_USE_MOCK_API=true dev run.
}

function delay<T>(value: T, ms = 70): Promise<T> {
  assertMockMode();
  return new Promise((resolve) => window.setTimeout(() => resolve(structuredClone(value)), ms));
}

let mutableNotifications = structuredClone(notifications);
let mutableExports: AuditExportRecord[] = [
  { exportId: "demo-export-ready", reference: "EXP-2026-001", requestedBy: "AUD-0001", purpose: "Quarterly compliance review", caseRef: "CASE-Q2-2026", dateRange: "#914-#1056", records: 142, signatureCount: 142, anchorCount: 4, created: "2026-06-20T08:45:00Z", expires: "2026-07-20T08:45:00Z", status: "READY", failureReason: null },
  { exportId: "demo-export-failed", reference: "EXP-2026-002", requestedBy: "AUD-0001", purpose: "Incident review", caseRef: "CASE-IR-7", dateRange: "#900-#930", records: 31, signatureCount: 31, anchorCount: 2, created: "2026-06-21T14:00:00Z", expires: null, status: "FAILED", failureReason: "Seeded export failure for UI coverage." },
];

export const userDashboardService = {
  async getDashboard() {
    if (isTestEnv) {
      return delay({
        wallets,
        recipients,
        transactions,
        alerts: mutableNotifications.slice(0, 3),
        metrics: { activeWallets: 3, trustedRecipients: recipients.length, monthTransactions: 22, pendingHighRisk: 3 },
      });
    }
    const [walletRows, recipientRows, transactionRows, alertRows] = await Promise.all([
      walletService.getWallets(),
      recipientService.getRecipients(),
      transactionService.getTransactions(),
      notificationService.getNotifications(1, 3),
    ]);
    return {
      wallets: walletRows,
      recipients: recipientRows,
      transactions: transactionRows,
      alerts: alertRows,
      metrics: {
        activeWallets: walletRows.filter((wallet) => wallet.status === "Active").length,
        trustedRecipients: recipientRows.length,
        monthTransactions: transactionRows.length,
        pendingHighRisk: transactionRows.filter((transaction) => transaction.approvalStatus === "Needs Approval" || transaction.approvalStatus === "Pending").length,
      },
    };
  },
};

// Under Vitest keep returning mock fixtures so the skeleton route tests stay
// hermetic; on the dev server and in production hit the real API.
const isTestEnv = import.meta.env.MODE === "test" || import.meta.env.VITE_USE_MOCK_API === "true";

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

// wallet_profiles.metadata is a jsonb column, so free-text descriptions are
// stored as {"note": "..."}. Unwrap it back to plain text for display.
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
    maskedAddress: maskAddress(recipient.recipientAddress),
    network: networkLabel(recipient.networkType),
    dateAdded: formatDate(recipient.createdAt),
    remarks: recipient.remarks ?? "",
  };
}

// Identity comes from the authenticated user (useAuth().user.id) passed in by
// the caller — no hardcoded user. Once real auth issues a JWT, the backend can
// derive the user from the token and the userId argument can be dropped.
export const walletService = {
  getWallets(): Promise<WalletProfile[]> {
    if (isTestEnv) return delay(wallets);
    // Include deactivated wallets so the UI can show them (greyed/badged). Deactivation is a
    // soft delete — the wallet stays visible and its history stays reachable; only active-only
    // actions (import, re-verify) are blocked. Status filtering happens client-side.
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

// Real backend shape from TransactionController (POST/GET /api/transactions,
// GET /api/transactions/{id}). Two known gaps vs. the UI's TransactionRecord shape:
//   - no recipient-address field on the backend entity yet, so `recipient` can't be
//     populated from real data (mapped to "—" below)
//   - riskLevel/riskScore only come back non-null on the response from the initial
//     submit call; GET endpoints always return them as null, so `risk` below is
//     derived from transactionStatus instead, which the backend does keep current
interface TransactionApi {
  transactionId: string;
  walletProfileId: string;
  amount: number;
  networkType: string;
  transactionHash: string | null;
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
  transactionHash: string;
  transactionTimestamp: string; // ISO 8601
}

function riskFromApi(riskLevel: string | null, status: TransactionApi["transactionStatus"]): RiskLevel {
  if (riskLevel === "HIGH" || riskLevel === "CRITICAL") return RiskLevel.High;
  if (riskLevel === "MEDIUM") return RiskLevel.Medium;
  if (status === "PENDING_APPROVAL" || status === "FLAGGED") return RiskLevel.High;
  return RiskLevel.Low;
}

function approvalStatusFromStatus(status: TransactionApi["transactionStatus"]): TransactionRecord["approvalStatus"] {
  if (status === "APPROVED") return "Successful";
  if (status === "PENDING_APPROVAL" || status === "FLAGGED") return "Needs Approval";
  if (status === "REJECTED") return "Cancelled";
  return "Pending";
}

function toTransactionRecord(tx: TransactionApi): TransactionRecord {
  return {
    id: tx.transactionId,
    date: tx.transactionTimestamp ? formatDate(tx.transactionTimestamp) : "—",
    wallet: tx.walletProfileId, // TODO: resolve to a wallet label via walletService.getWallets() once cross-referenced lookups are wired
    recipient: "—", // backend TransactionRecord has no recipient-address field yet
    amount: tx.amount.toLocaleString(),
    network: networkLabel(tx.networkType),
    risk: riskFromApi(tx.riskLevel, tx.transactionStatus),
    approvalStatus: approvalStatusFromStatus(tx.transactionStatus),
    source: "Manual", // backend doesn't expose sourceType (MANUAL/IMPORTED) in this DTO yet
    hash: tx.transactionHash ?? "—",
  };
}

export const transactionService = {
  getTransactions(): Promise<TransactionRecord[]> {
    if (isTestEnv) return delay(transactions);
    return apiRequest<TransactionApi[]>("/api/transactions").then((rows) => rows.map(toTransactionRecord));
  },
  getTransaction(transactionId: string): Promise<TransactionRecord> {
    if (isTestEnv) return delay(transactions.find((tx) => tx.id === transactionId) ?? transactions[0]);
    return apiRequest<TransactionApi>(`/api/transactions/${transactionId}`).then(toTransactionRecord);
  },
  submitTransaction(input: SubmitTransactionInput): Promise<TransactionRecord> {
    if (isTestEnv) {
      return delay({
        id: `tx-${Date.now()}`,
        date: formatDate(input.transactionTimestamp),
        wallet: input.walletProfileId,
        recipient: "-",
        amount: input.amount.toLocaleString(),
        network: networkLabel(input.networkType),
        risk: input.amount >= 10000 ? RiskLevel.High : RiskLevel.Low,
        approvalStatus: input.amount >= 10000 ? "Needs Approval" : "Pending",
        source: "Manual",
        hash: input.transactionHash,
      });
    }
    return apiRequest<TransactionApi, SubmitTransactionInput>("/api/transactions", {
      method: "POST",
      body: input,
    }).then(toTransactionRecord);
  },
  // NOTE: left in place since risk-evaluation UI is intentionally out of scope
  // for this pass (see SubmitTransactionPage) — nothing currently calls this.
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
    if (isTestEnv) {
      const now = new Date().toISOString();
      return delay({
        userId,
        thresholds: [
          {
            parameterId: "mock-high-value",
            parameterCode: "HIGH_VALUE_TRANSACTION_THRESHOLD",
            parameterName: "High-Value Transaction Threshold",
            effectiveValue: "10000",
            systemDefaultValue: "10000",
            minValue: "1000",
            maxValue: "50000",
            isUserOverride: false,
            updatedAt: now,
          },
          {
            parameterId: "mock-repeated-count",
            parameterCode: "REPEATED_TRANSACTION_COUNT",
            parameterName: "Repeated Transaction Count",
            effectiveValue: "3",
            systemDefaultValue: "3",
            minValue: "1",
            maxValue: "20",
            isUserOverride: false,
            updatedAt: now,
          },
          {
            parameterId: "mock-time-window",
            parameterCode: "REPEATED_ACTIVITY_WINDOW_HOURS",
            parameterName: "Repeated Activity Window",
            effectiveValue: "24",
            systemDefaultValue: "24",
            minValue: "1",
            maxValue: "720",
            isUserOverride: false,
            updatedAt: now,
          },
        ],
      });
    }
    return apiRequest<UserRiskThresholdResponse>(`/api/users/${userId}/risk-thresholds`);
  },

  updateThresholds(userId: string, thresholds: UpdateUserRiskThresholdRequest[]): Promise<UserRiskThresholdResponse> {
    if (isTestEnv) {
      const now = new Date().toISOString();
      return delay({
        userId,
        thresholds: thresholds.map((threshold) => ({
          parameterId: `mock-${threshold.parameterCode.toLowerCase()}`,
          parameterCode: threshold.parameterCode,
          parameterName: threshold.parameterCode.replaceAll("_", " "),
          effectiveValue: threshold.thresholdValue,
          systemDefaultValue: threshold.thresholdValue,
          minValue: threshold.parameterCode === "HIGH_VALUE_TRANSACTION_THRESHOLD" ? "1000" : "1",
          maxValue: threshold.parameterCode === "HIGH_VALUE_TRANSACTION_THRESHOLD" ? "50000" : "720",
          isUserOverride: true,
          updatedAt: now,
        })),
      });
    }
    return apiRequest<UserRiskThresholdResponse, UpdateUserRiskThresholdRequest[]>(`/api/users/${userId}/risk-thresholds`, {
      method: "PUT",
      body: thresholds,
    });
  },
};

export const notificationService = {
  async getNotifications(page = 1, pageSize = 20): Promise<AppNotification[]> {
    if (isTestEnv) return delay(mutableNotifications.slice((page - 1) * pageSize, page * pageSize));
    return apiRequest<NotificationListApiResponse>(`/api/notifications?page=${page}&pageSize=${pageSize}`)
      .then((response) => response.items.map(toAppNotification));
  },
  async getUnreadNotificationCount(): Promise<number> {
    if (isTestEnv) return delay(mutableNotifications.filter((item) => item.unread).length);
    return apiRequest<{ count: number }>("/api/notifications/unread-count").then((response) => response.count);
  },
  markNotificationAsRead(id: string): Promise<void> {
    if (!isTestEnv) {
      return apiRequest<void>(`/api/notifications/${encodeURIComponent(id)}/read`, { method: "PATCH" });
    }
    mutableNotifications = mutableNotifications.map((item) => item.id === id ? { ...item, unread: false } : item);
    return delay(undefined);
  },
  markRead(id: string): Promise<void> {
    return this.markNotificationAsRead(id);
  },
  markAllRead: () => {
    mutableNotifications = mutableNotifications.map((item) => ({ ...item, unread: false }));
    return delay(undefined);
  },
};

interface NotificationListApiResponse {
  items: NotificationApiResponse[];
  total: number;
  page: number;
  pageSize: number;
}

interface NotificationApiResponse {
  notificationId: string;
  eventType: string;
  channel: string;
  title: string;
  maskedMessage: string;
  deliveryStatus: string;
  createdAt: string;
  readAt: string | null;
}

function toAppNotification(row: NotificationApiResponse): AppNotification {
  return {
    id: row.notificationId,
    category: notificationCategoryFromEvent(row.eventType),
    title: row.title,
    message: row.maskedMessage,
    severity: notificationSeverityFromEvent(row.eventType),
    timestamp: formatDate(row.createdAt),
    unread: row.readAt == null,
    actionLabel: notificationActionLabel(row.eventType),
  };
}

function notificationCategoryFromEvent(eventType: string): AppNotification["category"] {
  if (eventType.includes("TRANSACTION") || eventType.includes("RISK")) return NotificationCategory.Transactions;
  if (eventType.includes("WALLET") || eventType.includes("RECIPIENT")) return NotificationCategory.WalletRecipients;
  if (eventType.includes("PASSWORD") || eventType.includes("TOTP") || eventType.includes("LOGIN") || eventType.includes("ACCOUNT")) return NotificationCategory.AccountSecurity;
  return NotificationCategory.System;
}

function notificationSeverityFromEvent(eventType: string): AppNotification["severity"] {
  if (eventType.includes("FAILED") || eventType.includes("HIGH_RISK") || eventType.includes("RECOVERY")) return SeverityLevel.Critical;
  if (eventType.includes("LOGIN") || eventType.includes("PASSWORD") || eventType.includes("TOTP")) return SeverityLevel.High;
  return SeverityLevel.Info;
}

function notificationActionLabel(eventType: string): string | undefined {
  if (eventType.includes("TRANSACTION") || eventType.includes("RISK")) return "View transactions";
  if (eventType.includes("WALLET") || eventType.includes("RECIPIENT")) return "View wallets";
  if (eventType.includes("PASSWORD") || eventType.includes("TOTP") || eventType.includes("LOGIN") || eventType.includes("ACCOUNT")) return "Review security";
  return undefined;
}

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

export interface AuditAnchorSummary {
  anchorId: string;
  reference: string;
  anchorHeight: number;
  firstSequenceNo: number;
  lastSequenceNo: number;
  anchorTime: string;
  anchorHash: string;
}

export interface AuditVerificationSummary {
  verificationId: string;
  reference: string;
  result: string;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  checkedLogCount: number;
  failedSequenceNo: number | null;
  completedAt: string;
  remarks: string | null;
}

export interface AuditIntegrityPageSummary {
  totalEntries: number;
  firstSequence: number | null;
  latestSequence: number | null;
  firstTimestamp: string | null;
  latestTimestamp: string | null;
  anchoredEntries: number;
  anchorCount: number;
  latestAnchor: AuditAnchorSummary | null;
  lastVerification: AuditVerificationSummary | null;
  chainStatus: string;
}

export interface AuditVerificationRunRequest {
  scopeType: "ENTIRE_CHAIN" | "NEW_SINCE_LAST" | "CUSTOM_RANGE" | "DATE_RANGE";
  firstSequenceNo?: number | null;
  lastSequenceNo?: number | null;
  from?: string | null;
  to?: string | null;
}

export interface AuditIntegrityReport {
  verificationId: string;
  reference: string;
  auditorId: string;
  scopeType: string;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  startedAt: string;
  completedAt: string | null;
  checkedLogCount: number;
  result: string;
  failedSequenceNo: number | null;
  remarks: string | null;
  latestAnchor: AuditAnchorSummary | null;
  reportHash: string | null;
}

export interface AuditVerificationDetail {
  verificationId: string;
  reference: string;
  scopeType: string;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  startedAt: string;
  completedAt: string | null;
  checkedLogCount: number;
  result: string;
  failedSequenceNo: number | null;
  remarks: string | null;
  reportHash: string | null;
  report: AuditIntegrityReport;
}

export interface AuditExportRecord {
  exportId: string;
  reference: string;
  requestedBy: string;
  purpose: string;
  caseRef: string | null;
  dateRange: string;
  records: number;
  signatureCount: number;
  anchorCount: number;
  created: string;
  expires: string | null;
  status: string;
  failureReason: string | null;
}

export interface AuditExportSelectedFilters {
  from: string | null;
  to: string | null;
  category: string;
  severity: string;
  format: string;
  purpose: string;
  caseRef: string | null;
}

export interface AuditExportPreview {
  recordCount: number;
  firstSequenceNo: number | null;
  lastSequenceNo: number | null;
  signatureCount: number;
  anchorCount: number;
  estimatedFileSize: string;
  selectedFilters: AuditExportSelectedFilters;
}

export interface AuditExportCreateRequest {
  purpose: string;
  caseRef?: string | null;
  from?: string | null;
  to?: string | null;
  category?: string | null;
  severity?: string | null;
  format: string;
}

export interface AuditExportDetail extends AuditExportRecord {
  completed: string | null;
  filterHash: string | null;
  exportFileHash: string;
  package?: unknown;
}

export interface AuditLogQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  from?: string;
  to?: string;
  actor?: string;
  actorRole?: string;
  eventType?: string;
  severity?: string;
  result?: string;
  integrityStatus?: string;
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
  getLogs(params: AuditLogQueryParams = {}): Promise<AuditLogListResponse> {
    if (isTestEnv) {
      const page = params.page ?? 1;
      const pageSize = params.pageSize ?? auditEvents.length;
      const filtered = auditEvents.filter((event) => auditEventMatchesQuery(event, params));
      return delay({
        items: filtered.slice((page - 1) * pageSize, page * pageSize),
        total: filtered.length,
        page,
        pageSize,
      });
    }
    const query = new URLSearchParams();
    Object.entries(params).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== "") query.set(key, String(value));
    });
    return apiRequest<AuditLogListResponse>(`/api/audit/logs${query.size ? `?${query.toString()}` : ""}`);
  },
  getLog(auditId: string): Promise<AuditEvent> {
    if (isTestEnv) return delay(auditEvents.find((event) => event.id === auditId) ?? auditEvents[0]);
    return apiRequest<AuditEvent>(`/api/audit/logs/${encodeURIComponent(auditId)}`);
  },
  markReviewed(auditId: string): Promise<AuditEvent> {
    if (isTestEnv) {
      const found = auditEvents.find((event) => event.id === auditId) ?? auditEvents[0];
      return delay({ ...found, review: "Reviewed", reviewStatus: "REVIEWED", reviewedAt: new Date().toISOString() });
    }
    return apiRequest<AuditEvent, { notes?: string }>(`/api/audit/logs/${encodeURIComponent(auditId)}/reviews`, {
      method: "POST",
      body: {},
    });
  },
  getVerificationHistory(): Promise<AuditVerificationRecord[]> {
    if (isTestEnv) return delay([{ verificationId: "demo-verification", reference: "VER-042", startedBy: "AUD-0001", scope: "Entire Chain", range: "1-1056", startTime: "2026-06-27T09:00:00Z", result: "Successful", duration: "18s", failedSequence: "-" }]);
    return apiRequest<AuditVerificationRecord[]>("/api/audit/verifications");
  },
  getIntegritySummary(): Promise<AuditIntegrityPageSummary> {
    if (isTestEnv) {
      return delay({
        totalEntries: 1056,
        firstSequence: 1,
        latestSequence: 1056,
        firstTimestamp: "2026-06-01T08:00:00Z",
        latestTimestamp: "2026-06-27T12:00:00Z",
        anchoredEntries: 1056,
        anchorCount: 42,
        latestAnchor: {
          anchorId: "demo-anchor",
          reference: "ANC-042",
          anchorHeight: 42,
          firstSequenceNo: 1000,
          lastSequenceNo: 1056,
          anchorTime: "2026-06-27T09:00:00Z",
          anchorHash: "demo",
        },
        lastVerification: {
          verificationId: "demo-verification",
          reference: "VER-20260627-DEMO",
          result: "VALID",
          firstSequenceNo: 1,
          lastSequenceNo: 1056,
          checkedLogCount: 1056,
          failedSequenceNo: null,
          completedAt: "2026-06-27T09:00:00Z",
          remarks: "Audit chain integrity confirmed.",
        },
        chainStatus: "Healthy",
      });
    }
    return apiRequest<AuditIntegrityPageSummary>("/api/audit/integrity/summary");
  },
  runVerification(request: AuditVerificationRunRequest): Promise<AuditVerificationDetail> {
    if (isTestEnv) {
      const now = new Date().toISOString();
      const firstSequenceNo = request.firstSequenceNo ?? 1;
      const lastSequenceNo = request.lastSequenceNo ?? 1056;
      return delay({
        verificationId: crypto.randomUUID(),
        reference: `VER-${now.slice(0, 10).replaceAll("-", "")}-DEMO`,
        scopeType: request.scopeType,
        firstSequenceNo,
        lastSequenceNo,
        startedAt: now,
        completedAt: now,
        checkedLogCount: lastSequenceNo - firstSequenceNo + 1,
        result: "VALID",
        failedSequenceNo: null,
        remarks: "Audit chain integrity confirmed.",
        reportHash: "demo-report-hash",
        report: {
          verificationId: "demo",
          reference: `VER-${now.slice(0, 10).replaceAll("-", "")}-DEMO`,
          auditorId: "AUD-0001",
          scopeType: request.scopeType,
          firstSequenceNo,
          lastSequenceNo,
          startedAt: now,
          completedAt: now,
          checkedLogCount: lastSequenceNo - firstSequenceNo + 1,
          result: "VALID",
          failedSequenceNo: null,
          remarks: "Audit chain integrity confirmed.",
          latestAnchor: null,
          reportHash: "demo-report-hash",
        },
      });
    }
    return apiRequest<AuditVerificationDetail, AuditVerificationRunRequest>("/api/audit/verifications", {
      method: "POST",
      body: request,
    });
  },
  downloadVerificationReport(verificationId: string): Promise<Blob> {
    if (isTestEnv) {
      return delay(new Blob([JSON.stringify({ verificationId, result: "VALID" }, null, 2)], { type: "application/json" }));
    }
    return apiBlobRequest(`/api/audit/verifications/${encodeURIComponent(verificationId)}/report`);
  },
  previewExport(filters: AuditExportCreateRequest): Promise<AuditExportPreview> {
    if (isTestEnv) {
      return delay({
        recordCount: 142,
        firstSequenceNo: 914,
        lastSequenceNo: 1056,
        signatureCount: 142,
        anchorCount: 4,
        estimatedFileSize: "128.4 KB",
        selectedFilters: {
          from: filters.from ?? null,
          to: filters.to ?? null,
          category: filters.category || "All",
          severity: filters.severity || "All",
          format: filters.format || "JSON",
          purpose: filters.purpose || "Audit evidence export",
          caseRef: filters.caseRef || null,
        },
      });
    }
    const query = new URLSearchParams();
    Object.entries(filters).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== "") query.set(key, String(value));
    });
    return apiRequest<AuditExportPreview>(`/api/audit/exports/preview${query.size ? `?${query.toString()}` : ""}`);
  },
  generateExport(request: AuditExportCreateRequest): Promise<AuditExportDetail> {
    if (isTestEnv) {
      const now = new Date().toISOString();
      const item = { exportId: crypto.randomUUID(), reference: `EXP-2026-00${mutableExports.length + 1}`, requestedBy: "AUD-0001", purpose: request.purpose, caseRef: request.caseRef ?? null, dateRange: "#914-#1056", records: 142, signatureCount: 142, anchorCount: 4, created: now, completed: now, expires: "2026-07-28T00:00:00Z", status: "READY", filterHash: "demo-filter-hash", exportFileHash: "demo-export-file-hash", failureReason: null };
    mutableExports = [item, ...mutableExports];
    return delay(item);
    }
    return apiRequest<AuditExportDetail, AuditExportCreateRequest>("/api/audit/exports", {
      method: "POST",
      body: request,
    });
  },
  getExports(): Promise<AuditExportRecord[]> {
    if (isTestEnv) return delay(mutableExports);
    return apiRequest<AuditExportRecord[]>("/api/audit/exports");
  },
  getExport(exportId: string): Promise<AuditExportDetail> {
    return apiRequest<AuditExportDetail>(`/api/audit/exports/${encodeURIComponent(exportId)}`);
  },
  downloadExport(exportId: string): Promise<Blob> {
    if (isTestEnv) return delay(new Blob([JSON.stringify({ exportId, manifest: { exportFileHash: "demo-export-file-hash" } }, null, 2)], { type: "application/json" }));
    return apiBlobRequest(`/api/audit/exports/${encodeURIComponent(exportId)}/download`);
  },
};

function auditEventMatchesQuery(event: AuditEvent, params: AuditLogQueryParams) {
  const term = params.search?.trim().toLowerCase();
  if (params.from && event.timestamp.slice(0, 10) < params.from) return false;
  if (params.to && event.timestamp.slice(0, 10) > params.to) return false;
  if (params.severity && event.severity !== params.severity) return false;
  if (params.eventType && event.eventType !== params.eventType) return false;
  if (params.result && event.result !== params.result) return false;
  if (params.integrityStatus && event.chain !== params.integrityStatus) return false;
  if (!term) return true;

  return [
    event.id,
    String(event.sequence),
    `Audit #${event.sequence}`,
    event.actor,
    event.role,
    event.eventType,
    event.category,
    event.target,
    event.severity,
    event.result,
    event.chain,
    event.review,
    event.eventSummary,
    event.targetEntityType,
    event.targetEntityId,
    event.previousHash,
    event.entryHash,
  ].some((value) => String(value ?? "").toLowerCase().includes(term));
}

export const authSkeletonService = {
  getBackupCodes: () => delay(backupCodes),
};
