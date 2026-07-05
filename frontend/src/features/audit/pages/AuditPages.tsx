import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from "react";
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
import { StaggeredCards } from "../../../components/common/Motion";
import { auditService } from "../../../services/appServices";
import { SeverityLevel, type AuditEvent } from "../../../types/domain";

type AuditLogFilters = {
  from: string;
  to: string;
  severity: "" | SeverityLevel;
  eventType: string;
};

function formatCount(value: number | null | undefined) {
  return (value ?? 0).toLocaleString();
}

function formatMaybeDate(value: string | null | undefined) {
  if (!value) return "Not yet recorded";
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
}

function displaySequence(value?: number | null) {
  return value ? `#${value.toLocaleString()}` : "-";
}

export function AuditOverviewPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof auditService.getOverview>> | null>(null);
  useEffect(() => { void auditService.getOverview().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={8} />;
  const maxEventTypeCount = Math.max(1, ...data.eventTypeDistribution.map((item) => item.count));
  return (
    <div className="audit-overview-page">
      <StaggeredCards className="audit-metric-grid">
        <AuditMetric title="Total Audit Events" value={formatCount(data.total)} detail="Rows in audit.audit_log" icon={<Database />} chip="Database" />
        <AuditMetric title="Critical Security Events" value={formatCount(data.critical)} detail="Severity = CRITICAL" icon={<ShieldAlert />} chip="Needs Review" tone="danger" />
        <AuditMetric title="Audit Chain Status" value={data.chainStatus} detail={"Last verified: " + formatMaybeDate(data.lastVerifiedAt)} icon={<Shield />} chip={data.chainStatus} />
        <AuditMetric title="Latest Audit Anchor" value={data.latestAnchor ?? "None"} detail={data.latestAnchorDetail} icon={<Anchor />} chip={data.latestAnchor ? "Anchored" : "No Anchor"} tone="info" />
        <AuditMetric title="Failed Auth Events" value={formatCount(data.failedAuthEvents)} detail="LOGIN_FAILURE / ACCOUNT_LOCKOUT" icon={<LockKeyhole />} chip="Database" tone="warning" />
        <AuditMetric title="High-Risk Tx Approvals" value={formatCount(data.highRiskApprovals)} detail="High-risk transaction audit events" icon={<TrendingUp />} chip="Database" tone="pink" />
        <AuditMetric title="Export Activity" value={formatCount(data.exportActivity)} detail={String(data.failedExportActivity) + " failed exports"} icon={<Download />} chip="Database" tone="info" />
        <AuditMetric title="Auditor Access Activity" value={formatCount(data.auditorAccessActivity)} detail="AUDIT_LOG_VIEWED events" icon={<Eye />} chip="Database" />
      </StaggeredCards>
      <section className="panel audit-trend-card">
        <div className="audit-section-head"><div><h2>Security Event Trend</h2><p>Audit events by category over selected period</p></div><div className="audit-range-tabs"><button>24 Hours</button><button className="active">7 Days</button><button>30 Days</button></div></div>
        <div className="audit-area-chart" aria-hidden="true" />
        <p className="muted">Text summary: {data.total === 0 ? "No audit rows found in audit.audit_log yet." : formatCount(data.total) + " audit rows loaded from the audit database."}</p>
      </section>
      <div className="audit-two-grid">
        <section className="panel audit-distribution-card"><h2>Event Severity Distribution</h2><p>Click a severity to filter the audit log</p><div className="audit-donut-row"><div className="audit-donut"><strong>{formatCount(data.total)}</strong><span>total</span></div><AuditLegend items={data.severityDistribution} /></div></section>
        <section className="panel audit-type-card"><h2>Event Type Distribution</h2><p>Most frequent event categories</p>{data.eventTypeDistribution.length === 0 ? <p className="muted">No audit event types recorded yet.</p> : data.eventTypeDistribution.map((item, index) => <div className="audit-horizontal-bar" key={item.label}><span>{item.label}</span><i style={{ width: String(Math.max(4, item.count / maxEventTypeCount * 92)) + "%", "--bar-index": index } as CSSProperties} /></div>)}</section>
      </div>
      <section className="panel audit-integrity-strip"><div><h2><ShieldCheck size={22} /> Audit Integrity Status</h2><p><span>{data.chainStatus}</span> | Last verified: {formatMaybeDate(data.integrity.lastVerifiedAt)}</p></div><Link to="/audit/integrity">Verify Entire Chain</Link><div className="audit-integrity-metrics">{[
        ["Total Entries", formatCount(data.integrity.totalEntries)],
        ["First Sequence", displaySequence(data.integrity.firstSequence)],
        ["Latest Sequence", displaySequence(data.integrity.latestSequence)],
        ["Last Verified", displaySequence(data.integrity.lastVerifiedSequence)],
        ["Signing Key", data.integrity.signingKey ?? "-"],
        ["Hash Continuity", data.integrity.hashContinuity],
      ].map(([label, value]) => <div key={label}><span>{label}</span><strong>{value}</strong></div>)}</div></section>
      <AuditTablePanel title="Events Requiring Attention" rows={data.attentionEvents} attention />
      <AuditTablePanel title="Recent Audit Events" rows={data.events} />
      <div className="audit-two-grid"><AuditActivityPanel rows={data.events} /><AuditHealthPanel items={data.health} /></div>
    </div>
  );
}

export function AuditLogsPage() {
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [exportOpen, setExportOpen] = useState(false);
  const [filters, setFilters] = useState<AuditLogFilters>({ from: "", to: "", severity: "", eventType: "" });
  const [appliedFilters, setAppliedFilters] = useState<AuditLogFilters>(filters);
  const [search, setSearch] = useState("");
  const [appliedSearch, setAppliedSearch] = useState("");
  const [exportFormat, setExportFormat] = useState<"CSV" | "JSON">("CSV");
  const [exportScope, setExportScope] = useState<"Current Page" | "All Results">("Current Page");
  const [datePreset, setDatePreset] = useState("7d");
  const [rowsPerPage, setRowsPerPage] = useState(10);
  const [page, setPage] = useState(1);
  const [toast, setToast] = useState<string | null>(null);
  const [rows, setRows] = useState<AuditEvent[] | null>(null);
  const [totalRows, setTotalRows] = useState(0);

  useEffect(() => {
    const timeout = window.setTimeout(() => {
      setAppliedSearch(search.trim());
      setPage(1);
    }, 250);
    return () => window.clearTimeout(timeout);
  }, [search]);

  useEffect(() => {
    void auditService.getLogs({
      page,
      pageSize: rowsPerPage,
      search: appliedSearch,
      from: appliedFilters.from,
      to: appliedFilters.to,
      severity: appliedFilters.severity,
      eventType: appliedFilters.eventType,
    }).then((response) => {
      setRows(response.items);
      setTotalRows(response.total);
    });
  }, [page, rowsPerPage, appliedFilters, appliedSearch]);
  if (!rows) return <LoadingSkeleton rows={8} />;
  const eventTypes = Array.from(new Set(rows.map((event) => event.eventType)));
  const pageRows = rows;
  const totalPages = Math.max(1, Math.ceil(totalRows / rowsPerPage));

  function applyFilters() {
    setAppliedFilters(filters);
    setAppliedSearch(search.trim());
    setPage(1);
    setFiltersOpen(false);
    setToast("Audit filters applied.");
  }

  function clearFilters() {
    const cleared: AuditLogFilters = { from: "", to: "", severity: "", eventType: "" };
    setFilters(cleared);
    setAppliedFilters(cleared);
    setSearch("");
    setAppliedSearch("");
    setPage(1);
    setToast("Audit filters cleared.");
  }

  function downloadExport() {
    const exportRows = pageRows;
    const filename = `audit-logs-${exportScope === "Current Page" ? "page" : "all"}.${exportFormat.toLowerCase()}`;
    const body = exportFormat === "JSON"
      ? JSON.stringify(exportRows, null, 2)
      : [
          "sequence,timestamp,actor,role,eventType,category,target,severity,result,integrityStatus,review",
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
        <label className="wallet-search"><Search size={18} /><input aria-label="Search audit logs" placeholder="Search audit ID, actor, event type, severity..." value={search} onChange={(event) => setSearch(event.target.value)} onKeyDown={(event) => { if (event.key === "Enter") { setAppliedSearch(search.trim()); setPage(1); } }} /></label>
        <button className="history-filter-button" type="button" onClick={applyFilters}><Search size={18} /> Search</button>
        <button className="history-filter-button" type="button" onClick={() => setFiltersOpen(true)}><Filter size={18} /> Filters</button>
        <button className="history-filter-button export" type="button" onClick={() => setExportOpen(true)}><Download size={16} /> Export Results</button>
        <select className="audit-toolbar-select" aria-label="Date filter" value={datePreset} onChange={(event) => setDatePreset(event.target.value)}>
          <option value="24h">Last 24 hours</option>
          <option value="7d">Last 7 days</option>
          <option value="30d">Last 30 days</option>
          <option value="all">All dates</option>
        </select>
        <select className="audit-toolbar-select" aria-label="Rows per page" value={rowsPerPage} onChange={(event) => { setRowsPerPage(Number(event.target.value)); setPage(1); }}>
          <option value="10">10 rows</option>
          <option value="25">25 rows</option>
          <option value="50">50 rows</option>
        </select>
      </div>
      <p><strong>{totalRows}</strong> events matched</p>
      <AuditTablePanel title="Audit Log Results" rows={pageRows} totalRows={totalRows} logs page={page} totalPages={totalPages} onPageChange={setPage} />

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
  const [reviewing, setReviewing] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  useEffect(() => { void auditService.getLog(auditId ?? "").then(setEvent); }, [auditId]);
  if (!event) return <LoadingSkeleton rows={5} />;
  const auditEvent = event;

  function copyValue(label: string, value: string) {
    void navigator.clipboard?.writeText(value);
    setToast(`${label} copied.`);
  }

  async function markAsReviewed() {
    setReviewing(true);
    try {
      const updated = await auditService.markReviewed(auditEvent.id);
      setEvent(updated);
      setToast(`Audit #${auditEvent.sequence} marked as reviewed.`);
    } finally {
      setReviewing(false);
    }
  }

  const integrityStatus = auditEvent.chain;
  const reviewStatus = auditEvent.review === "Reviewed" || auditEvent.reviewStatus === "REVIEWED" ? "Reviewed" : "Unreviewed";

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
        <div className="audit-detail-actions">
          <button className="audit-review-button" type="button" disabled={reviewing || reviewStatus === "Reviewed"} onClick={() => void markAsReviewed()}>
            <Check size={17} /> {reviewStatus === "Reviewed" ? "Reviewed" : reviewing ? "Recording..." : "Mark as Reviewed"}
          </button>
        </div>
      </section>
      <p className="audit-review-helper">Reviewing this audit event records auditor review metadata only. It does not modify the original audit record.</p>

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
          <AuditDetailRow label="Integrity Status"><AuditPill tone={integrityStatus === "Verified" ? "success" : integrityStatus === "Failed" ? "danger" : "info"}><Check size={13} /> {integrityStatus}</AuditPill></AuditDetailRow>
          <AuditDetailRow label="Review Status"><AuditPill tone={reviewStatus === "Reviewed" ? "success" : "info"}><Check size={13} /> {reviewStatus}</AuditPill></AuditDetailRow>
          <AuditDetailRow label="Latest verification">{auditEvent.latestIntegrityVerificationResult ?? "Not yet recorded"}</AuditDetailRow>
          <AuditDetailRow label="Signing key">{auditEvent.signingKeyId ?? "-"}</AuditDetailRow>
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
  const [summary, setSummary] = useState<Awaited<ReturnType<typeof auditService.getIntegritySummary>> | null>(null);
  const [state, setState] = useState<"idle" | "in-progress" | "completed">("idle");
  const [result, setResult] = useState<Awaited<ReturnType<typeof auditService.runVerification>> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [progress, setProgress] = useState(0);
  const [scope, setScope] = useState("Entire Chain");
  const [firstSequence, setFirstSequence] = useState("");
  const [lastSequence, setLastSequence] = useState("");
  const [dateFrom, setDateFrom] = useState("2026-06-01");
  const [dateTo, setDateTo] = useState("2026-06-27");
  const [historyRefresh, setHistoryRefresh] = useState(0);
  const estimatedEntries = estimateEntriesForScope(scope, summary, firstSequence, lastSequence);
  const entriesVerified = Math.round(estimatedEntries * progress / 100);
  const signaturesVerified = entriesVerified;
  const hashLinks = Math.max(0, entriesVerified - 1);
  const anchors = Math.round((summary?.anchorCount ?? 0) * progress / 100);

  useEffect(() => {
    let cancelled = false;
    void auditService.getIntegritySummary().then((nextSummary) => {
      if (cancelled) return;
      setSummary(nextSummary);
      setFirstSequence(String(nextSummary.firstSequence ?? ""));
      setLastSequence(String(nextSummary.latestSequence ?? ""));
      setDateFrom(toDateInputValue(nextSummary.firstTimestamp) ?? "");
      setDateTo(toDateInputValue(nextSummary.latestTimestamp) ?? "");
    });
    return () => { cancelled = true; };
  }, []);

  useEffect(() => {
    if (state !== "in-progress") return undefined;
    const timer = window.setInterval(() => {
      setProgress((current) => Math.min(95, current + 3));
    }, 90);
    return () => window.clearInterval(timer);
  }, [state]);

  async function handleVerificationAction() {
    if (state === "completed") {
      setProgress(0);
      setResult(null);
      setError(null);
      setState("idle");
      return;
    }
    setProgress(0);
    setResult(null);
    setError(null);
    setState("in-progress");
    try {
      const verification = await auditService.runVerification(buildVerificationRequest(scope, firstSequence, lastSequence, dateFrom, dateTo));
      setProgress(100);
      setResult(verification);
      setState("completed");
      setHistoryRefresh((current) => current + 1);
      setSummary(await auditService.getIntegritySummary());
    } catch (caught) {
      setProgress(100);
      setError(caught instanceof Error ? caught.message : "Verification could not be completed.");
      setState("completed");
    }
  }

  async function downloadReport() {
    if (!result) return;
    const blob = await auditService.downloadVerificationReport(result.verificationId);
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = `${result.reference}.json`;
    link.click();
    URL.revokeObjectURL(url);
  }

  if (!summary) return <LoadingSkeleton rows={6} />;
  const hasData = summary.totalEntries > 0;
  const resultValid = result?.result === "VALID";

  return (
    <div className="audit-narrow-page chain-integrity-page">
      <section className="panel chain-scope-card">
        <h2><Shield size={22} /> Verification Scope</h2>
        <div className="chain-tabs compact">{["Entire Chain", "Custom Range"].map((tab) => <button className={scope === tab ? "active" : ""} type="button" key={tab} onClick={() => setScope(tab)}>{tab}</button>)}</div>
        {scope === "Custom Range" && <div className="chain-date-range"><label>First sequence<input inputMode="numeric" value={firstSequence} onChange={(event) => setFirstSequence(event.target.value)} /></label><label>Last sequence<input inputMode="numeric" value={lastSequence} onChange={(event) => setLastSequence(event.target.value)} /></label></div>}
        {scope === "Date Range" && <div className="chain-date-range"><DatePickerButton label="From date" value={dateFrom} onChange={setDateFrom} /><DatePickerButton label="To date" value={dateTo} onChange={setDateTo} /></div>}
        {state === "idle" && <div className="chain-summary chain-state-card"><h3>Pre-Verification Summary</h3><div>{[["Entries to Verify", formatCount(estimatedEntries)], ["First Sequence", displaySequence(scope === "Custom Range" ? parseSequence(firstSequence) : summary.firstSequence)], ["Last Sequence", displaySequence(scope === "Custom Range" ? parseSequence(lastSequence) : summary.latestSequence)], ["Anchors Involved", formatCount(summary.anchorCount)], ["Latest Event", formatMaybeDate(summary.latestTimestamp)]].map(([label, value]) => <span key={label}><small>{label}</small><strong>{value}</strong></span>)}</div><p>Audit period: {formatMaybeDate(summary.firstTimestamp)} to {formatMaybeDate(summary.latestTimestamp)}. Last verification: {summary.lastVerification ? `${summary.lastVerification.reference} | ${summary.lastVerification.result} | ${formatMaybeDate(summary.lastVerification.completedAt)}` : "No verification has been recorded yet."}</p></div>}
        <button className="security-primary" type="button" disabled={!hasData || state === "in-progress"} onClick={() => void handleVerificationAction()}>{state === "completed" ? "Verify Again" : hasData ? "Start Verification" : "No Audit Entries"}</button>
      </section>
      {state === "in-progress" && <section className="panel verification-progress chain-state-card"><h2>Verification In Progress</h2><div><span>Checking sequence #{Math.max(1, entriesVerified)}</span><span>{progress}% | live</span></div><progress max={100} value={progress} /><p className="sr-only">Current verification progress {progress}%</p><div className="chain-progress-grid">{[`Entries Verified|${entriesVerified.toLocaleString()}`, `Signatures Verified|${signaturesVerified.toLocaleString()}`, `Hash Links|${hashLinks.toLocaleString()}`, `Anchors|${anchors}`].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div></section>}
      {state === "completed" && <section className={`panel chain-success-card chain-state-card ${resultValid ? "" : "chain-failure-card"}`}><div>{resultValid ? <Check size={30} /> : <ShieldAlert size={30} />}<div><h2>{error ? "Verification Could Not Complete" : resultValid ? "Chain Integrity Confirmed" : "Integrity Issue Detected"}</h2><p>{error ?? result?.remarks ?? "Verification finished. Review the result metadata below."}</p></div>{result && <button type="button" onClick={() => void downloadReport()}><Download size={18} /> Download Report</button>}</div><div className="chain-progress-grid">{[["Result", error ? "ERROR" : result?.result ?? "-"], ["Checked Logs", formatCount(result?.checkedLogCount)], ["Failed Sequence", result?.failedSequenceNo ? `#${result.failedSequenceNo}` : "-"], ["Verification Ref", result?.reference ?? "-"]].map(([label, value]) => <span key={label}><small>{label}</small><strong>{value}</strong></span>)}</div><p>Completed: {formatMaybeDate(result?.completedAt)} | No modifications were made to any audit records.</p></section>}
      {!hasData && <section className="panel chain-summary chain-state-card"><h3>No audit entries available</h3><p>The audit database has no entries to verify yet.</p></section>}
      <VerificationHistory refreshKey={historyRefresh} />
    </div>
  );
}

function parseSequence(value: string) {
  const parsed = Number.parseInt(value, 10);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : null;
}

function toDateInputValue(value: string | null | undefined) {
  if (!value) return null;
  const parsed = new Date(value);
  if (Number.isNaN(parsed.getTime())) return null;
  return parsed.toISOString().slice(0, 10);
}

function estimateEntriesForScope(
  scope: string,
  summary: Awaited<ReturnType<typeof auditService.getIntegritySummary>> | null,
  firstSequence: string,
  lastSequence: string,
) {
  if (!summary) return 0;
  if (scope === "Custom Range") {
    const first = parseSequence(firstSequence);
    const last = parseSequence(lastSequence);
    return first && last && last >= first ? last - first + 1 : 0;
  }
  if (scope === "New Since Last" && summary.lastVerification?.lastSequenceNo && summary.latestSequence) {
    return Math.max(0, summary.latestSequence - summary.lastVerification.lastSequenceNo);
  }
  return summary.totalEntries;
}

function buildVerificationRequest(scope: string, firstSequence: string, lastSequence: string, dateFrom: string, dateTo: string) {
  if (scope === "New Since Last") return { scopeType: "NEW_SINCE_LAST" as const };
  if (scope === "Custom Range") {
    return {
      scopeType: "CUSTOM_RANGE" as const,
      firstSequenceNo: parseSequence(firstSequence),
      lastSequenceNo: parseSequence(lastSequence),
    };
  }
  if (scope === "Date Range") {
    return {
      scopeType: "DATE_RANGE" as const,
      from: dateFrom ? `${dateFrom}T00:00:00Z` : null,
      to: dateTo ? `${dateTo}T23:59:59Z` : null,
    };
  }
  return { scopeType: "ENTIRE_CHAIN" as const };
}

export function ExportEvidencePage() {
  const [preview, setPreview] = useState<Awaited<ReturnType<typeof auditService.previewExport>> | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const [dateFrom, setDateFrom] = useState("2026-06-01");
  const [dateTo, setDateTo] = useState("2026-06-27");
  const [category, setCategory] = useState("All");
  const [severity, setSeverity] = useState("");
  const [purpose, setPurpose] = useState("Compliance audit Q2 2026");
  const [caseRef, setCaseRef] = useState("");
  const [loadingPreview, setLoadingPreview] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [historyRefresh, setHistoryRefresh] = useState(0);
  const exportRequest = {
    purpose,
    caseRef: caseRef || null,
    from: dateFrom ? `${dateFrom}T00:00:00Z` : null,
    to: dateTo ? `${dateTo}T23:59:59Z` : null,
    category,
    severity: severity || null,
    format: "JSON",
  };

  async function loadPreview() {
    setLoadingPreview(true);
    try {
      setPreview(await auditService.previewExport(exportRequest));
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Unable to preview export.");
    } finally {
      setLoadingPreview(false);
    }
  }

  async function generateExport() {
    setGenerating(true);
    try {
      const generated = await auditService.generateExport(exportRequest);
      setToast(`${generated.reference} generated.`);
      setPreview(null);
      setHistoryRefresh((current) => current + 1);
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Unable to generate export.");
    } finally {
      setGenerating(false);
    }
  }

  return (
    <div className="audit-narrow-page export-evidence-page">
      {!preview ? (
        <section className="panel export-scope-card">
          <h2><Download size={22} /> Export Scope</h2>
          <div className="export-form-grid">
            <DatePickerButton label="Date Range - From" value={dateFrom} onChange={setDateFrom} />
            <DatePickerButton label="Date Range - To" value={dateTo} onChange={setDateTo} />
            <label>Event Category<select value={category} onChange={(event) => setCategory(event.target.value)}><option>All</option><option>Authentication</option><option>Wallet Management</option><option>Trusted Recipients</option><option>Transaction Risk</option><option>Audit Export</option><option>Chain Integrity</option><option>Audit Access</option><option>System</option></select></label>
            <label>Minimum Severity<select value={severity} onChange={(event) => setSeverity(event.target.value)}><option value="">All</option><option value="LOW">Low</option><option value="MEDIUM">Medium</option><option value="HIGH">High</option><option value="CRITICAL">Critical</option></select></label>
            <label>Export Purpose *<input value={purpose} onChange={(event) => setPurpose(event.target.value)} placeholder="e.g. Compliance audit Q2 2026" /></label>
            <label>Case / Reference Number<input value={caseRef} onChange={(event) => setCaseRef(event.target.value)} placeholder="Optional" /></label>
          </div>
          <div className="export-includes">
            <strong>Export package includes:</strong>
            {["Audit entries", "Ed25519 signatures", "Export manifest", "Entry hashes", "Signing-key information", "Export hash", "Previous-hash links", "Anchor records", "Verification instructions"].map((item) => <span key={item}>{item}</span>)}
          </div>
          <p className="submit-notice warning"><ShieldAlert size={16} /> This export will itself be recorded as an audit event.</p>
          <button className="security-primary" type="button" disabled={loadingPreview} onClick={() => void loadPreview()}><ArrowRight size={16} /> {loadingPreview ? "Loading Preview..." : "Preview Export"}</button>
        </section>
      ) : <ExportPreview preview={preview} onBack={() => setPreview(null)} onGenerate={() => void generateExport()} generating={generating} />}
      <ExportHistory refreshKey={historyRefresh} onToast={setToast} />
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

function AuditTablePanel({ title, rows, attention = false, logs = false, totalRows = rows.length, page = 1, totalPages = 1, onPageChange }: { title: string; rows: AuditEvent[]; attention?: boolean; logs?: boolean; totalRows?: number; page?: number; totalPages?: number; onPageChange?: (page: number) => void }) {
  const [marked, setMarked] = useState(() => new Set(rows.filter((event) => event.review === "Reviewed").map((event) => event.id)));
  useEffect(() => {
    setMarked(new Set(rows.filter((event) => event.review === "Reviewed").map((event) => event.id)));
  }, [rows]);
  async function markReviewed(eventId: string) {
    setMarked((current) => new Set(current).add(eventId));
    await auditService.markReviewed(eventId);
  }
  return (
    <section className="panel audit-table-panel">
      <div className="audit-section-head">
        <h2>{title}{attention && <span>{rows.length} unreviewed</span>}</h2>
        {!logs && <Link to="/audit/logs">View all <ArrowRight size={14} /></Link>}
      </div>
      <div className="audit-table-scroll">
        <table>
          <thead>
            <tr><th>Seq</th><th>Timestamp</th><th>Actor</th><th>Role</th><th>Event Type</th><th>Category</th><th>Target</th><th>Severity</th><th>Result</th><th>Integrity Status</th><th>Review</th><th></th></tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={12}>No audit logs match the current search or filters.</td></tr>}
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
                  <td>{reviewed ? <span className="success-text">Reviewed</span> : <button className="audit-mark-button" type="button" onClick={() => void markReviewed(event.id)}>Review</button>}</td>
                  <td><Link className="audit-row-link" to={`/audit/logs/${event.id}`} aria-label={`Open audit event ${event.sequence}`}><ExternalLink size={15} /></Link></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {logs && <div className="history-pagination"><span>{rows.length} shown | {totalRows} results</span><div><button type="button" disabled={page <= 1} onClick={() => onPageChange?.(page - 1)}><ChevronLeft size={16} /></button>{paginationPages(page, totalPages).map((pageNumber) => <button className={pageNumber === page ? "active" : ""} type="button" key={pageNumber} onClick={() => onPageChange?.(pageNumber)}>{pageNumber}</button>)}<button type="button" disabled={page >= totalPages} onClick={() => onPageChange?.(page + 1)}><ChevronRight size={16} /></button></div></div>}
    </section>
  );
}

function paginationPages(currentPage: number, totalPages: number) {
  const start = Math.max(1, Math.min(currentPage - 2, totalPages - 4));
  const end = Math.min(totalPages, start + 4);
  return Array.from({ length: end - start + 1 }, (_, index) => start + index);
}

function AuditSeverityBadge({ severity }: { severity: SeverityLevel }) {
  const tone = severity === SeverityLevel.Critical ? "danger" : severity === SeverityLevel.High ? "warning" : severity === SeverityLevel.Medium ? "info" : "neutral";
  return <span className={`audit-severity ${tone}`}>{severity}</span>;
}

function VerificationHistory({ refreshKey = 0 }: { refreshKey?: number }) {
  const [rows, setRows] = useState<Awaited<ReturnType<typeof auditService.getVerificationHistory>> | null>(null);
  useEffect(() => { void auditService.getVerificationHistory().then(setRows); }, [refreshKey]);
  if (!rows) return <LoadingSkeleton rows={4} />;
  return <section className="panel verification-history"><div className="audit-section-head"><h2>Verification History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Started By</th><th>Scope</th><th>Range</th><th>Start Time</th><th className="metric">Duration</th><th>Result</th><th className="metric">Failed Seq</th><th>Report</th></tr></thead><tbody>{rows.length === 0 ? <tr><td colSpan={9}>No verification records found in audit.audit_verification.</td></tr> : rows.map((row) => <tr key={row.reference}><td>{row.reference}</td><td>{row.startedBy}</td><td>{row.scope}</td><td>{row.range}</td><td>{formatMaybeDate(row.startTime)}</td><td className="metric">{row.duration}</td><td className={isVerificationSuccess(row.result) ? "success-text" : "danger-text"}>{row.result}</td><td className="metric">{row.failedSequence}</td><td><button className="link-button" type="button" onClick={() => void downloadHistoryReport(row.verificationId, row.reference)}>Download</button></td></tr>)}</tbody></table></section>;
}

function isVerificationSuccess(result: string) {
  return result === "Passed" || result === "Successful" || result === "VALID";
}

async function downloadHistoryReport(verificationId: string, reference: string) {
  const blob = await auditService.downloadVerificationReport(verificationId);
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = `${reference}.json`;
  link.click();
  URL.revokeObjectURL(url);
}

function ExportPreview({ preview, onBack, onGenerate, generating }: { preview: Awaited<ReturnType<typeof auditService.previewExport>>; onBack: () => void; onGenerate: () => void; generating: boolean }) {
  const range = preview.firstSequenceNo && preview.lastSequenceNo ? `#${preview.firstSequenceNo}-#${preview.lastSequenceNo}` : "No records";
  const filters = preview.selectedFilters;
  return <section className="panel export-preview-card"><h2>Export Preview</h2><div className="export-preview-metrics">{[["Records", formatCount(preview.recordCount)], ["Sequence Range", range], ["Signatures", formatCount(preview.signatureCount)], ["Anchors", formatCount(preview.anchorCount)], ["File Size", preview.estimatedFileSize]].map(([label, value]) => <span key={label}><small>{label}</small><strong>{value}</strong></span>)}</div><dl><dt>Purpose</dt><dd>{filters.purpose}</dd><dt>Case Ref</dt><dd>{filters.caseRef ?? "-"}</dd><dt>Date Range</dt><dd>{formatMaybeDate(filters.from)} to {formatMaybeDate(filters.to)}</dd><dt>Category</dt><dd>{filters.category}</dd><dt>Severity</dt><dd>{filters.severity}</dd></dl><p className="submit-notice warning"><ShieldAlert size={16} /> This export will itself be recorded as an audit event. Download links expire after 30 days.</p><div className="submit-actions"><button className="submit-secondary" type="button" onClick={onBack}>Back</button><button className="submit-primary" type="button" disabled={generating || preview.recordCount === 0} onClick={onGenerate}><Shield size={16} /> {generating ? "Generating..." : "Generate Tamper-Evident Export"}</button></div></section>;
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

function ExportHistory({ refreshKey = 0, onToast }: { refreshKey?: number; onToast?: (message: string) => void }) {
  const [rows, setRows] = useState<Awaited<ReturnType<typeof auditService.getExports>> | null>(null);
  useEffect(() => { void auditService.getExports().then(setRows); }, [refreshKey]);
  if (!rows) return <LoadingSkeleton rows={4} />;
  async function download(row: Awaited<ReturnType<typeof auditService.getExports>>[number]) {
    try {
      const blob = await auditService.downloadExport(row.exportId);
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = `${row.reference}.json`;
      link.click();
      URL.revokeObjectURL(url);
      onToast?.(`${row.reference} downloaded.`);
    } catch (error) {
      onToast?.(error instanceof Error ? error.message : "Unable to download export.");
    }
  }
  return <section className="panel export-history"><div className="audit-section-head"><h2>Export History</h2><ChevronDown size={18} /></div><table><thead><tr><th>Reference</th><th>Requested By</th><th>Purpose</th><th>Date Range</th><th className="numeric">Records</th><th className="numeric">Signatures</th><th className="numeric">Anchors</th><th>Created</th><th>Expires</th><th>Status</th><th>Action</th></tr></thead><tbody>{rows.length === 0 ? <tr><td colSpan={11}>No export records found in audit.audit_exports.</td></tr> : rows.map((row) => <tr key={row.reference}><td>{row.reference}</td><td>{row.requestedBy}</td><td>{row.purpose}<small>{row.caseRef ?? ""}</small></td><td>{row.dateRange}</td><td className="numeric">{row.records}</td><td className="numeric">{row.signatureCount}</td><td className="numeric">{row.anchorCount}</td><td>{formatMaybeDate(row.created)}</td><td>{formatMaybeDate(row.expires)}</td><td><span className={`export-status ${row.status.toLowerCase()}`}>{row.status}</span>{row.failureReason && <small>{row.failureReason}</small>}</td><td>{row.status === "READY" ? <button className="link-button" type="button" onClick={() => void download(row)}>Download</button> : <span className="muted">Unavailable</span>}</td></tr>)}</tbody></table></section>;
}

function AuditLegend({ items }: { items: { label: string; count: number }[] }) {
  return <div className="audit-legend">{items.length === 0 ? <span><i />No severity rows<b>0</b><em /></span> : items.map((item) => <span key={item.label}><i />{item.label}<b>{formatCount(item.count)}</b><em /></span>)}</div>;
}

function AuditActivityPanel({ rows }: { rows: AuditEvent[] }) {
  return <section className="panel audit-side-list"><h2>Recent Auditor Activity</h2>{rows.length === 0 ? <p className="muted">No recent audit activity in the database.</p> : rows.slice(0, 5).map((event) => <article key={event.id}><Eye size={16} /><div><strong>{event.eventType}</strong><p>Seq {event.sequence} | {event.category}</p></div><span>{event.timestamp.split(" ")[1] ?? ""}<b>{event.result}</b></span></article>)}</section>;
}

function AuditHealthPanel({ items }: { items: { label: string; value: string }[] }) {
  return <section className="panel audit-health"><h2>System & Service Health <span>Read-only</span></h2>{items.map((item) => <div key={item.label}><span>{item.label}</span><b className={item.value.includes("No") ? "warning-text" : item.value === "Operational" ? "success-text" : ""}>{item.value}</b></div>)}</section>;
}

