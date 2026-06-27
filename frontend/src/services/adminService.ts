import { AccountStatus, type AdminActionRecord, type AdminUser, type RiskConfiguration, Role } from "../types/domain";
import { mockAdminActions, mockAdminUsers, mockRiskConfiguration, secureDefaultRiskConfiguration } from "../mocks/adminFixtures";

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
    return delay(riskConfiguration);
  },

  async restoreSecureDefaults(): Promise<RiskConfiguration> {
    return delay(secureDefaultRiskConfiguration);
  },

  async previewRiskConfiguration(next: RiskConfiguration): Promise<RiskPreview> {
    const candidates = [
      ["High-Value Transaction Threshold", riskConfiguration.highValueThreshold, next.highValueThreshold, "Changes future risk evaluations."],
      ["Repeated Transaction Count", riskConfiguration.repeatedTransactionCount, next.repeatedTransactionCount, "Changes future risk evaluations."],
      ["Repeated Activity Time Window", riskConfiguration.repeatedActivityWindowHours, next.repeatedActivityWindowHours, "Changes future risk evaluations."],
      ["Medium-Risk Threshold", riskConfiguration.mediumRiskThreshold, next.mediumRiskThreshold, "Changes future risk evaluations."],
      ["High-Risk Threshold", riskConfiguration.highRiskThreshold, next.highRiskThreshold, "Changes future risk evaluations."],
      ["Minimum User Threshold", riskConfiguration.minimumUserThreshold, next.minimumUserThreshold, "May affect saved user thresholds."],
      ["Maximum User Threshold", riskConfiguration.maximumUserThreshold, next.maximumUserThreshold, "May affect saved user thresholds."],
      ["Minimum Repeated Transaction Count", riskConfiguration.minimumRepeatedTransactionCount, next.minimumRepeatedTransactionCount, "May affect saved user thresholds."],
      ["Maximum Repeated Transaction Count", riskConfiguration.maximumRepeatedTransactionCount, next.maximumRepeatedTransactionCount, "May affect saved user thresholds."],
      ["Minimum Time Window", riskConfiguration.minimumTimeWindowHours, next.minimumTimeWindowHours, "May affect saved user thresholds."],
      ["Maximum Time Window", riskConfiguration.maximumTimeWindowHours, next.maximumTimeWindowHours, "May affect saved user thresholds."],
    ] as const;
    const changes = candidates
      .filter(([, previousValue, newValue]) => previousValue !== newValue)
      .map(([field, previousValue, newValue, impact]) => ({
        field,
        previousValue: String(previousValue),
        newValue: String(newValue),
        impact,
      }));
    return delay({ changes, warnings: [], affectedUserConfigurations: changes.length > 0 ? 12 : 0 });
  },

  async updateRiskConfiguration(next: RiskConfiguration, request: AdminActionRequest): Promise<RiskConfiguration> {
    if (!request.reason.trim()) throw new Error("Reason is required.");
    riskConfiguration = { ...next, lastUpdated: "2026-06-27 16:30" };
    addAction("Risk Config Updated", users[0]);
    return delay(riskConfiguration);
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
