import { auditEvents, backupCodes, notifications, recipients, transactions, wallets } from "../mocks/appFixtures";
import { apiRequest } from "./apiClient";
import { RiskLevel, type AppNotification, type AuditEvent, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../types/domain";

function assertMockMode() {
  // Real endpoints for wallet/transaction/notification/audit data aren't wired yet, so mocks
  // stay active in every build. Restore a VITE_USE_MOCK_API gate once real services exist.
}

function delay<T>(value: T, ms = 70): Promise<T> {
  assertMockMode();
  return new Promise((resolve) => window.setTimeout(() => resolve(structuredClone(value)), ms));
}

let mutableNotifications = structuredClone(notifications);
let mutableExports = [
  { reference: "EXP-2026-001", purpose: "Quarterly compliance review", records: 142, created: "2026-06-20", expires: "2026-07-20", status: "Ready" },
];

export const userDashboardService = {
  getDashboard: () => delay({
    wallets,
    recipients,
    transactions,
    alerts: mutableNotifications.slice(0, 3),
    metrics: { activeWallets: 3, trustedRecipients: recipients.length, monthTransactions: 22, pendingHighRisk: 3 },
  }),
};

// Under Vitest (MODE === "test") keep returning mock fixtures so the skeleton
// route tests stay hermetic; on the dev server and in production hit the real API.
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

export const transactionService = {
  getTransactions: (): Promise<TransactionRecord[]> => delay(transactions),
  getTransaction: (transactionId: string): Promise<TransactionRecord> => delay(transactions.find((tx) => tx.id === transactionId) ?? transactions[0]),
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

export const notificationService = {
  getNotifications: (): Promise<AppNotification[]> => delay(mutableNotifications),
  markRead: (id: string) => {
    mutableNotifications = mutableNotifications.map((item) => item.id === id ? { ...item, unread: false } : item);
    return delay(undefined);
  },
  markAllRead: () => {
    mutableNotifications = mutableNotifications.map((item) => ({ ...item, unread: false }));
    return delay(undefined);
  },
};

export const auditService = {
  getOverview: () => delay({ events: auditEvents, total: 1036, critical: 23, chainStatus: "Healthy", latestAnchor: "ANC-042" }),
  getLogs: (): Promise<AuditEvent[]> => delay(auditEvents),
  getLog: (auditId: string): Promise<AuditEvent> => delay(auditEvents.find((event) => event.id === auditId) ?? auditEvents[0]),
  getVerificationHistory: () => delay([{ reference: "VER-042", scope: "Entire Chain", range: "1-1056", result: "Successful", duration: "18s", failedSequence: "-" }]),
  previewExport: () => delay({ recordCount: 142, sequenceRange: "#914-#1056", signatures: 142, anchors: 4, size: "2.4 MB" }),
  generateExport: (purpose: string) => {
    const item = { reference: `EXP-2026-00${mutableExports.length + 1}`, purpose, records: 142, created: "2026-06-28", expires: "2026-07-28", status: "Ready" };
    mutableExports = [item, ...mutableExports];
    return delay(item);
  },
  getExports: () => delay(mutableExports),
};

export const authSkeletonService = {
  getBackupCodes: () => delay(backupCodes),
};