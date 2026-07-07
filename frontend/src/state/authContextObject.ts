import { createContext } from "react";
import type { CurrentUser, Role } from "../types/domain";

export interface TotpLoginOutcome {
  user: CurrentUser;
  backupCodes: string[] | null;
}

export interface AuthContextValue {
  user: CurrentUser | null;
  isAuthenticated: boolean;
  role: Role | null;
  // true once the role has been confirmed against the server (or trust-injected in tests).
  // A role hydrated from localStorage is attacker-controllable, so role routes must wait for this.
  verified: boolean;
  beginPasswordLogin: (email: string, password: string) => Promise<{ mustCompleteSetup: boolean }>;
  completeTotpLogin: (code: string) => Promise<TotpLoginOutcome>;
  logout: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined);
