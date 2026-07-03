import { apiRequest } from "./apiClient";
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

// The backend serialises enums as UPPER_SNAKE. Map to the frontend's PascalCase enums here so
// the rest of the app doesn't need to know.
interface LoginResponseUser {
  id: string;
  displayName: string;
  email: string;
  role: string;
  status: string;
}

interface LoginResponse {
  user: LoginResponseUser;
}

interface TotpSetupResponse {
  secret: string;
  manualKey: string;
  otpauthUri: string;
}

function normalizeRole(role: string): Role {
  switch (role.toUpperCase()) {
    case "ADMINISTRATOR": return Role.Administrator;
    case "AUDITOR": return Role.Auditor;
    default: return Role.User;
  }
}

function normalizeStatus(status: string): AccountStatus {
  switch (status.toUpperCase()) {
    case "LOCKED": return AccountStatus.Locked;
    case "DISABLED": return AccountStatus.Disabled;
    case "PENDING_VERIFICATION": return AccountStatus.PasswordResetRequired;
    default: return AccountStatus.Active;
  }
}

function toCurrentUser(payload: LoginResponseUser): CurrentUser {
  return {
    id: payload.id,
    displayName: payload.displayName,
    email: payload.email,
    role: normalizeRole(payload.role),
    status: normalizeStatus(payload.status),
  };
}

let pendingLoginUser: CurrentUser | null = null;

export const authService = {
  async beginPasswordLogin(request: LoginRequest): Promise<void> {
    const response = await apiRequest<LoginResponse, LoginRequest>("/api/WebPortal/login", {
      method: "POST",
      body: request,
    });
    // Cookie is set by the backend. Cache the user profile so the TOTP step can complete without
    // needing a second /me round-trip.
    pendingLoginUser = toCurrentUser(response.user);
  },

  async verifyLoginTotp(code: string): Promise<CurrentUser> {
    await apiRequest<unknown, { Code: string }>("/api/WebPortal/verify-totp", {
      method: "POST",
      body: { Code: code },
    });
    if (!pendingLoginUser) {
      throw new Error("Sign in again to complete two-factor verification.");
    }
    const user = pendingLoginUser;
    pendingLoginUser = null;
    return user;
  },

  async beginRegistration(request: RegistrationRequest): Promise<void> {
    if (!passwordRules.every((rule) => rule.test(request.password))) {
      throw new Error("Password does not meet the requirements.");
    }
    const response = await apiRequest<LoginResponse, { Email: string; DisplayName: string; Password: string }>(
      "/api/WebPortal/register",
      { method: "POST", body: { Email: request.email, DisplayName: request.displayName, Password: request.password } },
    );
    // Registration doesn't currently auto-login on the backend, so we do a follow-up login to
    // establish a session cookie for the TOTP setup step.
    if (response && (response as { user?: LoginResponseUser }).user) {
      pendingLoginUser = toCurrentUser((response as LoginResponse).user);
    } else {
      await authService.beginPasswordLogin({ email: request.email, password: request.password });
    }
  },

  async getTotpSetup(): Promise<TotpSetup> {
    const response = await apiRequest<TotpSetupResponse>("/api/WebPortal/totp-setup", { method: "GET" });
    return {
      provisioningUri: response.otpauthUri,
      manualKey: response.manualKey,
    };
  },

  async verifyRegistrationTotp(code: string): Promise<void> {
    await apiRequest<unknown, { Code: string }>("/api/WebPortal/verify-totp", {
      method: "POST",
      body: { Code: code },
    });
  },

  // Backup codes are not implemented in this round. Returning [] keeps the UI page rendering
  // without pretending real codes were issued.
  async getRegistrationBackupCodes(): Promise<string[]> {
    return [];
  },

  clearRegistrationBackupCodes(): void {
    // no-op — backup codes are not stored client-side in the real flow.
  },

  async completeRegistration(): Promise<void> {
    // Session is already established from beginRegistration; nothing to do server-side.
  },

  async logout(): Promise<void> {
    try {
      await apiRequest<unknown>("/api/WebPortal/logout", { method: "POST" });
    } catch {
      // Swallow network errors so a stale local session can still be cleared.
    }
    pendingLoginUser = null;
  },

  // Recovery flow: request → verify → reset. The backend always responds to /forgot-password
  // with a generic success message (no user enumeration); errors here are network-only.
  async requestPasswordReset(email: string): Promise<void> {
    await apiRequest<unknown, { Email: string }>("/api/WebPortal/forgot-password", {
      method: "POST",
      body: { Email: email },
    });
  },

  async verifyResetCode(email: string, code: string): Promise<void> {
    await apiRequest<unknown, { Email: string; Code: string }>("/api/WebPortal/verify-reset-code", {
      method: "POST",
      body: { Email: email, Code: code },
    });
  },

  async resetPassword(email: string, code: string, newPassword: string): Promise<void> {
    await apiRequest<unknown, { Email: string; Code: string; NewPassword: string }>(
      "/api/WebPortal/reset-password",
      { method: "POST", body: { Email: email, Code: code, NewPassword: newPassword } },
    );
  },
};
