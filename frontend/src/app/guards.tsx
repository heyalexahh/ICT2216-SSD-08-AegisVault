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
  const { role } = useAuth();
  if (!role || !allowedRoles.includes(role)) {
    return <Navigate to="/access-denied" replace />;
  }
  return <Outlet />;
}
