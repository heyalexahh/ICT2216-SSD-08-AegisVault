import { useEffect, useMemo, useState, type ReactNode } from "react";
import { authService } from "../services/authService";
import { type CurrentUser } from "../types/domain";
import { AuthContext, type AuthContextValue } from "./authContextObject";
const storageKey = "aegisvault.currentUser";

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
      async beginPasswordLogin(email: string, password: string) {
        const result = await authService.beginPasswordLogin({ email, password });
        // If TOTP isn't required (fresh account, no TOTP yet), the backend already issued a full
        // session cookie, so we mark the user as authenticated locally right away.
        if (!result.totpRequired && result.user) {
          setUser(result.user);
          window.localStorage.setItem(storageKey, JSON.stringify(result.user));
        }
        return result;
      },
      async completeTotpLogin(code: string) {
        const loggedInUser = await authService.verifyLoginTotp(code);
        setUser(loggedInUser);
        window.localStorage.setItem(storageKey, JSON.stringify(loggedInUser));
        return loggedInUser;
      },
      async logout() {
        await authService.logout();
        setUser(null);
        window.localStorage.removeItem(storageKey);
      },
    }),
    [user],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
