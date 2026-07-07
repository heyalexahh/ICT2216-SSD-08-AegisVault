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
  // Tests/SSR pass an explicit initialUser and are trusted; the real app hydrates from localStorage.
  const injected = initialUser !== undefined;
  const [user, setUser] = useState<CurrentUser | null>(() => {
    if (injected) return initialUser!;
    const stored = window.localStorage.getItem(storageKey);
    return stored ? (JSON.parse(stored) as CurrentUser) : null;
  });

  // The role in localStorage is attacker-controllable (see privilege-escalation finding), so a
  // role hydrated from storage must be confirmed against the server before it can gate a route.
  // Injected users and the signed-out state need no confirmation.
  const [verified, setVerified] = useState<boolean>(() =>
    injected || window.localStorage.getItem(storageKey) === null,
  );

  // On load, reconcile the stored user against the server's signed session. /me returns the real
  // role, so a tampered "Administrator" is overwritten with the true role and the role guards then
  // redirect to /access-denied. If the session can't be confirmed we fail closed and drop local
  // state so the guards send the user back through authentication.
  useEffect(() => {
    if (verified) return;
    let cancelled = false;
    authService
      .getCurrentUser()
      .then((serverUser) => {
        if (cancelled) return;
        setUser(serverUser);
        window.localStorage.setItem(storageKey, JSON.stringify(serverUser));
      })
      .catch(() => {
        if (cancelled) return;
        setUser(null);
        window.localStorage.removeItem(storageKey);
      })
      .finally(() => {
        if (!cancelled) setVerified(true);
      });
    return () => {
      cancelled = true;
    };
    // run once on mount; `verified` is stable from the first render
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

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
      verified,
      async beginPasswordLogin(email: string, password: string) {
        // only a pending cookie at this point, full session comes in completeTotpLogin
        return authService.beginPasswordLogin({ email, password });
      },
      async completeTotpLogin(code: string) {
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
    [user, verified],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
