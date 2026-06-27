import { AccountStatus, type CurrentUser, Role } from "../types/domain";

export interface LoginRequest {
  email: string;
  password: string;
}

export interface TotpSetup {
  qrCodeImageUrl?: string;
  provisioningUri: string;
  manualKey: string;
}

const mockUsers: Record<Role, CurrentUser> = {
  [Role.User]: {
    id: "USR-0001",
    displayName: "Standard User",
    email: "user@example.com",
    role: Role.User,
    status: AccountStatus.Active,
  },
  [Role.Administrator]: {
    id: "ADM-0001",
    displayName: "Admin",
    email: "admin@aegis.example",
    role: Role.Administrator,
    status: AccountStatus.Active,
  },
  [Role.Auditor]: {
    id: "AUD-0001",
    displayName: "Auditor",
    email: "auditor@aegis.example",
    role: Role.Auditor,
    status: AccountStatus.Active,
  },
};

const useMockApi = import.meta.env.VITE_USE_MOCK_API !== "false";

export const authService = {
  async loginAs(role: Role): Promise<CurrentUser> {
    if (!useMockApi) {
      throw new Error("Real authentication endpoints are not implemented yet.");
    }
    if (role === Role.Administrator) return mockUsers.Administrator;
    if (role === Role.Auditor) return mockUsers.Auditor;
    return mockUsers.User;
  },

  async getTotpSetup(): Promise<TotpSetup> {
    return {
      provisioningUri: "otpauth://totp/AegisVault:user@example.com?secret=AEGV7K2MNP4RX9QT&issuer=AegisVault",
      manualKey: "AEGV 7K2M NP4R X9QT",
    };
  },

  async verifyRegistrationTotp(code: string): Promise<void> {
    if (code !== "123456") {
      throw new Error("Invalid verification code.");
    }
  },
};
