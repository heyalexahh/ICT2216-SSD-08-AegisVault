import { useCallback, useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { EmptyState, ErrorState, LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import {
  AccountDetailsDrawer,
  AdministrativeActionModal,
  AdminUserTable,
  FilterBar,
  Pagination,
} from "../components/AdminUi";
import type { AdminActionKind } from "../utils/adminActions";
import { adminService } from "../../../services/adminService";
import { AccountStatus, type AdminUser, Role } from "../../../types/domain";

export function UserManagementPage() {
  const [searchParams] = useSearchParams();
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [total, setTotal] = useState(0);
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState(searchParams.get("status") ?? "All");
  const [role, setRole] = useState("All");
  const [pageSize, setPageSize] = useState(8);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const [selectedUser, setSelectedUser] = useState<AdminUser | null>(null);
  const [activeAction, setActiveAction] = useState<Exclude<AdminActionKind, "view"> | null>(null);
  const [actionUser, setActionUser] = useState<AdminUser | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [actionError, setActionError] = useState<string | undefined>();
  const [toast, setToast] = useState<string | null>(null);
  const triggerRef = useRef<HTMLElement | null>(null);
  const requestSequenceRef = useRef(0);

  const loadUsers = useCallback(() => {
    requestSequenceRef.current += 1;
    const requestId = requestSequenceRef.current;
    setLoading(true);
    setError(false);
    adminService
      .getUsers({
        search,
        status: status as AccountStatus | "All",
        role: role as Role | "All",
        page,
        pageSize,
      })
      .then((result) => {
        if (requestId !== requestSequenceRef.current) return;
        setUsers(result.users);
        setTotal(result.total);
      })
      .catch(() => {
        if (requestId === requestSequenceRef.current) setError(true);
      })
      .finally(() => {
        if (requestId === requestSequenceRef.current) setLoading(false);
      });
  }, [page, pageSize, role, search, status]);

  useEffect(() => {
    const timer = window.setTimeout(() => loadUsers(), 0);
    return () => window.clearTimeout(timer);
  }, [loadUsers]);

  function openDetails(user: AdminUser) {
    // show the drawer immediately, then fill in the server-backed history once it loads so the
    // panel survives refreshes (the old in-memory log reset on every reload)
    setSelectedUser(user);
    adminService
      .getUserHistory(user.id)
      .then((history) =>
        setSelectedUser((current) => (current && current.id === user.id ? { ...current, history } : current)),
      )
      .catch(() => {
        /* history is supplementary; leave the drawer usable if it fails */
      });
  }

  function handleAction(action: AdminActionKind, user: AdminUser) {
    triggerRef.current = document.activeElement as HTMLElement;
    if (action === "view") {
      openDetails(user);
      return;
    }
    setActionUser(user);
    setActiveAction(action);
  }

  async function submitAction(reason: string, revokeSessions: boolean) {
    if (!activeAction || !actionUser) return;
    setSubmitting(true);
    setActionError(undefined);
    try {
      if (activeAction === "disable") await adminService.disableUser(actionUser.id, { reason, revokeSessions });
      if (activeAction === "enable") await adminService.enableUser(actionUser.id, { reason });
      if (activeAction === "unlock") await adminService.unlockUser(actionUser.id, { reason });
      if (activeAction === "forceReset") await adminService.forcePasswordReset(actionUser.id, { reason, revokeSessions });
      setToast(`${actionUser.displayName}: action completed.`);
      setActiveAction(null);
      setActionUser(null);
      setSelectedUser(null);
      loadUsers();
      window.setTimeout(() => triggerRef.current?.focus(), 0);
    } catch {
      setActionError("Unable to complete this action. Please try again.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="admin-page">
      <FilterBar
        search={search}
        status={status}
        role={role}
        pageSize={pageSize}
        onSearch={(value) => { setSearch(value); setPage(1); }}
        onStatus={(value) => { setStatus(value); setPage(1); }}
        onRole={(value) => { setRole(value); setPage(1); }}
        onPageSize={(value) => { setPageSize(value); setPage(1); }}
        onClear={() => { setSearch(""); setStatus("All"); setRole("All"); setPage(1); }}
      />
      {loading && <LoadingSkeleton rows={6} />}
      {error && <ErrorState title="Unable to load users" />}
      {!loading && !error && users.length === 0 && <EmptyState title="No matching users">Adjust or clear filters.</EmptyState>}
      {!loading && !error && users.length > 0 && <AdminUserTable users={users} onAction={handleAction} />}
      <Pagination page={page} total={total} pageSize={pageSize} onPage={setPage} />
      <AccountDetailsDrawer
        user={selectedUser}
        onClose={() => {
          setSelectedUser(null);
          window.setTimeout(() => triggerRef.current?.focus(), 0);
        }}
        onAction={(action, user) => {
          if (action !== "view") {
            setActionUser(user);
            setActiveAction(action);
          }
        }}
      />
      <AdministrativeActionModal
        key={`${activeAction ?? "none"}-${actionUser?.id ?? "none"}`}
        action={activeAction}
        user={actionUser}
        isSubmitting={submitting}
        error={actionError}
        onCancel={() => setActiveAction(null)}
        onSubmit={(reason, revokeSessions) => void submitAction(reason, revokeSessions)}
      />
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}
