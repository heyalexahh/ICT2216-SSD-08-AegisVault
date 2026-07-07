import { useEffect, useState } from "react";
import {
  Bell,
  CheckCheck,
  CircleHelp,
  CircleAlert,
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
import { notificationService } from "../../services/appServices";
import { NotificationCategory, Role, SeverityLevel, type AppNotification } from "../../types/domain";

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
  const [notifications, setNotifications] = useState<AppNotification[]>([]);
  const title = getPageTitle(location.pathname);
  const navItems = getNavItems(role);
  const notificationPath = role === Role.Administrator ? "/admin/notifications" : role === Role.Auditor ? "/audit/notifications" : "/app/notifications";
  const unreadCount = notifications.filter((notification) => notification.unread).length;

  useEffect(() => {
    let active = true;

    async function loadNotifications() {
      try {
        const rows = await notificationService.getNotifications();
        if (active) setNotifications(rows);
      } catch {
        if (active) setNotifications([]);
      }
    }

    void loadNotifications();
    const interval = window.setInterval(() => void loadNotifications(), 30_000);
    const onFocus = () => void loadNotifications();
    window.addEventListener("focus", onFocus);
    return () => {
      active = false;
      window.clearInterval(interval);
      window.removeEventListener("focus", onFocus);
    };
  }, []);

  async function markAllNotificationsRead() {
    const unreadIds = notifications.filter((notification) => notification.unread).map((notification) => notification.id);
    setNotifications((current) => current.map((notification) => ({ ...notification, unread: false })));
    await notificationService.markAllRead(unreadIds);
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
            <div className="notification-menu">
              <button className="status-pill notification-trigger" type="button" aria-expanded={notificationOpen} aria-label="Open notifications" onClick={() => setNotificationOpen((open) => !open)}>
                <Bell size={14} /> {unreadCount}
              </button>
              {notificationOpen && (
                <div className="notification-popover" role="dialog" aria-label="Notifications">
                  <div className="notification-popover-head">
                    <h2>Notifications <span>{unreadCount}</span></h2>
                    <button type="button" disabled={unreadCount === 0} onClick={() => void markAllNotificationsRead()}><CheckCheck size={16} /> Mark all read</button>
                  </div>
                  <div className="notification-popover-list">
                    {notifications.slice(0, 4).map((notification) => <NotificationPreview key={notification.id} notification={notification} />)}
                    {notifications.length === 0 && <p className="notification-empty">No notifications yet.</p>}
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

function NotificationPreview({ notification }: { notification: AppNotification }) {
  const tone = notification.severity === SeverityLevel.Critical || notification.severity === SeverityLevel.High ? "danger" : notification.severity === SeverityLevel.Medium ? "warning" : "success";
  const icon = notification.category === NotificationCategory.Transactions
    ? <CircleAlert size={16} />
    : notification.category === NotificationCategory.AccountSecurity
      ? <Shield size={16} />
      : notification.category === NotificationCategory.WalletRecipients
        ? <UserPlus size={16} />
        : <WalletCards size={16} />;
  return (
    <article className="notification-preview">
      <span className={`notification-preview-icon ${tone}`}>{icon}</span>
      <div>
        <h3>{notification.unread && <i />} {notification.title}</h3>
        <p>{notification.message}</p>
        <small>{notification.timestamp}</small>
      </div>
    </article>
  );
}
