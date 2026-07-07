import { CheckCircle2, Info, Lock, RotateCcw, XCircle } from "lucide-react";
import { AccountStatus, Role } from "../../types/domain";

export function StatusBadge({ status }: { status: AccountStatus | string }) {
  if (status === AccountStatus.Active || status === "Allowed" || status === "Active") {
    return <span className="status-badge success"><CheckCircle2 size={14} />{status}</span>;
  }
  if (status === AccountStatus.Locked || status === "Required") {
    return <span className="status-badge warning"><Lock size={14} />{status === "Required" ? "Required" : "Locked"}</span>;
  }
  if (status === AccountStatus.Disabled || status === "Denied") {
    return <span className="status-badge danger"><XCircle size={14} />{status}</span>;
  }
  if (status === AccountStatus.PasswordResetRequired) {
    return <span className="status-badge info"><RotateCcw size={14} />Pwd Reset Req.</span>;
  }
  return <span className="status-badge info"><Info size={14} />{status}</span>;
}

export function RoleBadge({ role }: { role: Role }) {
  const label = role === Role.User ? "Standard User" : role;
  return <span className="role-badge subtle">{label}</span>;
}
