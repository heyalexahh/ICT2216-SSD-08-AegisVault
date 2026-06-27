import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import {
  Anchor,
  ArrowRight,
  Check,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  Database,
  Download,
  ExternalLink,
  Eye,
  Filter,
  LockKeyhole,
  Search,
  Shield,
  ShieldCheck,
  ShieldAlert,
  TrendingUp,
} from "lucide-react";
import { LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import { PageSection } from "../../../components/common/SkeletonPrimitives";
import { auditService } from "../../../services/appServices";
import { Role, SeverityLevel, type AuditEvent } from "../../../types/domain";
import { StatusBadge } from "../../../components/common/StatusBadge";

const auditLogRows: AuditEvent[] = [
  { id: "aud-1056", sequence: 1056, timestamp: "2026-06-27 11:14:22", actor: "USR-0x4f2a", role: Role.User, eventType: "ACCOUNT_LOCKED", category: "Session Management", target: "Account", severity: SeverityLevel.High, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "71ac9e5b2f8d...a21f", entryHash: "d91f34aa09cc...7b84" },
  { id: "aud-1055", sequence: 1055, timestamp: "2026-06-27 09:31:08", actor: "USR-0x7c1b", role: Role.User, eventType: "HIGH_RISK_APPROVED", category: "High-Risk Approval", target: "Transaction", severity: SeverityLevel.Critical, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "8aa231ff00de...7710", entryHash: "9cce23b91ab0...1200" },
  { id: "aud-1054", sequence: 1054, timestamp: "2026-06-27 09:30:44", actor: "USR-0x7c1b", role: Role.User, eventType: "REAUTH_SUCCESS", category: "Authentication", target: "Session", severity: SeverityLevel.Medium, result: "Successful", chain: "Verified", review: "Reviewed", previousHash: "0911bca7e9dd...ca10", entryHash: "1200cd88af44...901a" },
  { id: "aud-1053", sequence: 1053, timestamp: "2026-06-27 08:15:01", actor: "USR-0x2e9c", role: Role.User, eventType: "LOGIN_SUCCESS", category: "Authentication", target: "Session", severity: SeverityLevel.Info, result: "Successful", chain: "Not Yet Verified", review: "Unreviewed", previousHash: "a0a0b0198271...981a", entryHash: "8100fabcd778...1ef0" },
  { id: "aud-1052", sequence: 1052, timestamp: "2026-06-26 22:07:33", actor: "ADM-0001", role: Role.Administrator, eventType: "RISK_CONFIG_CHANGED", category: "Administration", target: "System", severity: SeverityLevel.High, result: "Successful", chain: "Verified", review: "Reviewed", previousHash: "728abc...918a", entryHash: "910fab...778c" },
  { id: "aud-1051", sequence: 1051, timestamp: "2026-06-26 20:14:55", actor: "AUD-0001", role: Role.Auditor, eventType: "AUDIT_LOG_VIEWED", category: "Audit Access", target: "Audit Log", severity: SeverityLevel.Info, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "829abc...117a", entryHash: "010fab...478c" },
  { id: "aud-1050", sequence: 1050, timestamp: "2026-06-26 18:44:12", actor: "USR-0x9a3d", role: Role.User, eventType: "TOTP_FAILURE", category: "Authentication", target: "Session", severity: SeverityLevel.Medium, result: "Failed", chain: "Verified", review: "Unreviewed", previousHash: "229abc...117a", entryHash: "210fab...478c" },
  { id: "aud-1049", sequence: 1049, timestamp: "2026-06-26 17:30:00", actor: "USR-0x3b2c", role: Role.User, eventType: "WALLET_VERIFIED", category: "Wallet Management", target: "Wallet", severity: SeverityLevel.Info, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "329abc...117a", entryHash: "310fab...478c" },
  { id: "aud-1048", sequence: 1048, timestamp: "2026-06-26 15:22:40", actor: "ADM-0001", role: Role.Administrator, eventType: "ACCOUNT_UNLOCKED", category: "Administration", target: "Account", severity: SeverityLevel.High, result: "Successful", chain: "Verified", review: "Reviewed", previousHash: "429abc...117a", entryHash: "410fab...478c" },
  { id: "aud-1047", sequence: 1047, timestamp: "2026-06-26 14:00:05", actor: "USR-0x6d4e", role: Role.User, eventType: "TX_RISK_EVALUATED", category: "Transaction Risk Eval", target: "Transaction", severity: SeverityLevel.Medium, result: "Successful", chain: "Verified", review: "Unreviewed", previousHash: "529abc...117a", entryHash: "510fab...478c" },
];

export function AuditOverviewPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof auditService.getOverview>> | null>(null);
  useEffect(() => { void auditService.getOverview().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={8} />;
  return (
    <div className="audit-overview-page">
      <div className="audit-metric-grid">
        <AuditMetric title="Total Audit Events" value="1,036" detail="+156 vs. last month" icon={<Database />} chip="All Periods" />
        <AuditMetric title="Critical Security Events" value="23" detail="12 unresolved in 24 hrs" icon={<ShieldAlert />} chip="Needs Review" tone="danger" />
        <AuditMetric title="Audit Chain Status" value="Healthy" detail="Last verified: 09:00 today" icon={<Shield />} chip="Verified" />
        <AuditMetric title="Latest Audit Anchor" value="ANC-042" detail="Seq 1000-1056 · Jun 27" icon={<Anchor />} chip="Anchored" tone="info" />
        <AuditMetric title="Failed Auth Events" value="47" detail="Login: 35 · TOTP: 9 · Recovery: 3" icon={<LockKeyhole />} chip="This Week" tone="warning" />
        <AuditMetric title="High-Risk Tx Approvals" value="31" detail="Approved: 28 · Rejected / Cancelled: 3" icon={<TrendingUp />} chip="Jun 27" tone="pink" />
        <AuditMetric title="Export Activity" value="8" detail="0 failed · Last: 08:45 today" icon={<Download />} chip="This Week" tone="info" />
        <AuditMetric title="Auditor Access Activity" value="94" detail="Views: 87 · Verifications: 5 · Exports: 2" icon={<Eye />} chip="This Week" />
      </div>
      <section className="panel audit-trend-card">
        <div className="audit-section-head"><div><h2>Security Event Trend</h2><p>Audit events by category over selected period</p></div><div className="audit-range-tabs"><button>24 Hours</button><button className="active">7 Days</button><button>30 Days</button></div></div>
        <div className="audit-area-chart" aria-hidden="true" />
        <p className="muted">Text summary: Login successes averaged 143/day. 2 account lockouts detected. Risk events stable.</p>
      </section>
      <div className="audit-two-grid">
        <section className="panel audit-distribution-card"><h2>Event Severity Distribution</h2><p>Click a severity to filter the audit log</p><div className="audit-donut-row"><div className="audit-donut"><strong>1,036</strong><span>total</span></div><AuditLegend /></div></section>
        <section className="panel audit-type-card"><h2>Event Type Distribution</h2><p>Most frequent event categories</p>{["Authentication", "Tx Risk Evaluation", "High-Risk Approval", "Administration", "Audit Access", "Other"].map((label, index) => <div className="audit-horizontal-bar" key={label}><span>{label}</span><i style={{ width: `${92 - index * 10}%` }} /></div>)}</section>
      </div>
      <section className="panel audit-integrity-strip"><div><h2><ShieldCheck size={22} /> Audit Integrity Status</h2><p><span>Chain Healthy</span> · Last verified: 2026-06-27 09:00</p></div><Link to="/audit/integrity">Verify Entire Chain</Link><div className="audit-integrity-metrics">{["Total Entries|1,056", "First Sequence|#1", "Latest Sequence|#1,056", "Last Verified|#1,056", "Signing Key|KEY-2026-001", "Hash Continuity|Intact ✓"].map((item) => { const [label, value] = item.split("|"); return <div key={label}><span>{label}</span><strong>{value}</strong></div>; })}</div></section>
      <AuditTablePanel title="Events Requiring Attention" rows={auditLogRows.slice(0, 5)} attention />
      <AuditTablePanel title="Recent Audit Events" rows={auditLogRows.slice(0, 6)} />
      <div className="audit-two-grid"><AuditActivityPanel /><AuditHealthPanel /></div>
    </div>
  );
}

export function AuditLogsPage() {
  return (
    <div className="audit-logs-page">
      <div className="audit-log-toolbar"><label className="wallet-search"><Search size={18} /><input aria-label="Search audit logs" placeholder="Search actor, event type, seq..." /></label><button className="history-filter-button"><Filter size={18} /> Filters</button><button className="history-filter-button export"><Download size={16} /> Export Results</button><select aria-label="Date filter" /><select aria-label="Rows per page" /></div>
      <p><strong>12</strong> events matched</p>
      <AuditTablePanel title="Audit Log Results" rows={auditLogRows} logs />
    </div>
  );
}

export function AuditEventDetailsPage() {
  const { auditId } = useParams();
  const [event, setEvent] = useState<AuditEvent | null>(null);
  useEffect(() => { void auditService.getLog(auditId ?? "").then(setEvent); }, [auditId]);
  if (!event) return <LoadingSkeleton rows={5} />;
  return <div className="admin-page"><PageSection title={`Audit Event #${event.sequence}`} subtitle="Read-only event details"><dl className="detail-list wide"><dt>Event ID</dt><dd>{event.id}</dd><dt>Timestamp</dt><dd>{event.timestamp}</dd><dt>Actor ID</dt><dd>{event.actor}</dd><dt>Actor role</dt><dd>{event.role}</dd><dt>Event type</dt><dd>{event.eventType}</dd><dt>Category</dt><dd>{event.category}</dd><dt>Target</dt><dd>{event.target}</dd><dt>Severity</dt><dd><StatusBadge status={event.severity} /></dd><dt>Result</dt><dd>{event.result}</dd><dt>Previous hash</dt><dd><code>{event.previousHash}</code></dd><dt>Entry hash</dt><dd><code>{event.entryHash}</code></dd><dt>Verification status</dt><dd>{event.chain}</dd></dl></PageSection></div>;
}

export function ChainIntegrityPage() {
  const [state, setState] = useState<"initial" | "progress" | "success">("initial");
  return (
    <div className="audit-narrow-page">
      <section className="panel chain-scope-card">
        <h2><Shield size={22} /> Verification Scope</h2>
        <div className="chain-tabs"><button className="active">Entire Chain</button><button>New Since Last</button><button>Custom Range</button><button>Date Range</button></div>
        {state === "initial" && <div className="chain-summary"><h3>Pre-Verification Summary</h3><div>{["Entries to Verify|1,056", "First Sequence|#1", "Last Sequence|#1056", "Anchors Involved|42", "Est. Duration|~2 min 10s"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Last successful verification: 2026-06-27 09:00:00 · Ref VER-2026062700</p></div>}
        <button className="security-primary" type="button" onClick={() => setState(state === "success" ? "progress" : "progress")}>{state === "success" ? "Verify Again" : "Start Verification"}</button>
      </section>
      {state === "progress" && <section className="panel verification-progress"><h2>Verification In Progress</h2><div><span>Checking sequence #592</span><span>56% · 1s elapsed</span></div><progress max={100} value={56} /><p className="sr-only">Current sequence #592</p><div className="chain-progress-grid">{["Entries Verified|591", "Signatures Verified|591", "Hash Links|590", "Anchors|23"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><button className="secondary-button inline-button" onClick={() => setState("success")}>Finish successful</button></section>}
      {state === "success" && <section className="panel chain-success-card"><div><Check size={30} /><div><h2>Chain Integrity Confirmed</h2><p>All entries, signatures, hash links and anchors verified successfully.</p></div><button><Download size={16} /> Download Report</button></div><div className="chain-progress-grid">{["Entries Verified|1,056", "Signatures|1,056", "Anchors Verified|42", "Verification Ref|VER-MQW2EMZV"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Completed: 3:55:22 PM · No modifications were made to any audit records.</p></section>}
      <VerificationHistory />
    </div>
  );
}

export function ExportEvidencePage() {
  const [preview, setPreview] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  return (
    <div className="audit-narrow-page">
      {!preview ? <section className="panel export-scope-card"><h2><Download size={22} /> Export Scope</h2><div className="export-form-grid">{["Date Range — From", "Date Range — To", "Sequence — From", "Sequence — To", "Event Category", "Minimum Severity", "Export Purpose *", "Case / Reference Number"].map((label, index) => <label key={label}>{label}<input defaultValue={index === 2 ? "800" : index === 3 ? "1056" : ""} placeholder={label.startsWith("Export") ? "e.g. Compliance audit Q2 2026" : label.startsWith("Case") ? "Optional" : ""} /></label>)}</div><div className="export-includes"><strong>Export package includes:</strong>{["Audit entries", "Ed25519 signatures", "Export manifest", "Entry hashes", "Signing-key information", "Export hash", "Previous-hash links", "Anchor records", "Verification instructions"].map((item) => <span key={item}>{item}</span>)}</div><button className="security-primary" type="button" onClick={() => setPreview(true)}><ArrowRight size={16} /> Preview Export</button></section> : <ExportPreview onBack={() => setPreview(false)} onGenerate={() => setToast("EXP-2026062701 generated.")} />}
      <ExportHistory />
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

export function AuditorSecuritySettingsPage() {
  return (
    <div className="security-settings-page auditor-security">
      <section className="settings-section"><div className="settings-heading"><span><Shield /></span><div><h2>Auditor Security Settings</h2><p>Read-only access protection and session controls.</p></div></div><div className="authenticator-status"><div><strong>Authenticator App</strong><p>TOTP authentication is active and required for evidence export.</p></div><span className="wallet-status active">Active</span></div></section>
      <section className="settings-section"><div className="settings-heading"><span><Eye /></span><div><h2>Access Preferences</h2><p>Audit screens remain read-only. Sensitive values are masked by default.</p></div></div><div className="privacy-card"><label className="privacy-toggle-row"><span><strong>Mask actor identifiers</strong><small>Truncate actor IDs in audit tables</small></span><input type="checkbox" defaultChecked /></label><label className="privacy-toggle-row"><span><strong>Require re-auth before export</strong><small>Prompt before evidence generation</small></span><input type="checkbox" defaultChecked /></label></div></section>
      <section className="settings-section"><div className="settings-heading"><span><Database /></span><div><h2>Active Sessions</h2><p>Devices currently signed in to your auditor account.</p></div></div><div className="session-card-grid"><article className="session-card"><div><Eye size={16} /><strong>Chrome 125</strong><span>Current</span></div><p>Windows 11</p><p>Singapore (approx.)</p><footer><span>Now</span></footer></article><article className="session-card"><div><Eye size={16} /><strong>Safari 17</strong></div><p>macOS Sonoma</p><p>Singapore (approx.)</p><footer><span>1d ago</span><button>Revoke</button></footer></article></div></section>
    </div>
  );
}

function AuditMetric({ title, value, detail, icon, chip, tone = "success" }: { title: string; value: string; detail: string; icon: ReactNode; chip: string; tone?: "success" | "danger" | "warning" | "pink" | "info" }) {
  return <article className={`panel audit-metric ${tone}`}><div><span>{icon}</span><b>{chip}</b></div><p>{title}</p><strong>{value}</strong><small>{detail}</small><Link to="/audit/logs">View log <ArrowRight size={13} /></Link></article>;
}

function AuditTablePanel({ title, rows, attention = false, logs = false }: { title: string; rows: AuditEvent[]; attention?: boolean; logs?: boolean }) {
  return <section className="panel audit-table-panel"><div className="audit-section-head"><h2>{title}{attention && <span>3 unreviewed</span>}</h2>{!logs && <Link to="/audit/logs">View all <ArrowRight size={14} /></Link>}</div><div className="audit-table-scroll"><table><thead><tr><th>Seq</th><th>Timestamp</th><th>Actor</th><th>Role</th><th>Event Type</th><th>Category</th><th>Target</th><th>Severity</th><th>Result</th><th>Chain</th><th>Review</th><th></th></tr></thead><tbody>{rows.map((event) => <tr key={event.id}><td>#{event.sequence}</td><td>{event.timestamp}</td><td>{event.actor}</td><td>{event.role}</td><td>{event.eventType}</td><td>{event.category}</td><td>{event.target}</td><td><AuditSeverityBadge severity={event.severity} /></td><td className={event.result === "Failed" ? "danger-text" : "success-text"}>{event.result}</td><td><span className="audit-chain-badge">{event.chain}</span></td><td>{event.review === "Reviewed" ? <span className="success-text">✓ Reviewed</span> : "Mark"}</td><td><Link to={`/audit/logs/${event.id}`}><ExternalLink size={15} /></Link></td></tr>)}</tbody></table></div>{logs && <div className="history-pagination"><span>12 results · Page 1 of 2</span><div><button><ChevronLeft size={16} /></button><button className="active">1</button><button>2</button><button><ChevronRight size={16} /></button></div></div>}</section>;
}

function AuditSeverityBadge({ severity }: { severity: SeverityLevel }) {
  const tone = severity === SeverityLevel.Critical ? "danger" : severity === SeverityLevel.High ? "warning" : severity === SeverityLevel.Medium ? "info" : "neutral";
  return <span className={`audit-severity ${tone}`}>● {severity}</span>;
}

function VerificationHistory() {
  const rows = ["VER-2026062700|AUD-0001|Full chain|#1-1,056|09:00:00|1m 34s|Passed|-", "VER-2026062600|AUD-0001|New since last|#980-1,030|14:00:01|47s|Passed|-", "VER-2026062201|AUD-0001|Custom range|#800-900|11:15:00|42s|Passed|-", "VER-2026062001|AUD-0001|Full chain|#1-950|08:00:00|2m 11s|Passed|-", "VER-2026061801|AUD-0002|Custom range|#500-600|16:30:00|28s|Failed|#574"];
  return <section className="panel verification-history"><div className="audit-section-head"><h2>Verification History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Started By</th><th>Scope</th><th>Range</th><th>Start Time</th><th>Duration</th><th>Result</th><th>Failed Seq</th><th>Report</th></tr></thead><tbody>{rows.map((row) => { const c = row.split("|"); return <tr key={row}>{c.map((cell, i) => <td className={cell === "Failed" ? "danger-text" : cell === "Passed" ? "success-text" : ""} key={i}>{cell}</td>)}<td><button className="link-button">View</button></td></tr>; })}</tbody></table></section>;
}

function ExportPreview({ onBack, onGenerate }: { onBack: () => void; onGenerate: () => void }) {
  return <section className="panel export-preview-card"><h2>Export Preview</h2><div className="export-preview-metrics">{["Records|257", "Sequence Range|#800-1056", "Signatures|257", "Anchors|10", "File Size|46 KB"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><dl><dt>Purpose</dt><dd>asdf</dd><dt>Case Ref</dt><dd>—</dd><dt>Date Range</dt><dd>2026-06-01 → 2026-06-27</dd><dt>Category</dt><dd>All</dd><dt>Severity</dt><dd>All</dd></dl><p className="submit-notice warning"><ShieldAlert size={16} /> This export will itself be recorded as an audit event. Download links expire after 30 days.</p><div className="submit-actions"><button className="submit-secondary" onClick={onBack}>Back</button><button className="submit-primary" onClick={onGenerate}><Shield size={16} /> Generate Tamper-Evident Export</button></div></section>;
}

function ExportHistory() {
  const rows = ["EXP-2026062701|AUD-0001|Compliance audit Q2|Jun 1-Jun 27|257|08:45:00|2026-07-27|Ready", "EXP-2026062001|AUD-0001|Security review|May 1-Jun 20|461|14:00:00|2026-07-20|Ready", "EXP-2026061801|AUD-0002|Incident investigation|Jun 10-Jun 18|81|09:30:00|2026-07-18|Expired", "EXP-2026061001|AUD-0001|Monthly review|May 1-May 31|100|16:00:00|2026-07-10|Downloaded", "EXP-2026060501|AUD-0001|Test export|Jun 1-Jun 5|31|11:00:00|2026-07-05|Failed"];
  return <section className="panel export-history"><div className="audit-section-head"><h2>Export History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Requested By</th><th>Purpose</th><th>Date Range</th><th>Records</th><th>Created</th><th>Expires</th><th>Status</th></tr></thead><tbody>{rows.map((row) => <tr key={row}>{row.split("|").map((cell, index) => <td key={index}>{index === 7 ? <span className={`export-status ${cell.toLowerCase()}`}>{cell}</span> : cell}</td>)}</tr>)}</tbody></table></section>;
}

function AuditLegend() {
  return <div className="audit-legend">{["Critical|23|+3", "High|87|+12", "Medium|234|-8", "Low|398|+21", "Informational|294|+45"].map((item) => { const [label, value, delta] = item.split("|"); return <span key={label}><i />{label}<b>{value}</b><em>{delta}</em></span>; })}</div>;
}

function AuditActivityPanel() {
  return <section className="panel audit-side-list"><h2>Recent Auditor Activity</h2>{["Audit log viewed|Seq 1040-1055|11:20", "Integrity verification|Full chain|09:00", "Tamper-evident export|Jun 20-Jun 27|08:45", "Filter search performed|Critical severity|Yesterday", "Audit event details viewed|Seq 1042|Yesterday"].map((item) => { const [title, text, time] = item.split("|"); return <article key={item}><Eye size={16} /><div><strong>{title}</strong><p>{text}</p></div><span>{time}<b>Success</b></span></article>; })}</section>;
}

function AuditHealthPanel() {
  return <section className="panel audit-health"><h2>System & Service Health <span>Read-only</span></h2>{["Audit Service|Operational", "Audit Database Connection|Operational", "Signature Verification|Operational", "Anchor Verification|Degraded", "Latest Anchor Creation|2026-06-27 00:00", "Last Successful Audit Write|11:14:22", "Pending Audit Writes|0", "Failed Audit Writes|0"].map((item) => { const [label, value] = item.split("|"); return <div key={label}><span>{label}</span><b className={value === "Degraded" ? "warning-text" : value === "Operational" ? "success-text" : ""}>{value}</b></div>; })}</section>;
}
