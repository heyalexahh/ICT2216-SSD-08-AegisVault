import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import {
  Anchor,
  ArrowLeft,
  ArrowRight,
  CalendarDays,
  Check,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  Clipboard,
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
import { auditService } from "../../../services/appServices";
import { Role, SeverityLevel, type AuditEvent } from "../../../types/domain";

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

type AuditLogFilters = {
  from: string;
  to: string;
  severity: "" | SeverityLevel;
  eventType: string;
};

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
        <AuditMetric title="Latest Audit Anchor" value="ANC-042" detail="Seq 1000-1056 Â· Jun 27" icon={<Anchor />} chip="Anchored" tone="info" />
        <AuditMetric title="Failed Auth Events" value="47" detail="Login: 35 Â· TOTP: 9 Â· Recovery: 3" icon={<LockKeyhole />} chip="This Week" tone="warning" />
        <AuditMetric title="High-Risk Tx Approvals" value="31" detail="Approved: 28 Â· Rejected / Cancelled: 3" icon={<TrendingUp />} chip="Jun 27" tone="pink" />
        <AuditMetric title="Export Activity" value="8" detail="0 failed Â· Last: 08:45 today" icon={<Download />} chip="This Week" tone="info" />
        <AuditMetric title="Auditor Access Activity" value="94" detail="Views: 87 Â· Verifications: 5 Â· Exports: 2" icon={<Eye />} chip="This Week" />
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
      <section className="panel audit-integrity-strip"><div><h2><ShieldCheck size={22} /> Audit Integrity Status</h2><p><span>Chain Healthy</span> Â· Last verified: 2026-06-27 09:00</p></div><Link to="/audit/integrity">Verify Entire Chain</Link><div className="audit-integrity-metrics">{["Total Entries|1,056", "First Sequence|#1", "Latest Sequence|#1,056", "Last Verified|#1,056", "Signing Key|KEY-2026-001", "Hash Continuity|Intact âœ“"].map((item) => { const [label, value] = item.split("|"); return <div key={label}><span>{label}</span><strong>{value}</strong></div>; })}</div></section>
      <AuditTablePanel title="Events Requiring Attention" rows={auditLogRows.slice(0, 5)} attention />
      <AuditTablePanel title="Recent Audit Events" rows={auditLogRows.slice(0, 6)} />
      <div className="audit-two-grid"><AuditActivityPanel /><AuditHealthPanel /></div>
    </div>
  );
}

export function AuditLogsPage() {
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [exportOpen, setExportOpen] = useState(false);
  const [filters, setFilters] = useState<AuditLogFilters>({ from: "", to: "", severity: "", eventType: "" });
  const [appliedFilters, setAppliedFilters] = useState<AuditLogFilters>(filters);
  const [exportFormat, setExportFormat] = useState<"CSV" | "JSON">("CSV");
  const [exportScope, setExportScope] = useState<"Current Page" | "All Results">("Current Page");
  const [datePreset, setDatePreset] = useState("7d");
  const [rowsPerPage, setRowsPerPage] = useState(10);
  const [toast, setToast] = useState<string | null>(null);
  const eventTypes = Array.from(new Set(auditLogRows.map((event) => event.eventType)));
  const filteredRows = auditLogRows.filter((event) => {
    const eventDate = event.timestamp.slice(0, 10);
    return (
      (!appliedFilters.from || eventDate >= appliedFilters.from) &&
      (!appliedFilters.to || eventDate <= appliedFilters.to) &&
      (!appliedFilters.severity || event.severity === appliedFilters.severity) &&
      (!appliedFilters.eventType || event.eventType === appliedFilters.eventType)
    );
  });
  const pageRows = filteredRows.slice(0, rowsPerPage);

  function applyFilters() {
    setAppliedFilters(filters);
    setFiltersOpen(false);
    setToast("Audit filters applied.");
  }

  function clearFilters() {
    const cleared: AuditLogFilters = { from: "", to: "", severity: "", eventType: "" };
    setFilters(cleared);
    setAppliedFilters(cleared);
    setToast("Audit filters cleared.");
  }

  function downloadExport() {
    const exportRows = exportScope === "Current Page" ? pageRows : filteredRows;
    const filename = `audit-logs-${exportScope === "Current Page" ? "page" : "all"}.${exportFormat.toLowerCase()}`;
    const body = exportFormat === "JSON"
      ? JSON.stringify(exportRows, null, 2)
      : [
          "sequence,timestamp,actor,role,eventType,category,target,severity,result,chain,review",
          ...exportRows.map((event) => [
            event.sequence,
            event.timestamp,
            event.actor,
            event.role,
            event.eventType,
            event.category,
            event.target,
            event.severity,
            event.result,
            event.chain,
            event.review,
          ].map((value) => `"${String(value).replace(/"/g, '""')}"`).join(",")),
        ].join("\n");
    const blob = new Blob([body], { type: exportFormat === "JSON" ? "application/json" : "text/csv" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = filename;
    link.click();
    URL.revokeObjectURL(url);
    setExportOpen(false);
    setToast(`${exportFormat} export downloaded for ${exportScope.toLowerCase()}.`);
  }

  return (
    <div className="audit-logs-page">
      <div className="audit-log-toolbar">
        <label className="wallet-search"><Search size={18} /><input aria-label="Search audit logs" placeholder="Search actor, event type, seq..." /></label>
        <button className="history-filter-button" type="button" onClick={() => setFiltersOpen(true)}><Filter size={18} /> Filters</button>
        <button className="history-filter-button export" type="button" onClick={() => setExportOpen(true)}><Download size={16} /> Export Results</button>
        <select className="audit-toolbar-select" aria-label="Date filter" value={datePreset} onChange={(event) => setDatePreset(event.target.value)}>
          <option value="24h">Last 24 hours</option>
          <option value="7d">Last 7 days</option>
          <option value="30d">Last 30 days</option>
          <option value="all">All dates</option>
        </select>
        <select className="audit-toolbar-select" aria-label="Rows per page" value={rowsPerPage} onChange={(event) => setRowsPerPage(Number(event.target.value))}>
          <option value="10">10 rows</option>
          <option value="25">25 rows</option>
          <option value="50">50 rows</option>
        </select>
      </div>
      <p><strong>{filteredRows.length}</strong> events matched</p>
      <AuditTablePanel title="Audit Log Results" rows={pageRows} totalRows={filteredRows.length} logs />

      {filtersOpen && (
        <div className="history-drawer-backdrop" role="presentation" onClick={() => setFiltersOpen(false)}>
          <aside className="transaction-drawer audit-filter-drawer" role="dialog" aria-modal="true" aria-labelledby="audit-filter-title" onClick={(event) => event.stopPropagation()}>
            <div className="drawer-title-row">
              <h2 id="audit-filter-title">Filters</h2>
              <button className="link-button" type="button" onClick={() => setFiltersOpen(false)}>Close</button>
            </div>
            <label className="audit-filter-field">
              <span>From date</span>
              <input type="date" value={filters.from} onChange={(event) => setFilters({ ...filters, from: event.target.value })} />
            </label>
            <label className="audit-filter-field">
              <span>To date</span>
              <input type="date" value={filters.to} onChange={(event) => setFilters({ ...filters, to: event.target.value })} />
            </label>
            <label className="audit-filter-field">
              <span>Severity</span>
              <select value={filters.severity} onChange={(event) => setFilters({ ...filters, severity: event.target.value as AuditLogFilters["severity"] })}>
                <option value="">All severities</option>
                {Object.values(SeverityLevel).map((severity) => <option key={severity} value={severity}>{severity}</option>)}
              </select>
            </label>
            <label className="audit-filter-field">
              <span>Event type</span>
              <select value={filters.eventType} onChange={(event) => setFilters({ ...filters, eventType: event.target.value })}>
                <option value="">All event types</option>
                {eventTypes.map((eventType) => <option key={eventType} value={eventType}>{eventType}</option>)}
              </select>
            </label>
            <div className="audit-modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={clearFilters}>Clear</button>
              <button className="primary-button inline-button" type="button" onClick={applyFilters}>Apply</button>
            </div>
          </aside>
        </div>
      )}

      {exportOpen && (
        <div className="modal-backdrop audit-modal-backdrop" role="presentation" onClick={() => setExportOpen(false)}>
          <section className="panel modal audit-export-modal" role="dialog" aria-modal="true" aria-labelledby="audit-export-title" onClick={(event) => event.stopPropagation()}>
            <h2 id="audit-export-title">Export Results</h2>
            <p>Choose the evidence format and result scope for this audit export.</p>
            <div className="audit-export-options">
              <label>
                <span>Export format</span>
                <select value={exportFormat} onChange={(event) => setExportFormat(event.target.value as "CSV" | "JSON")}>
                  <option value="CSV">CSV</option>
                  <option value="JSON">JSON</option>
                </select>
              </label>
              <label>
                <span>Scope</span>
                <select value={exportScope} onChange={(event) => setExportScope(event.target.value as "Current Page" | "All Results")}>
                  <option value="Current Page">Current Page</option>
                  <option value="All Results">All Results</option>
                </select>
              </label>
            </div>
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={() => setExportOpen(false)}>Cancel</button>
              <button className="primary-button inline-button" type="button" onClick={downloadExport}><Download size={16} /> Download</button>
            </div>
          </section>
        </div>
      )}

      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

export function AuditEventDetailsPage() {
  const { auditId } = useParams();
  const [event, setEvent] = useState<AuditEvent | null>(null);
  const [verified, setVerified] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  useEffect(() => { void auditService.getLog(auditId ?? "").then(setEvent); }, [auditId]);
  if (!event) return <LoadingSkeleton rows={5} />;
  const auditEvent = event;

  function copyValue(label: string, value: string) {
    void navigator.clipboard?.writeText(value);
    setToast(`${label} copied.`);
  }

  function verifyEvent() {
    setVerified(true);
    setToast(`Audit #${auditEvent.sequence} verified and marked correct.`);
  }

  const verificationStatus = verified ? "Verified" : auditEvent.chain;

  return (
    <div className="audit-detail-page">
      <nav className="audit-detail-breadcrumb" aria-label="Audit detail breadcrumb">
        <Link to="/audit/logs"><ArrowLeft size={17} /> Audit Logs</Link>
        <span>/</span>
        <strong>Audit #{auditEvent.sequence}</strong>
      </nav>

      <section className="panel audit-detail-hero">
        <div>
          <span className="audit-detail-kicker">Read-only event details</span>
          <h2>Audit Event #{auditEvent.sequence}</h2>
          <p>{auditEvent.category} event for {auditEvent.target.toLowerCase()} review.</p>
        </div>
        <button className="audit-verify-button" type="button" onClick={verifyEvent}>
          <ShieldCheck size={17} /> {verified ? "Marked Correct" : "Verify & Mark Correct"}
        </button>
      </section>

      <div className="audit-detail-grid">
        <AuditDetailCard title="Header">
          <AuditDetailRow label="Event ID" copyValue={auditEvent.id} onCopy={copyValue}>{auditEvent.id}</AuditDetailRow>
          <AuditDetailRow label="Timestamp">{auditEvent.timestamp}</AuditDetailRow>
          <AuditDetailRow label="Severity"><AuditPill tone={auditEvent.severity === SeverityLevel.Critical ? "danger" : "warning"}>{auditEvent.severity}</AuditPill></AuditDetailRow>
        </AuditDetailCard>

        <AuditDetailCard title="Context">
          <AuditDetailRow label="Actor ID" mono copyValue={auditEvent.actor} onCopy={copyValue}>{auditEvent.actor}</AuditDetailRow>
          <AuditDetailRow label="Actor role">{auditEvent.role}</AuditDetailRow>
          <AuditDetailRow label="Event type"><AuditPill tone="danger"><ShieldAlert size={13} /> {auditEvent.eventType}</AuditPill></AuditDetailRow>
          <AuditDetailRow label="Target">{auditEvent.target}</AuditDetailRow>
        </AuditDetailCard>

        <AuditDetailCard title="Security / System">
          <AuditDetailRow label="Result"><AuditPill tone={auditEvent.result === "Successful" ? "success" : "danger"}><Check size={13} /> {auditEvent.result}</AuditPill></AuditDetailRow>
          <AuditDetailRow label="Verification status"><AuditPill tone={verificationStatus === "Verified" ? "success" : verificationStatus === "Failed" ? "danger" : "info"}><Check size={13} /> {verificationStatus}</AuditPill></AuditDetailRow>
          <AuditDetailRow label="Previous hash" mono copyValue={auditEvent.previousHash} onCopy={copyValue}>{auditEvent.previousHash}</AuditDetailRow>
          <AuditDetailRow label="Entry hash" mono copyValue={auditEvent.entryHash} onCopy={copyValue}>{auditEvent.entryHash}</AuditDetailRow>
        </AuditDetailCard>
      </div>

      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

function AuditDetailCard({ title, children }: { title: string; children: ReactNode }) {
  return <article className="panel audit-detail-card"><h3>{title}</h3><dl>{children}</dl></article>;
}

function AuditDetailRow({ label, children, mono = false, copyValue: value, onCopy }: { label: string; children: ReactNode; mono?: boolean; copyValue?: string; onCopy?: (label: string, value: string) => void }) {
  return (
    <div className="audit-detail-row">
      <dt>{label}</dt>
      <dd className={mono ? "mono" : ""}>
        <span>{children}</span>
        {value && <button className="audit-copy-button" type="button" aria-label={`Copy ${label}`} onClick={() => onCopy?.(label, value)}><Clipboard size={14} /></button>}
      </dd>
    </div>
  );
}

function AuditPill({ tone, children }: { tone: "success" | "warning" | "danger" | "info"; children: ReactNode }) {
  return <span className={`audit-detail-pill ${tone}`}>{children}</span>;
}

export function ChainIntegrityPage() {
  const [state, setState] = useState<"idle" | "in-progress" | "completed">("idle");
  const [progress, setProgress] = useState(0);
  const [scope, setScope] = useState("Entire Chain");
  const [dateFrom, setDateFrom] = useState("2026-06-01");
  const [dateTo, setDateTo] = useState("2026-06-27");
  const entriesVerified = Math.round(1056 * progress / 100);
  const signaturesVerified = entriesVerified;
  const hashLinks = Math.max(0, entriesVerified - 1);
  const anchors = Math.round(42 * progress / 100);

  useEffect(() => {
    if (state !== "in-progress") return undefined;
    const timer = window.setInterval(() => {
      setProgress((current) => Math.min(100, current + 4));
    }, 90);
    return () => window.clearInterval(timer);
  }, [state]);

  useEffect(() => {
    if (state === "in-progress" && progress >= 100) {
      const timer = window.setTimeout(() => setState("completed"), 280);
      return () => window.clearTimeout(timer);
    }
    return undefined;
  }, [progress, state]);

  function handleVerificationAction() {
    if (state === "completed") {
      setProgress(0);
      setState("idle");
      return;
    }
    setProgress(0);
    setState("in-progress");
  }

  return (
    <div className="audit-narrow-page chain-integrity-page">
      <section className="panel chain-scope-card">
        <h2><Shield size={22} /> Verification Scope</h2>
        <div className="chain-tabs">{["Entire Chain", "New Since Last", "Custom Range", "Date Range"].map((tab) => <button className={scope === tab ? "active" : ""} type="button" key={tab} onClick={() => setScope(tab)}>{tab}</button>)}</div>
        {scope === "Date Range" && <div className="chain-date-range"><DatePickerButton label="From date" value={dateFrom} onChange={setDateFrom} /><DatePickerButton label="To date" value={dateTo} onChange={setDateTo} /></div>}
        {state === "idle" && <div className="chain-summary chain-state-card"><h3>Pre-Verification Summary</h3><div>{["Entries to Verify|1,056", "First Sequence|#1", "Last Sequence|#1056", "Anchors Involved|42", "Est. Duration|~2 min 10s"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Last successful verification: 2026-06-27 09:00:00 · Ref VER-2026062700</p></div>}
        <button className="security-primary" type="button" onClick={handleVerificationAction}>{state === "completed" ? "Verify Again" : "Start Verification"}</button>
      </section>
      {state === "in-progress" && <section className="panel verification-progress chain-state-card"><h2>Verification In Progress</h2><div><span>Checking sequence #{Math.max(1, entriesVerified)}</span><span>{progress}% · live</span></div><progress max={100} value={progress} /><p className="sr-only">Current verification progress {progress}%</p><div className="chain-progress-grid">{[`Entries Verified|${entriesVerified.toLocaleString()}`, `Signatures Verified|${signaturesVerified.toLocaleString()}`, `Hash Links|${hashLinks.toLocaleString()}`, `Anchors|${anchors}`].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div></section>}
      {state === "completed" && <section className="panel chain-success-card chain-state-card"><div><Check size={30} /><div><h2>Chain Integrity Confirmed</h2><p>All entries, signatures, hash links and anchors verified successfully.</p></div><button type="button"><Download size={18} /> Download Report</button></div><div className="chain-progress-grid">{["Entries Verified|1,056", "Signatures|1,056", "Anchors Verified|42", "Verification Ref|VER-MQW2EMZV"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Completed: 3:55 PM · No modifications were made to any audit records.</p></section>}
      <VerificationHistory />
    </div>
  );
}
export function ExportEvidencePage() {
  const [preview, setPreview] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [dateFrom, setDateFrom] = useState("2026-06-01");
  const [dateTo, setDateTo] = useState("2026-06-27");
  return (
    <div className="audit-narrow-page export-evidence-page">
      {!preview ? (
        <section className="panel export-scope-card">
          <h2><Download size={22} /> Export Scope</h2>
          <div className="export-form-grid">
            <DatePickerButton label="Date Range â€” From" value={dateFrom} onChange={setDateFrom} />
            <DatePickerButton label="Date Range â€” To" value={dateTo} onChange={setDateTo} />
            <label>Sequence â€” From<input defaultValue="800" /></label>
            <label>Sequence â€” To<input defaultValue="1056" /></label>
            <label>Event Category<input /></label>
            <label>Minimum Severity<input /></label>
            <label>Export Purpose *<input placeholder="e.g. Compliance audit Q2 2026" /></label>
            <label>Case / Reference Number<input placeholder="Optional" /></label>
          </div>
          <div className="export-includes">
            <strong>Export package includes:</strong>
            {["Audit entries", "Ed25519 signatures", "Export manifest", "Entry hashes", "Signing-key information", "Export hash", "Previous-hash links", "Anchor records", "Verification instructions"].map((item) => <span key={item}>{item}</span>)}
          </div>
          <button className="security-primary" type="button" onClick={() => setPreview(true)}><ArrowRight size={16} /> Preview Export</button>
        </section>
      ) : <ExportPreview onBack={() => setPreview(false)} onGenerate={() => setToast("EXP-2026062701 generated.")} />}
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

function AuditTablePanel({ title, rows, attention = false, logs = false, totalRows = rows.length }: { title: string; rows: AuditEvent[]; attention?: boolean; logs?: boolean; totalRows?: number }) {
  const [marked, setMarked] = useState(() => new Set(rows.filter((event) => event.review === "Reviewed").map((event) => event.id)));
  return (
    <section className="panel audit-table-panel">
      <div className="audit-section-head">
        <h2>{title}{attention && <span>3 unreviewed</span>}</h2>
        {!logs && <Link to="/audit/logs">View all <ArrowRight size={14} /></Link>}
      </div>
      <div className="audit-table-scroll">
        <table>
          <thead>
            <tr><th>Seq</th><th>Timestamp</th><th>Actor</th><th>Role</th><th>Event Type</th><th>Category</th><th>Target</th><th>Severity</th><th>Result</th><th>Chain</th><th>Review</th><th></th></tr>
          </thead>
          <tbody>
            {rows.map((event) => {
              const reviewed = marked.has(event.id);
              const [date, time] = event.timestamp.split(" ");
              const chainTone = event.chain === "Verified" ? "verified" : event.chain === "Failed" ? "failed" : "pending";
              return (
                <tr key={event.id}>
                  <td>#{event.sequence}</td>
                  <td><span className="audit-timestamp"><strong>{date}</strong><small>{time}</small></span></td>
                  <td className="audit-actor-id">{event.actor}</td>
                  <td>{event.role}</td>
                  <td>{event.eventType}</td>
                  <td>{event.category}</td>
                  <td>{event.target}</td>
                  <td><AuditSeverityBadge severity={event.severity} /></td>
                  <td className={event.result === "Failed" ? "danger-text" : "success-text"}>{event.result}</td>
                  <td><span className={`audit-chain-badge ${chainTone}`}>{event.chain}</span></td>
                  <td>{reviewed ? <span className="success-text">âœ“ Reviewed</span> : <button className="audit-mark-button" type="button" onClick={() => setMarked((current) => new Set(current).add(event.id))}>Mark</button>}</td>
                  <td><Link className="audit-row-link" to={`/audit/logs/${event.id}`} aria-label={`Open audit event ${event.sequence}`}><ExternalLink size={15} /></Link></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {logs && <div className="history-pagination"><span>{rows.length} shown Â· {totalRows} results</span><div><button><ChevronLeft size={16} /></button><button className="active">1</button><button>2</button><button><ChevronRight size={16} /></button></div></div>}
    </section>
  );
}

function AuditSeverityBadge({ severity }: { severity: SeverityLevel }) {
  const tone = severity === SeverityLevel.Critical ? "danger" : severity === SeverityLevel.High ? "warning" : severity === SeverityLevel.Medium ? "info" : "neutral";
  return <span className={`audit-severity ${tone}`}>â— {severity}</span>;
}

function VerificationHistory() {
  const rows = ["VER-2026062700|AUD-0001|Full chain|#1-1,056|09:00:00|1m 34s|Passed|-", "VER-2026062600|AUD-0001|New since last|#980-1,030|14:00:01|47s|Passed|-", "VER-2026062201|AUD-0001|Custom range|#800-900|11:15:00|42s|Passed|-", "VER-2026062001|AUD-0001|Full chain|#1-950|08:00:00|2m 11s|Passed|-", "VER-2026061801|AUD-0002|Custom range|#500-600|16:30:00|28s|Failed|#574"];
  return <section className="panel verification-history"><div className="audit-section-head"><h2>Verification History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Started By</th><th>Scope</th><th>Range</th><th>Start Time</th><th className="metric">Duration</th><th>Result</th><th className="metric">Failed Seq</th><th>Report</th></tr></thead><tbody>{rows.map((row) => { const c = row.split("|"); return <tr key={row}><td>{c[0]}</td><td>{c[1]}</td><td>{c[2]}</td><td>{c[3]}</td><td>{formatTableTime(c[4])}</td><td className="metric">{c[5]}</td><td className={c[6] === "Failed" ? "danger-text" : "success-text"}>{c[6]}</td><td className="metric">{c[7]}</td><td><button className="link-button">View</button></td></tr>; })}</tbody></table></section>;
}

function ExportPreview({ onBack, onGenerate }: { onBack: () => void; onGenerate: () => void }) {
  return <section className="panel export-preview-card"><h2>Export Preview</h2><div className="export-preview-metrics">{["Records|257", "Sequence Range|#800-1056", "Signatures|257", "Anchors|10", "File Size|46 KB"].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><dl><dt>Purpose</dt><dd>asdf</dd><dt>Case Ref</dt><dd>â€”</dd><dt>Date Range</dt><dd>2026-06-01 â†’ 2026-06-27</dd><dt>Category</dt><dd>All</dd><dt>Severity</dt><dd>All</dd></dl><p className="submit-notice warning"><ShieldAlert size={16} /> This export will itself be recorded as an audit event. Download links expire after 30 days.</p><div className="submit-actions"><button className="submit-secondary" onClick={onBack}>Back</button><button className="submit-primary" onClick={onGenerate}><Shield size={16} /> Generate Tamper-Evident Export</button></div></section>;
}

function DatePickerButton({ label, value, onChange }: { label: string; value: string; onChange: (value: string) => void }) {
  const inputRef = useRef<HTMLInputElement | null>(null);
  const displayValue = value ? new Date(`${value}T00:00:00`).toLocaleDateString("en-SG", { year: "numeric", month: "short", day: "numeric" }) : "Select date";

  function openPicker() {
    if (inputRef.current?.showPicker) inputRef.current.showPicker();
    else inputRef.current?.click();
  }

  return (
    <label className="export-date-field">
      {label}
      <button className="export-date-button" type="button" onClick={openPicker}>
        <CalendarDays size={16} />
        <input readOnly aria-label={label} value={displayValue} />
      </button>
      <input ref={inputRef} className="export-date-native" type="date" value={value} onChange={(event) => onChange(event.target.value)} tabIndex={-1} />
    </label>
  );
}

function formatTableTime(value: string) {
  const [hourValue, minuteValue] = value.split(":").map(Number);
  const period = hourValue >= 12 ? "PM" : "AM";
  const hour = hourValue % 12 || 12;
  return `${hour}:${String(minuteValue).padStart(2, "0")} ${period}`;
}

function ExportHistory() {
  const rows = ["EXP-2026062701|AUD-0001|Compliance audit Q2|Jun 1-Jun 27|257|08:45:00|2026-07-27|Ready", "EXP-2026062001|AUD-0001|Security review|May 1-Jun 20|461|14:00:00|2026-07-20|Ready", "EXP-2026061801|AUD-0002|Incident investigation|Jun 10-Jun 18|81|09:30:00|2026-07-18|Expired", "EXP-2026061001|AUD-0001|Monthly review|May 1-May 31|100|16:00:00|2026-07-10|Downloaded", "EXP-2026060501|AUD-0001|Test export|Jun 1-Jun 5|31|11:00:00|2026-07-05|Failed"];
  return <section className="panel export-history"><div className="audit-section-head"><h2>Export History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Requested By</th><th>Purpose</th><th>Date Range</th><th className="numeric">Records</th><th>Created</th><th>Expires</th><th>Status</th></tr></thead><tbody>{rows.map((row) => { const cells = row.split("|"); return <tr key={row}><td>{cells[0]}</td><td>{cells[1]}</td><td>{cells[2]}</td><td>{cells[3]}</td><td className="numeric">{cells[4]}</td><td>{formatTableTime(cells[5])}</td><td>{cells[6]}</td><td><span className={`export-status ${cells[7].toLowerCase()}`}>{cells[7]}</span></td></tr>; })}</tbody></table></section>;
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
