import { createContext } from "react";
import type { CurrentUser, Role } from "../types/domain";

export interface AuthContextValue {
  user: CurrentUser | null;
  isAuthenticated: boolean;
  role: Role | null;
  loginAs: (role: Role) => Promise<void>;
  completeTotpLogin: (code: string) => Promise<CurrentUser>;
  logout: () => void;
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined);
