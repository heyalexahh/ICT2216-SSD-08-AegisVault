import { backupCodes } from "../mocks/appFixtures";
import { AccountStatus, type CurrentUser, Role } from "../types/domain";

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegistrationRequest {
  displayName: string;
  email: string;
  password: string;
}

export interface TotpSetup {
  qrCodeImageUrl?: string;
  provisioningUri: string;
  manualKey: string;
}

export const passwordRules = [
  { id: "length", label: "At least 12 characters", test: (value: string) => value.length >= 12 },
  { id: "letter", label: "Includes uppercase and lowercase letters", test: (value: string) => /[a-z]/.test(value) && /[A-Z]/.test(value) },
  { id: "number", label: "Includes a number", test: (value: string) => /\d/.test(value) },
  { id: "symbol", label: "Includes a symbol", test: (value: string) => /[^A-Za-z0-9]/.test(value) },
];

const mockUsers: Record<Role, CurrentUser> = {
  [Role.User]: {
    id: "11111111-1111-1111-1111-111111111111",
    displayName: "Standard User",
    email: "user@example.com",
    role: Role.User,
    status: AccountStatus.Active,
  },
  [Role.Administrator]: {
    id: "22222222-2222-2222-2222-222222222222",
    displayName: "Admin",
    email: "admin@aegis.example",
    role: Role.Administrator,
    status: AccountStatus.Active,
  },
  [Role.Auditor]: {
    id: "33333333-3333-3333-3333-333333333333",
    displayName: "Auditor",
    email: "auditor@aegis.example",
    role: Role.Auditor,
    status: AccountStatus.Active,
  },
};

let pendingLoginUser: CurrentUser | null = null;
let pendingRegistration: RegistrationRequest | null = null;
let registrationTotpVerified = false;
let issuedBackupCodes: string[] = [];

function assertMockMode() {
  if (import.meta.env.VITE_USE_MOCK_API !== "true" || !import.meta.env.DEV) {
    throw new Error("Authentication endpoints are not available.");
  }
}

function delay<T>(value: T, ms = 150): Promise<T> {
  assertMockMode();
  return new Promise((resolve) => window.setTimeout(() => resolve(structuredClone(value)), ms));
}

function selectMockUser(email: string): CurrentUser {
  const normalized = email.trim().toLowerCase();
  if (normalized.startsWith("admin")) return mockUsers.Administrator;
  if (normalized.startsWith("auditor")) return mockUsers.Auditor;
  return mockUsers.User;
}

export const authService = {
  async loginAs(role: Role): Promise<CurrentUser> {
    assertMockMode();
    if (role === Role.Administrator) return delay(mockUsers.Administrator);
    if (role === Role.Auditor) return delay(mockUsers.Auditor);
    return delay(mockUsers.User);
  },

  async beginPasswordLogin(request: LoginRequest): Promise<void> {
    if (!request.email.trim() || !request.password) {
      throw new Error("Invalid credentials.");
    }
    pendingLoginUser = selectMockUser(request.email);
    await delay(undefined);
  },

  async verifyLoginTotp(code: string): Promise<CurrentUser> {
    if (!pendingLoginUser || !/^\d{6}$/.test(code)) {
      throw new Error("Invalid verification code.");
    }
    const user = pendingLoginUser;
    pendingLoginUser = null;
    return delay(user);
  },

  async beginRegistration(request: RegistrationRequest): Promise<void> {
    if (!request.displayName.trim() || !request.email.trim() || !passwordRules.every((rule) => rule.test(request.password))) {
      throw new Error("Unable to create account.");
    }
    pendingRegistration = request;
    registrationTotpVerified = false;
    issuedBackupCodes = [];
    await delay(undefined);
  },

  async getTotpSetup(): Promise<TotpSetup> {
    return delay({
      provisioningUri: "otpauth://totp/AegisVault:user@example.com?issuer=AegisVault",
      manualKey: "AEGV 7K2M NP4R X9QT",
    });
  },

  async verifyRegistrationTotp(code: string): Promise<void> {
    if (code !== "123456") {
      throw new Error("Invalid verification code.");
    }
    pendingRegistration ??= { displayName: "Preview User", email: "user@example.com", password: "PreviewPass!123" };
    registrationTotpVerified = true;
    await delay(undefined);
  },

  async getRegistrationBackupCodes(): Promise<string[]> {
    if (!registrationTotpVerified) {
      throw new Error("Two-factor verification is required.");
    }
    issuedBackupCodes = issuedBackupCodes.length > 0 ? issuedBackupCodes : backupCodes;
    return delay(issuedBackupCodes);
  },

  clearRegistrationBackupCodes(): void {
    issuedBackupCodes = [];
  },

  async completeRegistration(): Promise<void> {
    if (!registrationTotpVerified) {
      throw new Error("Registration is incomplete.");
    }
    pendingRegistration = null;
    registrationTotpVerified = false;
    issuedBackupCodes = [];
    await delay(undefined);
  },
};
