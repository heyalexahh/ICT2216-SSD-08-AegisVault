import { useEffect, useMemo, useState, type ReactNode } from "react";
import { authService } from "../services/authService";
import { type CurrentUser, Role } from "../types/domain";
import { AuthContext, type AuthContextValue } from "./authContextObject";
const storageKey = "aegisvault.mockUser";

interface AuthProviderProps {
  children: ReactNode;
  initialUser?: CurrentUser | null;
}

export function AuthProvider({ children, initialUser }: AuthProviderProps) {
  const [user, setUser] = useState<CurrentUser | null>(() => {
    if (initialUser !== undefined) return initialUser;
    const stored = window.localStorage.getItem(storageKey);
    return stored ? (JSON.parse(stored) as CurrentUser) : null;
  });

  useEffect(() => {
    const onStorage = (event: StorageEvent) => {
      if (event.key === storageKey && event.newValue === null) {
        setUser(null);
      }
    };
    window.addEventListener("storage", onStorage);
    return () => window.removeEventListener("storage", onStorage);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isAuthenticated: user !== null,
      role: user?.role ?? null,
      async loginAs(role: Role) {
        const loggedInUser = await authService.loginAs(role);
        setUser(loggedInUser);
        window.localStorage.setItem(storageKey, JSON.stringify(loggedInUser));
      },
      async completeTotpLogin(code: string) {
        const loggedInUser = await authService.verifyLoginTotp(code);
        setUser(loggedInUser);
        window.localStorage.setItem(storageKey, JSON.stringify(loggedInUser));
        return loggedInUser;
      },
      logout() {
        setUser(null);
        window.localStorage.removeItem(storageKey);
      },
    }),
    [user],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
