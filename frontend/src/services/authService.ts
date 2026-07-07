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

// backend sends UPPER_SNAKE enums, map them to our PascalCase ones here
interface LoginResponseUser {
  id: string;
  displayName: string;
  email: string;
  role: string;
  status: string;
}

interface LoginResponse {
  user: LoginResponseUser;
  // only present right after TOTP enrolment, shown once and never re-fetched (SFR-1.9)
  backupCodes?: string[] | null;
}

export interface TotpVerifyResult {
  user: CurrentUser;
  // null unless this verify finished initial TOTP enrolment
  backupCodes: string[] | null;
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

// password login only gives a pending cookie, no full session until /verify-totp
interface LoginResultResponse {
  totpRequired: boolean;
  mustCompleteSetup?: boolean;
}

export interface PasswordLoginResult {
  mustCompleteSetup: boolean;
}

export const authService = {
  async beginPasswordLogin(request: LoginRequest): Promise<PasswordLoginResult> {
    const response = await apiRequest<LoginResultResponse, LoginRequest>("/api/WebPortal/login", {
      method: "POST",
      body: request,
    });
    return { mustCompleteSetup: response.mustCompleteSetup === true };
  },

  // Authoritative session/role from the server. The backend derives role from the signed JWT
  // session (not from anything the client sends), so this is the source of truth used to confirm
  // — and correct — a role hydrated from tamperable localStorage.
  async getCurrentUser(): Promise<CurrentUser> {
    const response = await apiRequest<LoginResponseUser>("/api/WebPortal/me");
    return toCurrentUser(response);
  },

  async verifyLoginTotp(code: string): Promise<TotpVerifyResult> {
    const response = await apiRequest<LoginResponse, { Code: string }>("/api/WebPortal/verify-totp", {
      method: "POST",
      body: { Code: code },
    });
    if (!response?.user) {
      throw new Error("Unable to complete two-factor verification.");
    }
    return {
      user: toCurrentUser(response.user),
      backupCodes: response.backupCodes ?? null,
    };
  },

  async beginRegistration(request: RegistrationRequest): Promise<void> {
    if (!passwordRules.every((rule) => rule.test(request.password))) {
      throw new Error("Password does not meet the requirements.");
    }
    await apiRequest<unknown, { Email: string; DisplayName: string; Password: string }>(
      "/api/WebPortal/register",
      { method: "POST", body: { Email: request.email, DisplayName: request.displayName, Password: request.password } },
    );
    // register sets no cookie, so log in right after to make /totp-setup reachable
    await authService.beginPasswordLogin({ email: request.email, password: request.password });
  },

  async getTotpSetup(): Promise<TotpSetup> {
    const response = await apiRequest<TotpSetupResponse>("/api/WebPortal/totp-setup", { method: "GET" });
    return {
      provisioningUri: response.otpauthUri,
      manualKey: response.manualKey,
    };
  },

  // backupCodes come back non-null only on this first successful verify
  async verifyRegistrationTotp(code: string): Promise<TotpVerifyResult> {
    return authService.verifyLoginTotp(code);
  },

  async completeRegistration(): Promise<void> {
    // session already exists from beginRegistration, nothing to do
  },

  async logout(): Promise<void> {
    try {
      await apiRequest<unknown>("/api/WebPortal/logout", { method: "POST" });
    } catch {
      // swallow network errors so a stale local session can still be cleared
    }
  },

  // /forgot-password always returns generic success so emails can't be enumerated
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
