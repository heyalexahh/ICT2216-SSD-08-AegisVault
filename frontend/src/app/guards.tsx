import { Navigate, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../state/useAuth";
import type { Role } from "../types/domain";

export function PublicRoute() {
  const { isAuthenticated, role } = useAuth();
  if (!isAuthenticated) return <Outlet />;
  const destination = role === "Administrator" ? "/admin/dashboard" : role === "Auditor" ? "/audit/overview" : "/app/dashboard";
  return <Navigate to={destination} replace />;
}

export function AuthenticatedRoute() {
  const { isAuthenticated } = useAuth();
  const location = useLocation();
  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }
  return <Outlet />;
}

export function RoleRoute({ allowedRoles }: { allowedRoles: Role[] }) {
  const { role, verified } = useAuth();
  // Don't render a role-gated area on an unconfirmed role — otherwise a tampered localStorage role
  // could flash the admin shell before the server (/me) corrects it. Wait for confirmation first.
  if (!verified) return <RouteVerifying />;
  if (!role || !allowedRoles.includes(role)) {
    return <Navigate to="/access-denied" replace />;
  }
  return <Outlet />;
}

function RouteVerifying() {
  return (
    <div
      role="status"
      aria-live="polite"
      style={{ display: "flex", minHeight: "60vh", alignItems: "center", justifyContent: "center" }}
    >
      Loading…
    </div>
  );
}
