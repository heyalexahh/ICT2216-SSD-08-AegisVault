import { apiRequest } from "./apiClient";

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

// FR-1.4: shape of GET /api/WebPortal/me
export interface AccountProfile {
  id: string;
  email: string;
  displayName: string;
  role: string;
  status: string;
  createdAt: string;
  lastLoginAt: string | null;
  security: {
    totpEnabled: boolean;
    passwordChangedAt: string | null;
    totpRotatedAt: string | null;
  };
}

export interface TotpSetupPayload {
  secret: string;
  manualKey: string;
  otpauthUri: string;
}

const PRIVACY_STORAGE_KEY = "aegisvault.privacy";

export const settingsService = {
  // FR-1.4
  getProfile(): Promise<AccountProfile> {
    return apiRequest<AccountProfile>("/api/WebPortal/me");
  },

  // FR-1.4: the account's live sessions, straight from the backend so the user can spot a
  // sign-in they don't recognise
  getSessions(): Promise<ActiveSession[]> {
    return apiRequest<ActiveSession[]>("/api/WebPortal/sessions");
  },

  // sign out one of the other devices; the backend only lets you end your own
  async revokeSession(id: string): Promise<void> {
    await apiRequest<void>(`/api/WebPortal/sessions/${encodeURIComponent(id)}/revoke`, { method: "POST" });
  },

  // NFR-3.3: privacy mode is client-side only, persisted in localStorage
  loadPrivacySettings(): PrivacySettings {
    try {
      const raw = localStorage.getItem(PRIVACY_STORAGE_KEY);
      if (raw) return JSON.parse(raw) as PrivacySettings;
    } catch {
      // fall through to defaults
    }
    return { privacyMode: false, maskWalletAddresses: false, maskTransactionAmounts: false, maskDashboardValues: false };
  },

  async savePrivacySettings(settings: PrivacySettings): Promise<PrivacySettings> {
    localStorage.setItem(PRIVACY_STORAGE_KEY, JSON.stringify(settings));
    return settings;
  },

  // FR-1.5: needs the old password as re-auth
  changePassword(oldPassword: string, newPassword: string, totpCode: string): Promise<void> {
    return apiRequest<void, { oldPassword: string; newPassword: string; totpCode: string }>("/api/WebPortal/change-password", {
      method: "POST",
      body: { oldPassword, newPassword, totpCode },
    });
  },

  // FR-1.5: regenerate TOTP secret, password re-auth required
  replaceTotp(password: string, totpCode: string): Promise<TotpSetupPayload> {
    return apiRequest<TotpSetupPayload, { password: string; totpCode: string }>("/api/WebPortal/replace-totp", {
      method: "POST",
      body: { password, totpCode },
    });
  },

  // FR-1.5: confirm the new authenticator right away
  confirmTotp(code: string): Promise<void> {
    return apiRequest<void, { code: string }>("/api/WebPortal/confirm-totp", {
      method: "POST",
      body: { code },
    });
  },

  // FR-1.5 / FR-1.6: replaces all unused backup codes, password re-auth required
  regenerateBackupCodes(password: string, totpCode: string): Promise<string[]> {
    return apiRequest<{ backupCodes: string[] }, { password: string; totpCode: string }>("/api/WebPortal/regenerate-backup-codes", {
      method: "POST",
      body: { password, totpCode },
    }).then((response) => response.backupCodes);
  },
};