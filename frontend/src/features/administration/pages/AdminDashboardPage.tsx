import { Lock, RotateCcw, Settings, ShieldCheck, UserCheck, Users, UserX } from "lucide-react";
import { useEffect, useState, type CSSProperties } from "react";
import { Link, useNavigate } from "react-router-dom";
import { SummaryCard } from "../../../components/common/SummaryCard";
import { StaggeredCards } from "../../../components/common/Motion";
import { ErrorState, LoadingSkeleton } from "../../../components/common/Feedback";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { adminService, type AdminDashboard } from "../../../services/adminService";
import { AccountStatus } from "../../../types/domain";
import { ChartCard } from "../components/AdminUi";

export function AdminDashboardPage() {
  const [dashboard, setDashboard] = useState<AdminDashboard | null>(null);
  const [error, setError] = useState(false);
  const navigate = useNavigate();

  useEffect(() => {
    adminService.getAdminDashboard().then(setDashboard).catch(() => setError(true));
  }, []);

  if (error) return <ErrorState title="Unable to load Administrator dashboard" />;
  if (!dashboard) return <LoadingSkeleton rows={6} />;

  const cards = [
    ["Total Users", String(dashboard.totals.totalUsers), "All accounts", <Users size={20} />, undefined],
    ["Active", String(dashboard.totals.active), "Can sign in", <UserCheck size={20} />, AccountStatus.Active],
    ["Locked", String(dashboard.totals.locked), "Login blocked", <Lock size={20} />, AccountStatus.Locked],
    ["Disabled", String(dashboard.totals.disabled), "By admin", <UserX size={20} />, AccountStatus.Disabled],
    ["Password Reset", String(dashboard.totals.passwordReset), "Required on next login", <RotateCcw size={20} />, AccountStatus.PasswordResetRequired],
    ["Need Attention", String(dashboard.totals.needAttention), "Review required", <ShieldCheck size={20} />, "attention"],
  ] as const;
  const statusBars = [
    ["Active", dashboard.totals.active * 3, ""],
    ["Locked", Math.max(18, dashboard.totals.locked * 6), "warning-bar"],
    ["Disabled", Math.max(18, dashboard.totals.disabled * 8), "danger-bar"],
    ["Pwd Reset", Math.max(18, dashboard.totals.passwordReset * 6), "info-bar"],
  ] as const;

  return (
    <div className="admin-page">
      <StaggeredCards className="dashboard-grid six">
        {cards.map(([label, value, detail, icon, filter]) => (
          <button
            className="summary-button"
            key={label}
            type="button"
            onClick={() => filter && navigate(`/admin/users?status=${encodeURIComponent(filter)}`)}
          >
            <SummaryCard label={label} value={value} detail={detail} icon={icon} />
          </button>
        ))}
      </StaggeredCards>

      <div className="admin-dashboard-layout">
        <ChartCard
          title="Account Status Overview"
          summary={`${dashboard.totals.active} active, ${dashboard.totals.locked} locked, ${dashboard.totals.disabled} disabled, ${dashboard.totals.passwordReset} requiring password reset.`}
        >
          <div className="bar-chart motion-bar-chart" aria-hidden="true">
            {statusBars.map(([label, height, className], index) => (
              <span
                className={className}
                key={label}
                style={{ height: `${height}px`, "--bar-index": index } as CSSProperties}
              >
                <b>{label}</b>
              </span>
            ))}
          </div>
        </ChartCard>

        <section className="panel admin-card">
          <div className="panel-heading">
            <div><h2>Accounts Requiring Attention</h2><p className="muted">Locked, disabled or high-risk activity</p></div>
            <Link to="/admin/users">View all</Link>
          </div>
          <table>
            <thead><tr><th>Email</th><th>Status</th><th>Reason</th><th>Last Login</th><th>Action</th></tr></thead>
            <tbody>
              {dashboard.attentionUsers.map((user) => (
                <tr key={user.id}>
                  <td>{user.maskedEmail}</td>
                  <td><StatusBadge status={user.status} /></td>
                  <td>{user.attentionReason}</td>
                  <td>{user.lastLogin}</td>
                  <td><Link to={`/admin/users?user=${user.id}`}>{user.status === AccountStatus.Disabled ? "Enable" : user.status === AccountStatus.Locked ? "Unlock" : "View"}</Link></td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      </div>

      <div className="admin-dashboard-layout two">
        <section className="panel admin-card">
          <h2>Recent Administrative Actions</h2>
          <p className="muted">Administrator-only operations</p>
          <div className="activity-list">
            {dashboard.recentActions.map((action) => (
              <article key={action.id}>
                <ShieldCheck size={18} />
                <div><strong>{action.actionType}</strong><p>{action.maskedTargetUser} by {action.administratorId}</p></div>
                <span>{action.relativeTime}<br /><b>{action.result}</b></span>
              </article>
            ))}
          </div>
        </section>
        <section className="panel admin-card">
          <div className="panel-heading">
            <div><h2>System Risk Configuration</h2><p className="muted">Current active parameters</p></div>
            <Link className="status-pill" to="/admin/risk-configuration"><Settings size={14} /> Manage</Link>
          </div>
          <dl className="summary-list">
            <dt>High-value transaction threshold</dt><dd>${dashboard.riskSummary.highValueThreshold.toLocaleString()} USD</dd>
            <dt>Repeated transaction count</dt><dd>{dashboard.riskSummary.repeatedTransactionCount} transactions</dd>
            <dt>Repeated activity time window</dt><dd>{dashboard.riskSummary.repeatedActivityWindowHours} hours</dd>
            <dt>Minimum user threshold</dt><dd>${dashboard.riskSummary.minimumUserThreshold.toLocaleString()} USD</dd>
            <dt>Maximum user threshold</dt><dd>${dashboard.riskSummary.maximumUserThreshold.toLocaleString()} USD</dd>
            <dt>Last updated</dt><dd>{dashboard.riskSummary.lastUpdated}</dd>
          </dl>
        </section>
      </div>
    </div>
  );
}
