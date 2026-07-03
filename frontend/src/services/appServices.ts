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

export const walletService = {
  getWallets: (): Promise<WalletProfile[]> => delay(wallets),
  getWallet: (walletId: string): Promise<WalletProfile> => delay(wallets.find((wallet) => wallet.id === walletId) ?? wallets[0]),
};

export const recipientService = {
  getRecipients: (): Promise<TrustedRecipient[]> => delay(recipients),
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
