import { AccountStatus, type AdminActionRecord, type AdminUser, type AdminUserHistoryEntry, type RiskConfiguration, Role } from "../types/domain";
import { mockAdminActions, mockAdminUsers, mockRiskConfiguration, secureDefaultRiskConfiguration } from "../mocks/adminFixtures";
import { apiRequest } from "./apiClient";

export interface AdminUserQuery {
  search?: string;
  status?: AccountStatus | "All";
  role?: Role | "All";
  lastLogin?: "All" | "Today" | "This week" | "Older";
  page?: number;
  pageSize?: number;
}

export interface AdminUserResult {
  users: AdminUser[];
  total: number;
}

export interface AdminDashboard {
  totals: {
    totalUsers: number;
    active: number;
    locked: number;
    disabled: number;
    passwordReset: number;
    needAttention: number;
  };
  attentionUsers: AdminUser[];
  recentActions: AdminActionRecord[];
  riskSummary: RiskConfiguration;
}

export interface AdminActionRequest {
  reason: string;
  revokeSessions?: boolean;
}

export interface RiskPreview {
  changes: Array<{ field: string; previousValue: string; newValue: string; impact: string }>;
  warnings: string[];
  affectedUserConfigurations: number;
}

function delay<T>(value: T, ms = 80): Promise<T> {
  return new Promise((resolve) => {
    window.setTimeout(() => resolve(structuredClone(value)), ms);
  });
}

// vitest keeps using fixtures so tests stay offline, dev/prod hit the real AdminController (FR-6.1/6.2)
const isTestEnv = import.meta.env.MODE === "test" || import.meta.env.VITE_USE_MOCK_API === "true";

// dev/prod start empty and fill from the real API; only test mode seeds fixtures, so no
// fabricated admin history or risk config ships to production
let users = isTestEnv ? structuredClone(mockAdminUsers) : [];
let actions = isTestEnv ? structuredClone(mockAdminActions) : [];
let riskConfiguration = isTestEnv ? structuredClone(mockRiskConfiguration) : secureDefaultRiskConfiguration;

interface AdminUserSummaryApi {
  userId: string;
  email: string;
  displayName: string | null;
  role: string;
  accountStatus: string;
  createdAt: string;
  updatedAt: string;
  lastLoginAt: string | null;
}

// slim admin-history row from /api/admin/actions (no hashes/signatures/IPs by design)
export interface AdminActionApi {
  auditLogId: string;
  eventType: string;
  actorId: string;
  targetUserId: string | null;
  summary: string;
  occurredAt: string;
}

const adminEventLabels: Record<string, string> = {
  ADMIN_ACCOUNT_DISABLED: "Account Disabled",
  ADMIN_ACCOUNT_ENABLED: "Account Enabled",
  ADMIN_ACCOUNT_UNLOCKED: "Account Unlocked",
  ADMIN_PASSWORD_RESET_FORCED: "Password Reset Required",
  ADMIN_ACTION: "Administrative Action",
};

// short, non-reversible label for a raw actor/target id (mirrors the auditor "usr-0x…" style).
// The slim DTO exposes ids, not emails, so we never surface a real address here.
function shortActor(id: string | null): string {
  if (!id) return "—";
  return `usr-0x${id.replace(/-/g, "").slice(0, 4)}`;
}

// exported for unit testing: vitest is pinned to the offline fixture path, so the API-mapping
// branch can only be exercised by calling the mapper directly
export function mapAdminAction(row: AdminActionApi): AdminActionRecord {
  return {
    id: row.auditLogId,
    actionType: adminEventLabels[row.eventType] ?? row.eventType,
    maskedTargetUser: shortActor(row.targetUserId),
    administratorId: shortActor(row.actorId),
    relativeTime: formatSgt(row.occurredAt),
    // the audit filter only records successful (2xx) mutations, so every row here is a success
    result: "Success",
  };
}

// "MM DD YYYY HH:MM:SS" in Singapore time
function formatSgt(iso: string | null | undefined): string {
  if (!iso) return "Never";
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  const parts = new Intl.DateTimeFormat("en-US", {
    timeZone: "Asia/Singapore",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hourCycle: "h23",
  }).formatToParts(date).reduce<Record<string, string>>((acc, part) => {
    acc[part.type] = part.value;
    return acc;
  }, {});
  return `${parts.month} ${parts.day} ${parts.year} ${parts.hour}:${parts.minute}:${parts.second}`;
}

// session-local action log for the details drawer, resets on refresh (audit log module is the real record)
interface AdminActionLogEntry {
  userId: string;
  label: string;
  reason: string;
  at: string;
}

const sessionActionLog: AdminActionLogEntry[] = [];

function recordAction(userId: string, label: string, reason: string) {
  sessionActionLog.unshift({ userId, label, reason: reason.trim() || "not recorded", at: formatSgt(new Date().toISOString()) });
}

function historyFor(userId: string) {
  return sessionActionLog
    .filter((entry) => entry.userId === userId)
    .map((entry) => ({ label: `${entry.label} — ${entry.reason}`, at: entry.at }));
}

function latestDisableReason(userId: string) {
  return sessionActionLog.find((entry) => entry.userId === userId && entry.label.startsWith("Disabled"))?.reason;
}

function mapRole(role: string): Role {
  if (role === "ADMINISTRATOR") return Role.Administrator;
  if (role === "AUDITOR") return Role.Auditor;
  return Role.User;
}

function mapStatus(status: string): AccountStatus {
  if (status === "LOCKED") return AccountStatus.Locked;
  if (status === "DISABLED") return AccountStatus.Disabled;
  if (status === "PENDING_VERIFICATION") return AccountStatus.PendingVerification;
  return AccountStatus.Active;
}

function maskEmail(email: string): string {
  const [local, domain] = email.split("@");
  if (!domain) return email;
  const shown = local.slice(0, 2);
  return `${shown}${"*".repeat(Math.max(1, local.length - shown.length))}@${domain}`;
}

function mapAdminUser(row: AdminUserSummaryApi): AdminUser {
  const status = mapStatus(row.accountStatus);
  return {
    id: row.userId,
    displayName: row.displayName ?? row.email,
    maskedEmail: maskEmail(row.email),
    role: mapRole(row.role),
    status,
    failedLogins: 0,
    lastLogin: formatSgt(row.lastLoginAt),
    passwordResetRequired: false,
    createdAt: formatSgt(row.createdAt),
    activeSessions: 0,
    disabledAt: status === AccountStatus.Disabled ? formatSgt(row.updatedAt) : undefined,
    disabledReason: latestDisableReason(row.userId),
    // history is fetched lazily per user when the details drawer opens (getUserHistory), not
    // eagerly for every row in the list
    history: [],
  };
}

async function fetchMappedUsers(): Promise<AdminUser[]> {
  const rows = await apiRequest<AdminUserSummaryApi[]>("/api/admin/users");
  return rows.map(mapAdminUser);
}

const riskParameterCodes = {
  highValue: "HIGH_VALUE_TRANSACTION_THRESHOLD",
  repeatedCount: "REPEATED_TRANSACTION_COUNT",
  timeWindow: "REPEATED_ACTIVITY_WINDOW_HOURS",
  mediumRisk: "MEDIUM_RISK_THRESHOLD",
  highRisk: "HIGH_RISK_THRESHOLD",
} as const;

interface RiskParameterResponse {
  parameterCode: string;
  defaultValue?: string | null;
  minValue?: string | null;
  maxValue?: string | null;
  updatedAt: string;
}

interface UpdateSystemRiskParameterRequest {
  parameterCode: string;
  defaultValue: string;
  minValue?: string | null;
  maxValue?: string | null;
}

function readRiskNumber(parameters: RiskParameterResponse[], parameterCode: string, key: "defaultValue" | "minValue" | "maxValue", fallback: number) {
  const parameter = parameters.find((item) => item.parameterCode === parameterCode);
  const rawValue = (() => {
    if (!parameter) return fallback;
    switch (key) {
      case "defaultValue":
        return parameter.defaultValue;
      case "minValue":
        return parameter.minValue;
      case "maxValue":
        return parameter.maxValue;
    }
  })();
  const value = Number(rawValue ?? fallback);
  return Number.isFinite(value) ? value : fallback;
}

function mapRiskConfiguration(parameters: RiskParameterResponse[]): RiskConfiguration {
  const latest = parameters.map((parameter) => parameter.updatedAt).sort().at(-1) ?? new Date().toISOString();

  return {
    highValueThreshold: readRiskNumber(parameters, riskParameterCodes.highValue, "defaultValue", secureDefaultRiskConfiguration.highValueThreshold),
    repeatedTransactionCount: readRiskNumber(parameters, riskParameterCodes.repeatedCount, "defaultValue", secureDefaultRiskConfiguration.repeatedTransactionCount),
    repeatedActivityWindowHours: readRiskNumber(parameters, riskParameterCodes.timeWindow, "defaultValue", secureDefaultRiskConfiguration.repeatedActivityWindowHours),
    mediumRiskThreshold: readRiskNumber(parameters, riskParameterCodes.mediumRisk, "defaultValue", secureDefaultRiskConfiguration.mediumRiskThreshold),
    highRiskThreshold: readRiskNumber(parameters, riskParameterCodes.highRisk, "defaultValue", secureDefaultRiskConfiguration.highRiskThreshold),
    minimumUserThreshold: readRiskNumber(parameters, riskParameterCodes.highValue, "minValue", secureDefaultRiskConfiguration.minimumUserThreshold),
    maximumUserThreshold: readRiskNumber(parameters, riskParameterCodes.highValue, "maxValue", secureDefaultRiskConfiguration.maximumUserThreshold),
    minimumRepeatedTransactionCount: readRiskNumber(parameters, riskParameterCodes.repeatedCount, "minValue", secureDefaultRiskConfiguration.minimumRepeatedTransactionCount),
    maximumRepeatedTransactionCount: readRiskNumber(parameters, riskParameterCodes.repeatedCount, "maxValue", secureDefaultRiskConfiguration.maximumRepeatedTransactionCount),
    minimumTimeWindowHours: readRiskNumber(parameters, riskParameterCodes.timeWindow, "minValue", secureDefaultRiskConfiguration.minimumTimeWindowHours),
    maximumTimeWindowHours: readRiskNumber(parameters, riskParameterCodes.timeWindow, "maxValue", secureDefaultRiskConfiguration.maximumTimeWindowHours),
    lastUpdated: latest,
  };
}

function buildRiskParameterUpdates(config: RiskConfiguration): UpdateSystemRiskParameterRequest[] {
  return [
    {
      parameterCode: riskParameterCodes.highValue,
      defaultValue: String(config.highValueThreshold),
      minValue: String(config.minimumUserThreshold),
      maxValue: String(config.maximumUserThreshold),
    },
    {
      parameterCode: riskParameterCodes.repeatedCount,
      defaultValue: String(config.repeatedTransactionCount),
      minValue: String(config.minimumRepeatedTransactionCount),
      maxValue: String(config.maximumRepeatedTransactionCount),
    },
    {
      parameterCode: riskParameterCodes.timeWindow,
      defaultValue: String(config.repeatedActivityWindowHours),
      minValue: String(config.minimumTimeWindowHours),
      maxValue: String(config.maximumTimeWindowHours),
    },
    {
      parameterCode: riskParameterCodes.mediumRisk,
      defaultValue: String(config.mediumRiskThreshold),
    },
    {
      parameterCode: riskParameterCodes.highRisk,
      defaultValue: String(config.highRiskThreshold),
    },
  ];
}

function findUser(userId: string) {
  const user = users.find((item) => item.id === userId);
  if (!user) throw new Error("Account action could not be completed.");
  return user;
}

function addAction(actionType: string, target: AdminUser) {
  actions = [
    {
      id: `ACT-${String(actions.length + 1).padStart(3, "0")}`,
      actionType,
      maskedTargetUser: target.maskedEmail,
      administratorId: "admin@aegis",
      relativeTime: "just now",
      result: "Success",
    },
    ...actions,
  ];
}

function addSystemAction(actionType: string) {
  actions = [
    {
      id: `ACT-${String(actions.length + 1).padStart(3, "0")}`,
      actionType,
      maskedTargetUser: "System Risk Configuration",
      administratorId: "admin@aegis",
      relativeTime: "just now",
      result: "Success",
    },
    ...actions,
  ];
}

function applyQuery(source: AdminUser[], query: AdminUserQuery = {}) {
  let result = [...source];
  const normalizedSearch = query.search?.trim().toLowerCase();
  if (normalizedSearch) {
    result = result.filter(
      (user) =>
        user.id.toLowerCase().includes(normalizedSearch) ||
        user.displayName.toLowerCase().includes(normalizedSearch) ||
        user.maskedEmail.toLowerCase().includes(normalizedSearch),
    );
  }
  if (query.status && query.status !== "All") {
    result = result.filter((user) => user.status === query.status);
  }
  if (query.role && query.role !== "All") {
    result = result.filter((user) => user.role === query.role);
  }
  const total = result.length;
  const page = query.page ?? 1;
  const pageSize = query.pageSize ?? 8;
  const start = (page - 1) * pageSize;
  return { users: result.slice(start, start + pageSize), total };
}

export const adminService = {
  async getAdminDashboard(): Promise<AdminDashboard> {
    const sourceUsers = isTestEnv ? users : await fetchMappedUsers();
    const totals = {
      totalUsers: sourceUsers.length,
      active: sourceUsers.filter((user) => user.status === AccountStatus.Active).length,
      locked: sourceUsers.filter((user) => user.status === AccountStatus.Locked).length,
      disabled: sourceUsers.filter((user) => user.status === AccountStatus.Disabled).length,
      passwordReset: sourceUsers.filter((user) => user.status === AccountStatus.PasswordResetRequired).length,
      needAttention: sourceUsers.filter((user) => user.attentionReason).length,
    };
    return delay({
      totals,
      attentionUsers: sourceUsers.filter((user) => user.attentionReason).slice(0, 5),
      recentActions: isTestEnv ? actions.slice(0, 4) : actions.filter((action) => sourceUsers.some((user) => action.maskedTargetUser === user.maskedEmail)).slice(0, 4),
      riskSummary: isTestEnv ? riskConfiguration : await this.getRiskConfiguration(),
    });
  },

  async getUsers(query?: AdminUserQuery): Promise<AdminUserResult> {
    if (isTestEnv) return delay(applyQuery(users, query));
    return applyQuery(await fetchMappedUsers(), query ?? {});
  },

  async getUserDetails(userId: string): Promise<AdminUser> {
    if (isTestEnv) return delay(findUser(userId));
    const found = (await fetchMappedUsers()).find((item) => item.id === userId);
    if (!found) throw new Error("Account not found.");
    return found;
  },

  async disableUser(userId: string, request: AdminActionRequest): Promise<AdminUser> {
    if (!isTestEnv) {
      // send the reason so AdminActionAuditFilter folds it into the immutable audit summary
      const row = await apiRequest<AdminUserSummaryApi, AdminActionRequest>(`/api/admin/users/${userId}/disable`, { method: "POST", body: request });
      recordAction(userId, "Disabled (sessions revoked)", request.reason);
      return mapAdminUser(row);
    }
    if (request.reason.toLowerCase().includes("fail")) throw new Error("Action failed.");
    const user = findUser(userId);
    user.status = AccountStatus.Disabled;
    user.disabledAt = "2026-06-27 16:20";
    user.disabledReason = request.reason;
    user.activeSessions = request.revokeSessions ? 0 : user.activeSessions;
    user.attentionReason = "Disabled by admin";
    addAction("Account Disabled", user);
    return delay(user);
  },

  async enableUser(userId: string, request: AdminActionRequest): Promise<AdminUser> {
    if (!isTestEnv) {
      const row = await apiRequest<AdminUserSummaryApi, AdminActionRequest>(`/api/admin/users/${userId}/enable`, { method: "POST", body: request });
      recordAction(userId, "Enabled", request.reason);
      return mapAdminUser(row);
    }
    if (request.reason.toLowerCase().includes("fail")) throw new Error("Action failed.");
    const user = findUser(userId);
    user.status = AccountStatus.Active;
    user.disabledAt = undefined;
    user.disabledReason = undefined;
    user.attentionReason = undefined;
    addAction("Account Enabled", user);
    return delay(user);
  },

  async unlockUser(userId: string, request: AdminActionRequest): Promise<AdminUser> {
    if (!isTestEnv) {
      const row = await apiRequest<AdminUserSummaryApi, AdminActionRequest>(`/api/admin/users/${userId}/unlock`, { method: "POST", body: request });
      recordAction(userId, "Unlocked", request.reason);
      return mapAdminUser(row);
    }
    if (request.reason.toLowerCase().includes("fail")) throw new Error("Action failed.");
    const user = findUser(userId);
    user.status = AccountStatus.Active;
    user.failedLogins = 0;
    user.lockedAt = undefined;
    user.attentionReason = undefined;
    addAction("Account Unlocked", user);
    return delay(user);
  },

  async forcePasswordReset(userId: string, request: AdminActionRequest): Promise<AdminUser> {
    if (!isTestEnv) {
      await apiRequest<{ message: string }, AdminActionRequest>(`/api/admin/users/${userId}/force-password-reset`, { method: "POST", body: request });
      recordAction(userId, "Password reset initiated", request.reason);
      const found = (await fetchMappedUsers()).find((item) => item.id === userId);
      if (!found) throw new Error("Account not found.");
      return found;
    }
    if (request.reason.toLowerCase().includes("fail")) throw new Error("Action failed.");
    const user = findUser(userId);
    user.status = AccountStatus.PasswordResetRequired;
    user.passwordResetRequired = true;
    user.activeSessions = request.revokeSessions ? 0 : user.activeSessions;
    user.attentionReason = "Admin-required reset";
    addAction("Password Reset Required", user);
    return delay(user);
  },

  async getRiskConfiguration(): Promise<RiskConfiguration> {
    if (isTestEnv) return delay(structuredClone(riskConfiguration));
    const parameters = await apiRequest<RiskParameterResponse[]>("/api/risk/system-parameters");
    return mapRiskConfiguration(parameters);
  },

  async restoreSecureDefaults(): Promise<RiskConfiguration> {
    return structuredClone(secureDefaultRiskConfiguration);
  },

  async previewRiskConfiguration(next: RiskConfiguration): Promise<RiskPreview> {
    const current = await this.getRiskConfiguration();
    const candidates = [
      ["High-Value Transaction Threshold", current.highValueThreshold, next.highValueThreshold, "Changes future risk evaluations."],
      ["Repeated Transaction Count", current.repeatedTransactionCount, next.repeatedTransactionCount, "Changes future risk evaluations."],
      ["Repeated Activity Time Window", current.repeatedActivityWindowHours, next.repeatedActivityWindowHours, "Changes future risk evaluations."],
      ["Medium-Risk Threshold", current.mediumRiskThreshold, next.mediumRiskThreshold, "Changes future risk evaluations."],
      ["High-Risk Threshold", current.highRiskThreshold, next.highRiskThreshold, "Changes future risk evaluations."],
      ["Minimum User Threshold", current.minimumUserThreshold, next.minimumUserThreshold, "May affect saved user thresholds."],
      ["Maximum User Threshold", current.maximumUserThreshold, next.maximumUserThreshold, "May affect saved user thresholds."],
      ["Minimum Repeated Transaction Count", current.minimumRepeatedTransactionCount, next.minimumRepeatedTransactionCount, "May affect saved user thresholds."],
      ["Maximum Repeated Transaction Count", current.maximumRepeatedTransactionCount, next.maximumRepeatedTransactionCount, "May affect saved user thresholds."],
      ["Minimum Time Window", current.minimumTimeWindowHours, next.minimumTimeWindowHours, "May affect saved user thresholds."],
      ["Maximum Time Window", current.maximumTimeWindowHours, next.maximumTimeWindowHours, "May affect saved user thresholds."],
    ] as const;
    const changes = candidates
      .filter(([, previousValue, newValue]) => previousValue !== newValue)
      .map(([field, previousValue, newValue, impact]) => ({
        field,
        previousValue: String(previousValue),
        newValue: String(newValue),
        impact,
      }));
    return { changes, warnings: [], affectedUserConfigurations: changes.length > 0 ? 12 : 0 };
  },

  async updateRiskConfiguration(next: RiskConfiguration, request: AdminActionRequest): Promise<RiskConfiguration> {
    if (!request.reason.trim()) throw new Error("Reason is required.");
    if (isTestEnv) {
      riskConfiguration = structuredClone(next);
      addSystemAction("Risk Config Updated");
      return delay(structuredClone(riskConfiguration));
    }
    const parameters = await apiRequest<RiskParameterResponse[], UpdateSystemRiskParameterRequest[]>("/api/risk/system-parameters", {
      method: "PUT",
      body: buildRiskParameterUpdates(next),
    });
    addSystemAction("Risk Config Updated");
    return mapRiskConfiguration(parameters);
  },

  async getAdministratorActionHistory(): Promise<AdminActionRecord[]> {
    if (isTestEnv) return delay(actions);
    const rows = await apiRequest<AdminActionApi[]>("/api/admin/actions");
    return rows.map(mapAdminAction);
  },

  // per-user admin action history for the details drawer; fetched on demand so the list view
  // doesn't issue a request per row
  async getUserHistory(userId: string): Promise<AdminUserHistoryEntry[]> {
    if (isTestEnv) return delay(historyFor(userId));
    const rows = await apiRequest<AdminActionApi[]>(`/api/admin/users/${userId}/history`);
    return rows.map((row) => ({ label: row.summary, at: formatSgt(row.occurredAt) }));
  },

  __resetMocks() {
    users = structuredClone(mockAdminUsers);
    actions = structuredClone(mockAdminActions);
    riskConfiguration = structuredClone(mockRiskConfiguration);
  },
};
