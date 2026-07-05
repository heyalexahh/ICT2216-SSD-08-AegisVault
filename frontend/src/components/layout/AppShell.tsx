import { useEffect, useState, type ReactNode } from "react";
import {
  Bell,
  CheckCheck,
  CircleHelp,
  CircleAlert,
  Eye,
  Grid2X2,
  Lock,
  LogOut,
  Send,
  Settings,
  Shield,
  UserPlus,
  UserRound,
  Users,
  WalletCards,
  History,
  Database,
  FileCheck,
  Download,
} from "lucide-react";
import { Link, NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { PageTransition } from "../common/Motion";
import { useAuth } from "../../state/useAuth";
import { Role, SeverityLevel, type AppNotification } from "../../types/domain";
import { notificationService } from "../../services/appServices";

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
    case "/app/transactions/submit":
      return "Submit Transaction";
    case "/app/transactions":
      return "Transaction History";
    case "/app/recipients":
      return "Trusted Recipients";
    case "/app/risk-settings":
      return "Risk Settings";
    case "/app/security":
      return "Security Settings";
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
    case "/audit/logs":
      return "Audit Logs";
    case "/audit/integrity":
      return "Chain Integrity";
    case "/audit/exports":
      return "Export Evidence";
    case "/audit/security":
      return "Security Settings";
  }
  const segment = pathname.split("/").filter(Boolean).at(-1) ?? "Dashboard";
  return segment
    .split("-")
    .map((part) => part[0]?.toUpperCase() + part.slice(1))
    .join(" ");
}

function isNavActive(pathname: string, item: NavItem) {
  if (item.to === "/app/transactions/submit") return pathname === item.to;
  if (item.to === "/app/transactions") return pathname === item.to || (pathname.startsWith(`${item.to}/`) && !pathname.startsWith("/app/transactions/submit"));
  if (item.to === "/app/wallets") return pathname === item.to || pathname.startsWith(`${item.to}/`);
  if (item.to === "/admin/users") return pathname === item.to || pathname.startsWith(`${item.to}/`);
  if (item.to === "/audit/logs") return pathname === item.to || pathname.startsWith(`${item.to}/`);
  return pathname === item.to;
}

export function AppShell({ role }: { role: Role }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [notificationOpen, setNotificationOpen] = useState(false);
  const [unreadCount, setUnreadCount] = useState(0);
  const [notificationPreview, setNotificationPreview] = useState<AppNotification[]>([]);
  const [notificationLoading, setNotificationLoading] = useState(true);
  const [notificationError, setNotificationError] = useState(false);
  const title = getPageTitle(location.pathname);
  const navItems = getNavItems(role);
  const notificationPath = role === Role.Administrator ? "/admin/notifications" : role === Role.Auditor ? "/audit/notifications" : "/app/notifications";

  async function refreshNotifications() {
    setNotificationLoading(true);
    setNotificationError(false);
    try {
      const [count, items] = await Promise.all([
        notificationService.getUnreadNotificationCount(),
        notificationService.getNotifications(1, 4),
      ]);
      setUnreadCount(count);
      setNotificationPreview(items);
    } catch {
      setNotificationError(true);
    } finally {
      setNotificationLoading(false);
    }
  }

  useEffect(() => {
    void refreshNotifications();
  }, []);

  async function markVisibleRead() {
    const unreadIds = notificationPreview.filter((item) => item.unread).map((item) => item.id);
    await Promise.all(unreadIds.map((id) => notificationService.markNotificationAsRead(id)));
    await refreshNotifications();
  }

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
              <NavLink key={item.to} to={item.to} className={() => (isNavActive(location.pathname, item) ? "nav-link active" : "nav-link")}>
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
            onClick={async () => {
              await logout();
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
            <div className="notification-menu">
              <button className="status-pill notification-trigger" type="button" aria-expanded={notificationOpen} aria-label="Open notifications" onClick={() => setNotificationOpen((open) => !open)}>
                <Bell size={14} /> {unreadCount}
              </button>
              {notificationOpen && (
                <div className="notification-popover" role="dialog" aria-label="Notifications">
                  <div className="notification-popover-head">
                    <h2>Notifications <span>{unreadCount}</span></h2>
                    <button type="button" onClick={() => void markVisibleRead()} disabled={notificationPreview.every((item) => !item.unread)}><CheckCheck size={16} /> Mark shown read</button>
                  </div>
                  <div className="notification-popover-list">
                    {notificationLoading && <p className="muted">Loading notifications...</p>}
                    {notificationError && !notificationLoading && <p className="muted">Unable to load notifications.</p>}
                    {!notificationLoading && !notificationError && notificationPreview.length === 0 && <p className="muted">No notifications yet.</p>}
                    {!notificationLoading && !notificationError && notificationPreview.map((item) => (
                      <NotificationPreview
                        key={item.id}
                        icon={notificationIcon(item)}
                        tone={notificationTone(item)}
                        title={item.title}
                        message={item.message}
                        time={item.timestamp}
                        unread={item.unread}
                      />
                    ))}
                  </div>
                  <Link className="notification-view-all" to={notificationPath} onClick={() => setNotificationOpen(false)}>View all notifications →</Link>
                </div>
              )}
            </div>
            <span className="brand-mark" style={{ width: 34, height: 34 }}>
              <UserRound size={17} />
            </span>
            <span>{user?.displayName ?? role}</span>
          </div>
        </header>
        <section className="page-content">
          <PageTransition>
            <Outlet />
          </PageTransition>
        </section>
      </main>
    </div>
  );
}

function notificationTone(item: AppNotification): "danger" | "warning" | "success" {
  if (item.severity === SeverityLevel.Critical || item.severity === SeverityLevel.High) return "danger";
  if (item.severity === SeverityLevel.Medium) return "warning";
  return "success";
}

function notificationIcon(item: AppNotification) {
  if (item.category === "Transactions") return <CircleAlert size={16} />;
  if (item.category === "Wallet & Recipients") return <WalletCards size={16} />;
  if (item.category === "Account Security") return <Shield size={16} />;
  return <UserPlus size={16} />;
}

function NotificationPreview({ icon, tone, title, message, time, unread = false }: { icon: ReactNode; tone: "danger" | "warning" | "success"; title: string; message: string; time: string; unread?: boolean }) {
  return (
    <article className="notification-preview">
      <span className={`notification-preview-icon ${tone}`}>{icon}</span>
      <div>
        <h3>{unread && <i />} {title}</h3>
        <p>{message}</p>
        <small>{time}</small>
      </div>
    </article>
  );
}
