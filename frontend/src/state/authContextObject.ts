import { createContext } from "react";
import type { CurrentUser, Role } from "../types/domain";

export interface AuthContextValue {
  user: CurrentUser | null;
  isAuthenticated: boolean;
  role: Role | null;
  completeTotpLogin: (code: string) => Promise<CurrentUser>;
  logout: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined);
