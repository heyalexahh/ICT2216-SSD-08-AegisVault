import type { CurrentUser } from "../types/domain";

export interface ActiveSession {
  id: string;
  browser: string;
  operatingSystem: string;
  approximateLocation: string;
  lastActive: string;
  current: boolean;
}

export interface PrivacySettings {
  privacyMode: boolean;
  maskWalletAddresses: boolean;
  maskTransactionAmounts: boolean;
  maskDashboardValues: boolean;
}

export const settingsService = {
  async getSessions(): Promise<ActiveSession[]> {
    return [
      {
        id: "SES-001",
        browser: "Chrome",
        operatingSystem: "Windows",
        approximateLocation: "Singapore",
        lastActive: "now",
        current: true,
      },
      {
        id: "SES-002",
        browser: "Edge",
        operatingSystem: "Windows",
        approximateLocation: "Singapore",
        lastActive: "2h ago",
        current: false,
      },
    ];
  },

  async savePrivacySettings(settings: PrivacySettings): Promise<PrivacySettings> {
    return settings;
  },

  async changePassword(): Promise<void> {
    return;
  },

  async replaceTotp(): Promise<void> {
    return;
  },

  getProfile(user: CurrentUser | null) {
    return user;
  },
};
