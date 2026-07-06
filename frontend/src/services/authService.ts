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
<<<<<<< HEAD
  // only present right after TOTP enrolment, shown once and never re-fetched (SFR-1.9)
=======
  // Present only on the first-setup-completion response (when TOTP was just enrolled).
  // Displayed once to the user and then dropped — never re-fetched (SFR-1.9).
>>>>>>> origin/dev
  backupCodes?: string[] | null;
}

export interface TotpVerifyResult {
  user: CurrentUser;
<<<<<<< HEAD
  // null unless this verify finished initial TOTP enrolment
=======
  // Populated only when the verify call completed initial TOTP enrolment. Otherwise null.
>>>>>>> origin/dev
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

<<<<<<< HEAD
// password login only gives a pending cookie, no full session until /verify-totp
=======
// Password login always yields a pending cookie — never a full session. The response tells
// the client whether the next step is /login/2fa (verify existing enrolment) or /register/2fa
// (complete enrolment first).
>>>>>>> origin/dev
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
<<<<<<< HEAD
    // register sets no cookie, so log in right after to make /totp-setup reachable
=======
    // Register doesn't set a cookie — follow up with a login so /totp-setup is reachable.
    // A brand-new user has TotpEnabled=false, so backend gives us a full session directly.
>>>>>>> origin/dev
    await authService.beginPasswordLogin({ email: request.email, password: request.password });
  },

  async getTotpSetup(): Promise<TotpSetup> {
    const response = await apiRequest<TotpSetupResponse>("/api/WebPortal/totp-setup", { method: "GET" });
    return {
      provisioningUri: response.otpauthUri,
      manualKey: response.manualKey,
    };
  },

<<<<<<< HEAD
  // backupCodes come back non-null only on this first successful verify
=======
  // Setup-time verify. Returns the same shape as verifyLoginTotp — backupCodes will be
  // non-null exactly on this first successful verification, because that's when the backend
  // generates them.
>>>>>>> origin/dev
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
