import { createContext } from "react";
import type { CurrentUser, Role } from "../types/domain";

export interface AuthContextValue {
  user: CurrentUser | null;
  isAuthenticated: boolean;
  role: Role | null;
  beginPasswordLogin: (email: string, password: string) => Promise<{ totpRequired: boolean; mustCompleteSetup: boolean; user: CurrentUser | null }>;
  completeTotpLogin: (code: string) => Promise<CurrentUser>;
  logout: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined);
