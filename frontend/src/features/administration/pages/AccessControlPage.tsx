import { Info } from "lucide-react";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { Role } from "../../../types/domain";

const summaries = [
  ["Standard User", ["Manage own wallet profiles and trusted recipients", "Submit and review own transaction records", "Manage own account, 2FA and privacy settings"], ["View other users' transactions or wallets", "Modify system risk configuration", "Access audit logs"]],
  ["Administrator", ["View and manage user account status", "Unlock, disable and enable accounts", "Configure system-wide risk parameters"], ["View users' private transaction contents", "Access audit logs or audit-chain tools", "Assign or modify the Auditor role"]],
  ["Auditor", ["View system-wide audit logs read-only", "Export tamper-evident audit evidence", "Verify audit hash-chain integrity"], ["Manage users or account status", "Modify or delete audit records", "Access standard user or admin features"]],
];

const matrix = [
  ["Account and Profile", "Manage own profile", "Allowed", "Allowed", "Denied"],
  ["Account and Profile", "Change own password", "Allowed", "Allowed", "Allowed"],
  ["Wallets and Recipients", "Manage own wallet profiles", "Allowed", "Denied", "Denied"],
  ["Transactions", "Submit transaction records", "Allowed", "Denied", "Denied"],
  ["Transactions", "View other users' transactions", "Denied", "Denied", "Denied"],
  ["Risk Settings", "Configure system risk parameters", "Denied", "Allowed", "Denied"],
  ["User Management", "View user account status", "Denied", "Allowed", "Denied"],
  ["User Management", "Grant Auditor privileges", "Denied", "Denied", "Denied"],
  ["Audit and Compliance", "View system-wide audit logs", "Denied", "Denied", "Allowed"],
  ["Audit and Compliance", "View administrator action history", "Denied", "Partial / read-only", "Denied"],
  ["Notifications", "Receive own security notifications", "Allowed", "Allowed", "Allowed"],
];

export function AccessControlPage() {
  return (
    <div className="admin-page">
      <div className="notice"><Info size={18} /> Read-only role overview. Roles are enforced server-side and Administrators cannot grant Auditor privileges.</div>
      <div className="role-summary-grid">
        {summaries.map(([role, can, cannot]) => (
          <section className="panel admin-card" key={role as string}>
            <h2>{role}</h2>
            <strong className="success-text">Can</strong>
            <ul>{(can as string[]).map((item) => <li key={item}>✓ {item}</li>)}</ul>
            <strong className="danger-text">Cannot</strong>
            <ul>{(cannot as string[]).map((item) => <li key={item}>× {item}</li>)}</ul>
          </section>
        ))}
      </div>
      <section className="panel admin-card table-shell">
        <h2>Permission Matrix</h2>
        <p className="muted">Comprehensive role-permission breakdown across application functions</p>
        <table>
          <thead><tr><th>Area</th><th>Permission</th><th>{Role.User}</th><th>Admin</th><th>{Role.Auditor}</th></tr></thead>
          <tbody>
            {matrix.map(([area, permission, user, admin, auditor]) => (
              <tr key={`${area}-${permission}`}>
                <td>{area}</td><td>{permission}</td>
                <td><StatusBadge status={user} /></td>
                <td><StatusBadge status={admin} /></td>
                <td><StatusBadge status={auditor} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  );
}
