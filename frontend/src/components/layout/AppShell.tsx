import {
  Bell,
  CircleHelp,
  Eye,
  Grid2X2,
  Lock,
  LogOut,
  Send,
  Settings,
  Shield,
  UserRound,
  Users,
  WalletCards,
  History,
  Database,
  FileCheck,
  Download,
} from "lucide-react";
import { NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../../state/useAuth";
import { Role } from "../../types/domain";

interface NavItem {
  label: string;
  to: string;
  icon: typeof Grid2X2;
}

function getNavItems(role: Role): NavItem[] {
  if (role === Role.Administrator) {
    return [
      { label: "Admin Dashboard", to: "/admin/dashboard", icon: Grid2X2 },
      { label: "User Management", to: "/admin/users", icon: Users },
      { label: "Risk Configuration", to: "/admin/risk-configuration", icon: Shield },
      { label: "Access Control", to: "/admin/access-control", icon: Lock },
      { label: "Security Settings", to: "/admin/security", icon: Settings },
    ];
  }
  if (role === Role.Auditor) {
    return [
      { label: "Audit Overview", to: "/audit/overview", icon: Grid2X2 },
      { label: "Audit Logs", to: "/audit/logs", icon: Database },
      { label: "Chain Integrity", to: "/audit/integrity", icon: FileCheck },
      { label: "Export Evidence", to: "/audit/exports", icon: Download },
      { label: "Security Settings", to: "/audit/security", icon: Settings },
    ];
  }
  return [
    { label: "Dashboard", to: "/app/dashboard", icon: Grid2X2 },
    { label: "Wallet Profiles", to: "/app/wallets", icon: WalletCards },
    { label: "Trusted Recipients", to: "/app/recipients", icon: Users },
    { label: "Submit Transaction", to: "/app/transactions/submit", icon: Send },
    { label: "Transaction History", to: "/app/transactions", icon: History },
    { label: "Risk Settings", to: "/app/risk-settings", icon: Shield },
    { label: "Security Settings", to: "/app/security", icon: Settings },
  ];
}

function getPageTitle(pathname: string) {
  switch (pathname) {
    case "/app/dashboard":
      return "Dashboard";
    case "/admin/dashboard":
      return "Admin Dashboard";
    case "/admin/users":
      return "User Management";
    case "/admin/risk-configuration":
      return "Risk Configuration";
    case "/admin/access-control":
      return "Access Control";
    case "/admin/security":
      return "Security Settings";
    case "/audit/overview":
      return "Audit Overview";
  }
  const segment = pathname.split("/").filter(Boolean).at(-1) ?? "Dashboard";
  return segment
    .split("-")
    .map((part) => part[0]?.toUpperCase() + part.slice(1))
    .join(" ");
}

export function AppShell({ role }: { role: Role }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const title = getPageTitle(location.pathname);
  const navItems = getNavItems(role);

  return (
    <div className="app-shell">
      <aside className="sidebar" aria-label={`${role} navigation`}>
        <div className="sidebar-brand">
          <span className="brand-mark" aria-hidden="true">
            <Shield size={23} />
          </span>
          <div>
            <strong>AegisVault</strong>
            <div className="role-badge">{role === Role.User ? "Standard User" : role}</div>
          </div>
        </div>

        <nav className="nav-list">
          {navItems.map((item) => {
            const Icon = item.icon;
            return (
              <NavLink key={item.to} to={item.to} className="nav-link">
                <Icon size={19} aria-hidden="true" />
                {item.label}
              </NavLink>
            );
          })}
        </nav>

        <div className="sidebar-footer">
          <div className="nav-link">
            <CircleHelp size={18} aria-hidden="true" />
            Help & Support
          </div>
          <button
            className="sign-out"
            type="button"
            onClick={() => {
              logout();
              navigate("/login", { replace: true });
            }}
          >
            <LogOut size={17} aria-hidden="true" /> Sign Out
          </button>
        </div>
      </aside>

      <main className="main-area">
        <header className="top-header">
          <div>
            <h1>{title}</h1>
            <div className="breadcrumbs">
              {role === Role.Administrator ? "Admin" : role === Role.Auditor ? "Audit" : "Home"} /{" "}
              <span style={{ color: "var(--color-accent)" }}>{title}</span>
            </div>
          </div>
          <div className="header-actions" aria-label="User controls">
            <Eye size={18} />
            <span className="status-pill">
              <Bell size={14} /> 3
            </span>
            <span className="brand-mark" style={{ width: 34, height: 34 }}>
              <UserRound size={17} />
            </span>
            <span>{user?.displayName ?? role}</span>
          </div>
        </header>
        <section className="page-content">
          <Outlet />
        </section>
      </main>
    </div>
  );
}
