import { useEffect, useMemo, useState, type ReactNode } from "react";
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

  // Wire the global 401 handler: when any protected call comes back unauthorized
  // (session cookie expired or revoked server-side), clear local user state and hard-redirect
  // to /session-expired so the user gets a friendly page instead of a blank one.
  useEffect(() => {
    setUnauthorizedHandler(() => {
      window.localStorage.removeItem(storageKey);
      // Avoid clobbering unauthenticated flows (already on /login, /register, /recover, /).
      const path = window.location.pathname;
      const alreadyOnPublicPage = path === "/" || path.startsWith("/login") || path.startsWith("/register") ||
        path.startsWith("/recover") || path === "/session-expired" || path === "/access-denied";
      if (!alreadyOnPublicPage) {
        window.location.assign("/session-expired");
      } else {
        // Same-page recovery: just drop local state so guards re-evaluate.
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
        // Password login only sets a short-lived pending cookie server-side. The full session
        // (and any local user state) is established later, in completeTotpLogin.
        return authService.beginPasswordLogin({ email, password });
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
