import { useEffect, useMemo, useState, type ReactNode } from "react";
import { setUnauthorizedHandler } from "../services/apiClient";
import { setUnauthorizedHandler } from "../services/apiClient";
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

  // global 401 handler, expired/revoked session clears local state and goes to /session-expired
  useEffect(() => {
    setUnauthorizedHandler(() => {
      window.localStorage.removeItem(storageKey);
      // don't redirect on auth pages or the login flow loops
      const path = window.location.pathname;
      const alreadyOnPublicPage = path === "/" || path.startsWith("/login") || path.startsWith("/register") ||
        path.startsWith("/recover") || path === "/session-expired" || path === "/access-denied";
      if (!alreadyOnPublicPage) {
        window.location.assign("/session-expired");
      } else {
        // just drop local state so guards re-evaluate
        setUser(null);
      }
    });
    return () => setUnauthorizedHandler(null);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isAuthenticated: user !== null,
      role: user?.role ?? null,
      async beginPasswordLogin(email: string, password: string) {
        // only a pending cookie at this point, full session comes in completeTotpLogin
        return authService.beginPasswordLogin({ email, password });
      },
      async completeTotpLogin(code: string) {
        const outcome = await authService.verifyLoginTotp(code);
        setUser(outcome.user);
        window.localStorage.setItem(storageKey, JSON.stringify(outcome.user));
        return outcome;
        const outcome = await authService.verifyLoginTotp(code);
        setUser(outcome.user);
        window.localStorage.setItem(storageKey, JSON.stringify(outcome.user));
        return outcome;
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
