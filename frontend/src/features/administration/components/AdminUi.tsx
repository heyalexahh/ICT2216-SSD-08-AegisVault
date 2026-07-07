import { useEffect, useRef, useState, type ReactNode } from "react";
import { MoreVertical, Search, X } from "lucide-react";
import { AccountStatus, type AdminUser, Role } from "../../../types/domain";
import { RoleBadge, StatusBadge } from "../../../components/common/StatusBadge";
import { getAvailableActions, type AdminActionKind } from "../utils/adminActions";

export function AdminUserTable({
  users,
  onAction,
}: {
  users: AdminUser[];
  onAction: (action: AdminActionKind, user: AdminUser) => void;
}) {
  return (
    <div className="panel table-shell">
      <table>
        <thead>
          <tr>
            <th>User</th>
            <th>Masked Email</th>
            <th>Role</th>
            <th>Status</th>
            <th>Failed Logins</th>
            <th>Last Login</th>
            <th>Password Reset</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          {users.map((user) => (
            <tr key={user.id}>
              <td>
                <span className="avatar">{user.displayName.charAt(0)}</span>
                <span className="stacked-cell"><strong>{user.displayName}</strong><small>{user.id}</small></span>
              </td>
              <td>{user.maskedEmail}</td>
              <td><RoleBadge role={user.role} /></td>
              <td><StatusBadge status={user.status} /></td>
              <td className={user.failedLogins > 0 ? "danger-text" : ""}>{user.failedLogins}</td>
              <td>{user.lastLogin}</td>
              <td>{user.passwordResetRequired ? "Required" : "-"}</td>
              <td><UserActionMenu user={user} onAction={onAction} /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function actionLabel(action: AdminActionKind) {
  switch (action) {
    case "disable":
      return "Disable";
    case "enable":
      return "Enable";
    case "unlock":
      return "Unlock";
    case "forceReset":
      return "Force Password Reset";
    case "view":
      return "View";
  }
}

function UserActionMenu({ user, onAction }: { user: AdminUser; onAction: (action: AdminActionKind, user: AdminUser) => void }) {
  const [open, setOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement | null>(null);
  const actions = getAvailableActions(user);

  // Close on outside click or Escape so menus don't stay open and overlap each other. Clicking
  // another row's trigger counts as an outside click here, so only one menu is ever open.
  useEffect(() => {
    if (!open) return;
    const onPointerDown = (event: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(event.target as Node)) setOpen(false);
    };
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("mousedown", onPointerDown);
    document.addEventListener("keydown", onKeyDown);
    return () => {
      document.removeEventListener("mousedown", onPointerDown);
      document.removeEventListener("keydown", onKeyDown);
    };
  }, [open]);

  return (
    <div className="action-menu" ref={menuRef}>
      <button type="button" className="icon-button" aria-label={`Actions for ${user.displayName}`} aria-expanded={open} onClick={() => setOpen((value) => !value)}>
        <MoreVertical size={18} />
      </button>
      {open && (
        <div className="menu-popover" role="menu">
          {actions.map((action) => (
            <button
              key={action}
              type="button"
              role="menuitem"
              onClick={() => {
                setOpen(false);
                onAction(action, user);
              }}
            >
              {actionLabel(action)}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

export function FilterBar({
  search,
  status,
  role,
  pageSize,
  onSearch,
  onStatus,
  onRole,
  onPageSize,
  onClear,
}: {
  search: string;
  status: string;
  role: string;
  pageSize: number;
  onSearch: (value: string) => void;
  onStatus: (value: string) => void;
  onRole: (value: string) => void;
  onPageSize: (value: number) => void;
  onClear: () => void;
}) {
  return (
    <div className="filter-bar">
      <label className="search-field">
        <Search size={18} />
        <input value={search} onChange={(event) => onSearch(event.target.value)} placeholder="Search by email or ID..." />
      </label>
      <select aria-label="Account status filter" value={status} onChange={(event) => onStatus(event.target.value)}>
        <option>All</option>
        <option>{AccountStatus.Active}</option>
        <option>{AccountStatus.Locked}</option>
        <option>{AccountStatus.Disabled}</option>
        <option>{AccountStatus.PasswordResetRequired}</option>
        <option>{AccountStatus.PendingVerification}</option>
      </select>
      <select aria-label="Role filter" value={role} onChange={(event) => onRole(event.target.value)}>
        <option>All</option>
        <option>{Role.User}</option>
        <option>{Role.Administrator}</option>
        <option>{Role.Auditor}</option>
      </select>
      <select aria-label="Rows per page" value={pageSize} onChange={(event) => onPageSize(Number(event.target.value))}>
        <option value={5}>5 rows</option>
        <option value={8}>8 rows</option>
        <option value={10}>10 rows</option>
      </select>
      <button type="button" className="secondary-button inline-button" onClick={onClear}>Clear filters</button>
    </div>
  );
}

export function Pagination({ page, total, pageSize, onPage }: { page: number; total: number; pageSize: number; onPage: (page: number) => void }) {
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <div className="pagination">
      <span className="muted">Page {page} of {pages}</span>
      <button type="button" className="secondary-button inline-button" disabled={page <= 1} onClick={() => onPage(page - 1)}>Previous</button>
      <button type="button" className="secondary-button inline-button" disabled={page >= pages} onClick={() => onPage(page + 1)}>Next</button>
    </div>
  );
}

export function ChartCard({ title, children, summary }: { title: string; children: ReactNode; summary: string }) {
  return (
    <section className="panel chart-card">
      <h2>{title}</h2>
      <p className="muted">{summary}</p>
      {children}
      <p className="sr-only">{summary}</p>
    </section>
  );
}

export function AccountDetailsDrawer({
  user,
  onClose,
  onAction,
}: {
  user: AdminUser | null;
  onClose: () => void;
  onAction: (action: AdminActionKind, user: AdminUser) => void;
}) {
  const closeButtonRef = useRef<HTMLButtonElement | null>(null);
  useEffect(() => {
    if (!user) return;
    closeButtonRef.current?.focus();
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", onKeyDown);
    return () => document.removeEventListener("keydown", onKeyDown);
  }, [onClose, user]);

  if (!user) return null;
  const actions = getAvailableActions(user).filter((action) => action !== "view");
  return (
    <div className="drawer-backdrop" role="presentation">
      <aside className="account-drawer" role="dialog" aria-modal="true" aria-labelledby="account-details-title">
        <div className="drawer-header">
          <h2 id="account-details-title">Account Details</h2>
          <button ref={closeButtonRef} type="button" className="icon-button" onClick={onClose} aria-label="Close account details"><X /></button>
        </div>
        <div className="drawer-profile">
          <span className="avatar large">{user.displayName.charAt(0)}</span>
          <div><strong>{user.displayName}</strong><p>{user.maskedEmail}</p><StatusBadge status={user.status} /></div>
        </div>
        <dl className="detail-list">
          <dt>User ID</dt><dd>{user.id}</dd>
          <dt>Role</dt><dd>{user.role === Role.User ? "Standard User" : user.role}</dd>
          <dt>Account Created</dt><dd>{user.createdAt}</dd>
          <dt>Last Successful Login</dt><dd>{user.lastLogin}</dd>
          <dt>Failed Login Count</dt><dd>{user.failedLogins}</dd>
          <dt>Active Sessions</dt><dd>{user.activeSessions}</dd>
          <dt>Pwd Reset Required</dt><dd>{user.passwordResetRequired ? "Yes" : "No"}</dd>
          {user.lockedAt && <><dt>Locked At</dt><dd>{user.lockedAt}</dd></>}
          {user.disabledAt && <><dt>Disabled At</dt><dd>{user.disabledAt}</dd></>}
        </dl>
        <h3>Administrative Actions</h3>
        <div className="drawer-actions">
          {actions.map((action) => (
            <button key={action} type="button" className={action === "disable" ? "danger-button" : "secondary-button"} onClick={() => onAction(action, user)}>
              {actionLabel(action)}
            </button>
          ))}
        </div>
        <h3>Action History</h3>
        <ul className="history-list">
          {(user.history ?? []).map((entry, index) => (
            <li key={index}><span />{entry.label}<br /><small>{entry.at} - admin (this session)</small></li>
          ))}
          {!user.history?.length && user.disabledReason && <li><span />Disabled: {user.disabledReason}</li>}
          <li><span />Account created<br /><small>{user.createdAt} - system</small></li>
        </ul>
      </aside>
    </div>
  );
}

export function AdministrativeActionModal({
  action,
  user,
  isSubmitting,
  error,
  onCancel,
  onSubmit,
}: {
  action: Exclude<AdminActionKind, "view"> | null;
  user: AdminUser | null;
  isSubmitting: boolean;
  error?: string;
  onCancel: () => void;
  onSubmit: (reason: string, revokeSessions: boolean) => void;
}) {
  const [reason, setReason] = useState("");
  const [revokeSessions, setRevokeSessions] = useState(false);
  const [validation, setValidation] = useState<string | null>(null);

  if (!action || !user) return null;
  const title = actionLabel(action);
  const destructive = action === "disable";
  return (
    <div className="modal-backdrop">
      <form
        className="modal panel"
        role="dialog"
        aria-modal="true"
        aria-labelledby="admin-action-title"
        onSubmit={(event) => {
          event.preventDefault();
          if (!reason.trim()) {
            setValidation("Administrative reason is required.");
            return;
          }
          onSubmit(reason, revokeSessions);
        }}
      >
        <h2 id="admin-action-title">{title}</h2>
        <p className="muted">{user.displayName} · {user.maskedEmail}</p>
        <StatusBadge status={user.status} />
        {action === "disable" && <p className="alert">Sign-in access will be removed for this account.</p>}
        {action === "enable" && <p className="muted">Disabled at {user.disabledAt ?? "unknown"} for: {user.disabledReason ?? "not recorded"}</p>}
        {action === "unlock" && <p className="muted">Unlocking restores login access but does not reveal or change the user's password. Failed logins: {user.failedLogins}.</p>}
        {action === "forceReset" && <p className="muted">The user must create a new password at next login. Administrators cannot see or choose the new password.</p>}
        {(action === "disable" || action === "forceReset") && (
          <label className="checkbox-row">
            <input type="checkbox" checked={revokeSessions} onChange={(event) => setRevokeSessions(event.target.checked)} />
            Revoke active sessions
          </label>
        )}
        <label className="form-field">
          <span>Administrative reason</span>
          <textarea value={reason} disabled={isSubmitting} onChange={(event) => { setReason(event.target.value); setValidation(null); }} />
          {validation && <em role="alert">{validation}</em>}
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <div className="modal-actions">
          <button type="button" className="secondary-button inline-button" disabled={isSubmitting} onClick={onCancel}>Cancel</button>
          <button type="submit" className={destructive ? "danger-button" : "primary-button inline-button"} disabled={isSubmitting}>
            {isSubmitting ? "Processing..." : title}
          </button>
        </div>
      </form>
    </div>
  );
}
