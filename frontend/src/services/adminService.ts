import { AccountStatus, type AdminActionRecord, type AdminUser, type RiskConfiguration, Role } from "../types/domain";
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

const useMockApi = import.meta.env.VITE_USE_MOCK_API === "true";

function assertMockMode() {
  if (!useMockApi || !import.meta.env.DEV) {
    throw new Error("Administrator API endpoints are not available. Enable VITE_USE_MOCK_API=true in development only.");
  }
}

function delay<T>(value: T, ms = 80): Promise<T> {
  assertMockMode();
  return new Promise((resolve) => {
    window.setTimeout(() => resolve(structuredClone(value)), ms);
  });
}

let users = structuredClone(mockAdminUsers);
let actions = structuredClone(mockAdminActions);
let riskConfiguration = structuredClone(mockRiskConfiguration);

const devAdminUserId = "22222222-2222-2222-2222-222222222222";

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
  const value = Number(parameters.find((parameter) => parameter.parameterCode === parameterCode)?.[key] ?? fallback);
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

function applyQuery(query: AdminUserQuery = {}) {
  let result = [...users];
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
    const totals = {
      totalUsers: users.length,
      active: users.filter((user) => user.status === AccountStatus.Active).length,
      locked: users.filter((user) => user.status === AccountStatus.Locked).length,
      disabled: users.filter((user) => user.status === AccountStatus.Disabled).length,
      passwordReset: users.filter((user) => user.status === AccountStatus.PasswordResetRequired).length,
      needAttention: users.filter((user) => user.attentionReason).length,
    };
    return delay({
      totals,
      attentionUsers: users.filter((user) => user.attentionReason).slice(0, 5),
      recentActions: actions.slice(0, 4),
      riskSummary: riskConfiguration,
    });
  },

  async getUsers(query?: AdminUserQuery): Promise<AdminUserResult> {
    return delay(applyQuery(query));
  },

  async getUserDetails(userId: string): Promise<AdminUser> {
    return delay(findUser(userId));
  },

  async disableUser(userId: string, request: AdminActionRequest): Promise<AdminUser> {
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
    const parameters = await apiRequest<RiskParameterResponse[], UpdateSystemRiskParameterRequest[]>(`/api/risk/system-parameters?adminUserId=${devAdminUserId}`, {
      method: "PUT",
      body: buildRiskParameterUpdates(next),
    });
    addAction("Risk Config Updated", users[0]);
    return mapRiskConfiguration(parameters);
  },

  async getAdministratorActionHistory(): Promise<AdminActionRecord[]> {
    return delay(actions);
  },

  __resetMocks() {
    users = structuredClone(mockAdminUsers);
    actions = structuredClone(mockAdminActions);
    riskConfiguration = structuredClone(mockRiskConfiguration);
  },
};
