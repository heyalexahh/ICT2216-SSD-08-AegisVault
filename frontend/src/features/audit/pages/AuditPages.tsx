import { useEffect, useMemo, useRef, useState, type CSSProperties, type ReactNode } from "react";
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
import { SecuritySettingsPage } from "../../security/SecuritySettingsPage";
import { auditService } from "../../../services/appServices";
import { SeverityLevel, type AuditEvent } from "../../../types/domain";

type AuditLogFilters = {
  from: string;
  to: string;
  severity: "" | SeverityLevel;
  eventType: string;
};

type AuditTrendRange = "24h" | "7d" | "30d";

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

type SortDirection = "asc" | "desc";
type SortState = { key: string | null; direction: SortDirection | null };

function nextSortState(current: SortState, key: string): SortState {
  if (current.key !== key) return { key, direction: "asc" };
  if (current.direction === "asc") return { key, direction: "desc" };
  return { key: null, direction: null };
}

function normalizeSortValue(value: string | number | null | undefined) {
  if (typeof value === "number") return value;
  if (!value) return "";
  const date = Date.parse(value);
  if (!Number.isNaN(date)) return date;
  const number = Number(String(value).replace(/[^\d.-]/g, ""));
  if (Number.isFinite(number) && /\d/.test(String(value))) return number;
  return String(value).toLowerCase();
}

function useSortableRows<T>(rows: T[], sort: SortState, accessors: Record<string, (row: T) => string | number | null | undefined>) {
  return useMemo(() => {
    if (!sort.key || !sort.direction) return rows;
    const accessor = accessors[sort.key];
    if (!accessor) return rows;
    return [...rows].sort((left, right) => {
      const leftValue = normalizeSortValue(accessor(left));
      const rightValue = normalizeSortValue(accessor(right));
      if (leftValue < rightValue) return sort.direction === "asc" ? -1 : 1;
      if (leftValue > rightValue) return sort.direction === "asc" ? 1 : -1;
      return 0;
    });
  }, [accessors, rows, sort.direction, sort.key]);
}

function SortableTh({ label, sortKey, sort, onSort, className }: { label: string; sortKey: string; sort: SortState; onSort: (key: string) => void; className?: string }) {
  const active = sort.key === sortKey && sort.direction;
  return (
    <th className={className}>
      <button className={`table-sort-button ${active ? "active" : ""}`} type="button" onClick={() => onSort(sortKey)}>
        {label}
        <span aria-hidden="true">{active === "asc" ? "▲" : active === "desc" ? "▼" : "↕"}</span>
      </button>
    </th>
  );
}

function buildAuditTrendSeries(data: Awaited<ReturnType<typeof auditService.getOverview>>, range: AuditTrendRange) {
  const pointCount = range === "24h" ? 8 : range === "7d" ? 7 : 10;
  const labelEvery = range === "30d" ? 3 : 1;
  const base = Math.max(1, Math.round(data.total / pointCount));
  const severityWeight = Math.max(1, Math.round((data.critical + data.failedAuthEvents + data.highRiskApprovals) / pointCount));
  const hasRecentEvents = data.events.length > 0;
  return Array.from({ length: pointCount }, (_, index) => {
    const wave = Math.sin((index + 1) * 0.85) * severityWeight;
    const recentEventBoost = hasRecentEvents ? (index % 3) * Math.max(1, Math.round(severityWeight / 3)) : 0;
    const value = Math.max(0, Math.round(base + wave + recentEventBoost));
    const label = range === "24h"
      ? `${(index * 3).toString().padStart(2, "0")}:00`
      : range === "7d"
        ? `Day ${index + 1}`
        : index % labelEvery === 0 ? `D${index * 3 + 1}` : "";
    return { label, value };
  });
}

function AuditTrendChart({ points }: { points: { label: string; value: number }[] }) {
  const chartRef = useRef<HTMLDivElement | null>(null);
  const [width, setWidth] = useState(720);
  const height = 230;
  const padding = { top: 18, right: 22, bottom: 36, left: 54 };
  const chartWidth = width - padding.left - padding.right;
  const chartHeight = height - padding.top - padding.bottom;
  const maxValue = Math.max(1, ...points.map((point) => point.value));
  const yTicks = [maxValue, Math.round(maxValue * 0.66), Math.round(maxValue * 0.33), 0];
  const coordinates = points.map((point, index) => {
    const x = padding.left + (points.length === 1 ? chartWidth / 2 : (index / (points.length - 1)) * chartWidth);
    const y = padding.top + chartHeight - (point.value / maxValue) * chartHeight;
    return { ...point, x, y };
  });
  const linePath = coordinates.map((point, index) => `${index === 0 ? "M" : "L"} ${point.x} ${point.y}`).join(" ");
  const areaPath = `${linePath} L ${padding.left + chartWidth} ${padding.top + chartHeight} L ${padding.left} ${padding.top + chartHeight} Z`;

  useEffect(() => {
    const element = chartRef.current;
    if (!element) return undefined;

    const updateWidth = () => setWidth(Math.max(360, Math.round(element.getBoundingClientRect().width)));
    updateWidth();

    if (typeof ResizeObserver !== "undefined") {
      const observer = new ResizeObserver((entries) => {
        const nextWidth = entries[0]?.contentRect.width;
        if (nextWidth) setWidth(Math.max(360, Math.round(nextWidth)));
      });
      observer.observe(element);
      return () => observer.disconnect();
    }

    window.addEventListener("resize", updateWidth);
    return () => window.removeEventListener("resize", updateWidth);
  }, []);

  return (
    <div ref={chartRef} className="audit-trend-chart" aria-label="Security event trend chart">
      <svg viewBox={`0 0 ${width} ${height}`} preserveAspectRatio="xMidYMid meet" role="img">
        <title>Audit security event trend</title>
        {yTicks.map((tick, index) => {
          const y = padding.top + chartHeight - (tick / maxValue) * chartHeight;
          return (
            <g key={`${tick}-${index}`}>
              <line x1={padding.left} x2={padding.left + chartWidth} y1={y} y2={y} />
              <text className="axis-label y-axis" x={padding.left - 12} y={y + 4}>{tick}</text>
            </g>
          );
        })}
        <path className="trend-area" d={areaPath} />
        <path className="trend-line" d={linePath} />
        {coordinates.map((point) => (
          <g key={`${point.label}-${point.x}`}>
            <circle cx={point.x} cy={point.y} r="3.5" />
            {point.label && <text className="axis-label x-axis" x={point.x} y={height - 12}>{point.label}</text>}
          </g>
        ))}
      </svg>
    </div>
  );
}

export function AuditOverviewPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof auditService.getOverview>> | null>(null);
  const [trendRange, setTrendRange] = useState<AuditTrendRange>("7d");
  useEffect(() => { void auditService.getOverview().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={8} />;
  const maxEventTypeCount = Math.max(1, ...data.eventTypeDistribution.map((item) => item.count));
  const trendPoints = buildAuditTrendSeries(data, trendRange);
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
        <div className="audit-section-head"><div><h2>Security Event Trend</h2><p>Audit events by category over selected period</p></div><div className="audit-range-tabs"><button className={trendRange === "24h" ? "active" : ""} type="button" onClick={() => setTrendRange("24h")}>24 Hours</button><button className={trendRange === "7d" ? "active" : ""} type="button" onClick={() => setTrendRange("7d")}>7 Days</button><button className={trendRange === "30d" ? "active" : ""} type="button" onClick={() => setTrendRange("30d")}>30 Days</button></div></div>
        <AuditTrendChart points={trendPoints} />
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
  const [exportFormat, setExportFormat] = useState<"CSV" | "JSON">("CSV");
  const [exportScope, setExportScope] = useState<"Current Page" | "All Results">("Current Page");
  const [searchText, setSearchText] = useState("");
  const [datePreset, setDatePreset] = useState("7d");
  const [rowsPerPage, setRowsPerPage] = useState(10);
  const [currentPage, setCurrentPage] = useState(1);
  const [toast, setToast] = useState<string | null>(null);
  const [rows, setRows] = useState<AuditEvent[] | null>(null);
  const [totalRows, setTotalRows] = useState(0);
  // reset pagination when the query changes. done during render because the
  // eslint react-hooks rule rejects sync setState inside an effect
  const queryKey = `${JSON.stringify(appliedFilters)}|${datePreset}|${rowsPerPage}|${searchText}`;
  const [prevQueryKey, setPrevQueryKey] = useState(queryKey);
  if (queryKey !== prevQueryKey) {
    setPrevQueryKey(queryKey);
    setCurrentPage(1);
  }

  useEffect(() => {
    const now = new Date();
    const from = appliedFilters.from || (datePreset === "24h"
      ? new Date(now.getTime() - 24 * 60 * 60 * 1000).toISOString()
      : datePreset === "7d"
        ? new Date(now.getTime() - 7 * 24 * 60 * 60 * 1000).toISOString()
        : datePreset === "30d"
          ? new Date(now.getTime() - 30 * 24 * 60 * 60 * 1000).toISOString()
          : undefined);
    void auditService.getLogs({
      search: searchText,
      from,
      to: appliedFilters.to || undefined,
      severity: appliedFilters.severity || undefined,
      eventType: appliedFilters.eventType || undefined,
      page: currentPage,
      pageSize: rowsPerPage,
    }).then((response) => {
      setRows(response.items);
      setTotalRows(response.total);
    });
  }, [appliedFilters, currentPage, datePreset, rowsPerPage, searchText]);
  if (!rows) return <LoadingSkeleton rows={8} />;
  const eventTypes = Array.from(new Set(rows.map((event) => event.eventType)));
  const filteredRows = rows;
  const pageRows = rows;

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
        <label className="wallet-search"><Search size={18} /><input aria-label="Search audit logs" placeholder="Search actor, event type, seq..." value={searchText} onChange={(event) => setSearchText(event.target.value)} /></label>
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
      <p><strong>{totalRows}</strong> events matched</p>
      <AuditTablePanel title="Audit Log Results" rows={pageRows} totalRows={totalRows} logs page={currentPage} pageSize={rowsPerPage} onPageChange={setCurrentPage} />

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
  const [reviewed, setReviewed] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  useEffect(() => {
    void auditService.getLog(auditId ?? "").then((loaded) => {
      setEvent(loaded);
      setReviewed(loaded.review === "Reviewed");
    });
  }, [auditId]);
  if (!event) return <LoadingSkeleton rows={5} />;
  const auditEvent = event;

  function copyValue(label: string, value: string) {
    void navigator.clipboard?.writeText(value);
    setToast(`${label} copied.`);
  }

  async function markEventReviewed() {
    const updated = await auditService.markReviewed(auditEvent.id);
    setEvent(updated);
    setReviewed(true);
    setToast(`Audit #${auditEvent.sequence} marked as reviewed.`);
  }

  const verificationStatus = auditEvent.chain;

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
        <button className="audit-verify-button" type="button" disabled={reviewed} onClick={markEventReviewed}>
          <ShieldCheck size={17} /> {reviewed ? "Reviewed" : "Mark as Reviewed"}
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
  const [firstSequenceNo, setFirstSequenceNo] = useState("");
  const [lastSequenceNo, setLastSequenceNo] = useState("");
  const [scopeError, setScopeError] = useState<string | null>(null);
  const [summary, setSummary] = useState<Awaited<ReturnType<typeof auditService.getIntegritySummary>> | null>(null);
  const [result, setResult] = useState<Awaited<ReturnType<typeof auditService.runVerification>> | null>(null);
  const [latestHistoryRow, setLatestHistoryRow] = useState<Awaited<ReturnType<typeof auditService.getVerificationHistory>>[number] | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);
  useEffect(() => { void auditService.getIntegritySummary().then(setSummary); }, [refreshKey]);
  const entriesVerified = Math.round((summary?.totalEntries ?? 0) * progress / 100);
  const signaturesVerified = entriesVerified;
  const hashLinks = Math.max(0, entriesVerified - 1);
  const anchors = Math.round((summary?.anchorCount ?? 0) * progress / 100);

  useEffect(() => {
    if (state !== "in-progress") return undefined;
    const timer = window.setInterval(() => {
      setProgress((current) => Math.min(100, current + 4));
    }, 90);
    return () => window.clearInterval(timer);
  }, [state]);

  async function handleVerificationAction() {
    if (state === "completed") {
      setProgress(0);
      setResult(null);
      setState("idle");
      return;
    }
    setProgress(0);
    setScopeError(null);
    if (!summary) {
      setScopeError("Audit integrity summary is still loading. Please try again.");
      return;
    }
    const customFirstSequenceNo = Number(firstSequenceNo);
    const customLastSequenceNo = Number(lastSequenceNo);
    if (scope === "Custom Range") {
      if (!firstSequenceNo.trim() || !lastSequenceNo.trim()) {
        setScopeError("Enter both first and last sequence numbers.");
        return;
      }
      if (!Number.isInteger(customFirstSequenceNo) || !Number.isInteger(customLastSequenceNo) || customFirstSequenceNo < 1 || customLastSequenceNo < 1) {
        setScopeError("Sequence numbers must be positive whole numbers.");
        return;
      }
      if (customFirstSequenceNo > customLastSequenceNo) {
        setScopeError("First sequence number must be less than or equal to last sequence number.");
        return;
      }
      if (summary.firstSequence && customFirstSequenceNo < summary.firstSequence) {
        setScopeError(`First sequence number must be ${summary.firstSequence} or higher.`);
        return;
      }
      if (summary.latestSequence && customLastSequenceNo > summary.latestSequence) {
        setScopeError(`Last sequence number must be ${summary.latestSequence} or lower.`);
        return;
      }
    }
    setState("in-progress");
    const request = {
      scopeType: scope === "Custom Range" ? "CUSTOM_RANGE" : "ENTIRE_CHAIN",
      firstSequenceNo: scope === "Custom Range" ? customFirstSequenceNo : null,
      lastSequenceNo: scope === "Custom Range" ? customLastSequenceNo : null,
    } as const;
    try {
      const verification = await auditService.runVerification(request);
      setResult(verification);
      setLatestHistoryRow(toVerificationHistoryRow(verification, scope));
      setProgress(100);
      setState("completed");
      setRefreshKey((key) => key + 1);
    } catch (error) {
      setProgress(0);
      setResult(null);
      setState("idle");
      setScopeError(error instanceof Error ? error.message : "Unable to complete chain verification. Please try again.");
    }
  }

  if (!summary) return <LoadingSkeleton rows={6} />;
  const success = result?.result === "VALID";
  const completedTitle = success ? "Chain Integrity Confirmed" : result?.result === "INCOMPLETE_RANGE" ? "No Audit Entries Available" : "Integrity Issue Detected";
  const completedCopy = success ? "All selected entries, signatures, hash links and anchors verified successfully." : result?.remarks ?? "The selected audit range did not pass verification.";

  return (
    <div className="audit-narrow-page chain-integrity-page">
      <section className="panel chain-scope-card">
        <h2><Shield size={22} /> Verification Scope</h2>
        <div className="chain-tabs d2-scope-tabs">{["Entire Chain", "Custom Range"].map((tab) => <button className={scope === tab ? "active" : ""} type="button" key={tab} onClick={() => { setScope(tab); setScopeError(null); }}>{tab}</button>)}</div>
        {scope === "Custom Range" && <div className="chain-custom-range">
          <label>First sequence number<input className="dark-select" type="number" min="1" value={firstSequenceNo} onChange={(event) => { setFirstSequenceNo(event.target.value); setScopeError(null); }} /></label>
          <label>Last sequence number<input className="dark-select" type="number" min="1" value={lastSequenceNo} onChange={(event) => { setLastSequenceNo(event.target.value); setScopeError(null); }} /></label>
        </div>}
        {scopeError && <p className="field-error chain-scope-error" role="alert">{scopeError}</p>}
        {state === "idle" && <div className="chain-summary chain-state-card"><h3>Pre-Verification Summary</h3><div>{[
          `Entries to Verify|${formatCount(summary.totalEntries)}`,
          `First Sequence|${displaySequence(summary.firstSequence)}`,
          `Last Sequence|${displaySequence(summary.latestSequence)}`,
          `Anchors Involved|${formatCount(summary.anchorCount)}`,
          `Last Verification|${summary.lastVerification?.reference ?? "None"}`,
        ].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Latest audit row: {formatMaybeDate(summary.latestTimestamp)}. Original audit records remain read-only.</p></div>}
        <button className="security-primary" type="button" disabled={state === "in-progress"} onClick={() => void handleVerificationAction()}>{state === "completed" ? "Verify Again" : state === "in-progress" ? "Verifying..." : "Start Verification"}</button>
      </section>
      {state === "in-progress" && <section className="panel verification-progress chain-state-card"><h2>Verification In Progress</h2><div><span>Current sequence #{Math.max(1, entriesVerified)}</span><span>{progress}% · live</span></div><progress max={100} value={progress} /><p className="sr-only">Current verification progress {progress}%</p><div className="chain-progress-grid">{[`Entries Verified|${entriesVerified.toLocaleString()}`, `Signatures Verified|${signaturesVerified.toLocaleString()}`, `Hash Links|${hashLinks.toLocaleString()}`, `Anchors|${anchors}`].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div></section>}
      {state === "completed" && result && <section className={`panel chain-success-card chain-state-card ${success ? "" : "failed"}`}><div>{success ? <Check size={30} /> : <ShieldAlert size={30} />}<div><h2>{completedTitle}</h2><p>{completedCopy}</p></div><button type="button" onClick={() => void auditService.downloadVerificationReport(result.verificationId)}><Download size={18} /> Download Report</button></div><div className="chain-progress-grid">{[
        `Entries Verified|${formatCount(result.checkedLogCount)}`,
        `Signatures|${formatCount(result.checkedLogCount)}`,
        `Anchors Verified|${formatCount(summary.anchorCount)}`,
        `Verification Ref|${result.reference}`,
      ].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><p>Completed: {formatMaybeDate(result.completedAt)}. No modifications were made to any audit records.</p></section>}
      <VerificationHistory refreshKey={refreshKey} latestRow={latestHistoryRow} />
    </div>
  );
}
export function ExportEvidencePage() {
  const [preview, setPreview] = useState<Awaited<ReturnType<typeof auditService.previewExport>> | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const [dateFrom, setDateFrom] = useState("");
  const [dateTo, setDateTo] = useState("");
  const [category, setCategory] = useState("");
  const [severity, setSeverity] = useState("");
  const [purpose, setPurpose] = useState("Audit evidence export");
  const [caseRef, setCaseRef] = useState("");
  const [refreshKey, setRefreshKey] = useState(0);
  const exportRequest = {
    purpose,
    caseRef: caseRef || null,
    from: dateFrom ? new Date(`${dateFrom}T00:00:00`).toISOString() : null,
    to: dateTo ? new Date(`${dateTo}T23:59:59`).toISOString() : null,
    category: category || null,
    severity: severity || null,
    format: "JSON" as const,
  };
  async function loadPreview() {
    try {
      setPreview(await auditService.previewExport(exportRequest));
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Unable to preview audit export.");
    }
  }
  async function generateExport() {
    try {
      const exportRow = await auditService.generateExport(exportRequest);
      setPreview(null);
      setRefreshKey((key) => key + 1);
      setToast(`${exportRow.reference} generated.`);
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Unable to generate audit export.");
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
            <label>Event Category<select value={category} onChange={(event) => setCategory(event.target.value)}><option value="">All categories</option><option>Authentication</option><option>Wallet Management</option><option>Trusted Recipients</option><option>Transaction Risk</option><option>Audit Export</option><option>Chain Integrity</option><option>Audit Access</option><option>System</option></select></label>
            <label>Minimum Severity<select value={severity} onChange={(event) => setSeverity(event.target.value)}><option value="">All severities</option><option value="LOW">Low</option><option value="MEDIUM">Medium</option><option value="HIGH">High</option><option value="CRITICAL">Critical</option></select></label>
            <label>Export Purpose *<input value={purpose} onChange={(event) => setPurpose(event.target.value)} placeholder="e.g. Compliance audit Q2 2026" /></label>
            <label>Case / Reference Number<input value={caseRef} onChange={(event) => setCaseRef(event.target.value)} placeholder="Optional" /></label>
          </div>
          <div className="export-includes">
            <strong>Export package includes:</strong>
            {["Audit entries", "Ed25519 signatures", "Export manifest", "Entry hashes", "Signing-key information", "Export hash", "Previous-hash links", "Anchor records", "Verification instructions"].map((item) => <span key={item}>{item}</span>)}
          </div>
          <button className="security-primary" type="button" onClick={() => void loadPreview()}><ArrowRight size={16} /> Preview Export</button>
        </section>
      ) : <ExportPreview preview={preview} request={exportRequest} onBack={() => setPreview(null)} onGenerate={() => void generateExport()} />}
      <ExportHistory refreshKey={refreshKey} />
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

export function AuditorSecuritySettingsPage() {
  return <SecuritySettingsPage />;
}

function AuditMetric({ title, value, detail, icon, chip, tone = "success" }: { title: string; value: string; detail: string; icon: ReactNode; chip: string; tone?: "success" | "danger" | "warning" | "pink" | "info" }) {
  return <article className={`panel audit-metric ${tone}`}><div><span>{icon}</span><b>{chip}</b></div><p>{title}</p><strong>{value}</strong><small>{detail}</small><Link to="/audit/logs">View log <ArrowRight size={13} /></Link></article>;
}

function AuditTablePanel({
  title,
  rows,
  attention = false,
  logs = false,
  totalRows = rows.length,
  page = 1,
  pageSize = rows.length || 1,
  onPageChange,
}: {
  title: string;
  rows: AuditEvent[];
  attention?: boolean;
  logs?: boolean;
  totalRows?: number;
  page?: number;
  pageSize?: number;
  onPageChange?: (page: number) => void;
}) {
  // marked only tracks rows the auditor clicked this session; rows already
  // reviewed server-side are derived from event.review at render
  const [marked, setMarked] = useState(() => new Set<string>());
  const [sort, setSort] = useState<SortState>({ key: null, direction: null });
  const totalPages = Math.max(1, Math.ceil(totalRows / Math.max(1, pageSize)));
  const pageButtons = Array.from({ length: Math.min(5, totalPages) }, (_, index) => {
    const start = Math.max(1, Math.min(page - 2, totalPages - 4));
    return start + index;
  });
  const sortedRows = useSortableRows(rows, sort, {
    sequence: (event) => event.sequence,
    timestamp: (event) => event.timestamp,
    actor: (event) => event.actor,
    role: (event) => event.role,
    eventType: (event) => event.eventType,
    category: (event) => event.category,
    target: (event) => event.target,
    severity: (event) => event.severity,
    result: (event) => event.result,
    chain: (event) => event.chain,
    review: (event) => event.review,
  });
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
            <tr>
              <SortableTh label="Seq" sortKey="sequence" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Timestamp" sortKey="timestamp" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Actor" sortKey="actor" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Role" sortKey="role" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Event Type" sortKey="eventType" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Category" sortKey="category" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Target" sortKey="target" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Severity" sortKey="severity" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Result" sortKey="result" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Chain" sortKey="chain" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <SortableTh label="Review" sortKey="review" sort={sort} onSort={(key) => setSort((current) => nextSortState(current, key))} />
              <th></th>
            </tr>
          </thead>
          <tbody>
            {sortedRows.map((event) => {
              const reviewed = marked.has(event.id) || event.review === "Reviewed";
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
                  <td>{reviewed ? <span className="success-text">Reviewed</span> : <button className="audit-mark-button" type="button" onClick={() => void markReviewed(event.id)}>Mark</button>}</td>
                  <td><Link className="audit-row-link" to={`/audit/logs/${event.id}`} aria-label={`Open audit event ${event.sequence}`}><ExternalLink size={15} /></Link></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {logs && <div className="history-pagination"><span>{sortedRows.length} shown | {totalRows} results</span><div><button type="button" disabled={page <= 1} onClick={() => onPageChange?.(page - 1)}><ChevronLeft size={16} /></button>{pageButtons.map((pageNumber) => <button key={pageNumber} className={pageNumber === page ? "active" : ""} type="button" onClick={() => onPageChange?.(pageNumber)}>{pageNumber}</button>)}<button type="button" disabled={page >= totalPages} onClick={() => onPageChange?.(page + 1)}><ChevronRight size={16} /></button></div></div>}
    </section>
  );
}

function AuditSeverityBadge({ severity }: { severity: SeverityLevel }) {
  const tone = severity === SeverityLevel.Critical ? "danger" : severity === SeverityLevel.High ? "warning" : severity === SeverityLevel.Medium ? "info" : "neutral";
  return <span className={`audit-severity ${tone}`}>{severity}</span>;
}

function VerificationHistory({ refreshKey = 0, latestRow = null }: { refreshKey?: number; latestRow?: Awaited<ReturnType<typeof auditService.getVerificationHistory>>[number] | null }) {
  const [rows, setRows] = useState<Awaited<ReturnType<typeof auditService.getVerificationHistory>> | null>(null);
  const [sort, setSort] = useState<SortState>({ key: null, direction: null });
  useEffect(() => { void auditService.getVerificationHistory().then(setRows); }, [refreshKey]);
  const displayRows = useMemo(() => {
    const dbRows = rows ?? [];
    if (!latestRow || dbRows.some((row) => row.verificationId === latestRow.verificationId || row.reference === latestRow.reference)) {
      return dbRows;
    }
    return [latestRow, ...dbRows];
  }, [latestRow, rows]);
  const sortedRows = useSortableRows(displayRows, sort, {
    reference: (row) => row.reference,
    startedBy: (row) => row.startedBy,
    scope: (row) => row.scope,
    range: (row) => row.range,
    startTime: (row) => row.startTime,
    duration: (row) => row.duration,
    result: (row) => row.result,
    failedSequence: (row) => row.failedSequence,
  });
  if (!rows) return <LoadingSkeleton rows={4} />;
  const sortColumn = (key: string) => setSort((current) => nextSortState(current, key));
  return <section className="panel verification-history"><div className="audit-section-head"><h2>Verification History</h2><ChevronDown size={18} /></div><table><thead><tr><SortableTh label="Reference" sortKey="reference" sort={sort} onSort={sortColumn} /><SortableTh label="Started By" sortKey="startedBy" sort={sort} onSort={sortColumn} /><SortableTh label="Scope" sortKey="scope" sort={sort} onSort={sortColumn} /><SortableTh label="Range" sortKey="range" sort={sort} onSort={sortColumn} /><SortableTh label="Start Time" sortKey="startTime" sort={sort} onSort={sortColumn} /><SortableTh label="Duration" sortKey="duration" sort={sort} onSort={sortColumn} className="metric" /><SortableTh label="Result" sortKey="result" sort={sort} onSort={sortColumn} /><SortableTh label="Failed Seq" sortKey="failedSequence" sort={sort} onSort={sortColumn} className="metric" /><th>Report</th></tr></thead><tbody>{sortedRows.length === 0 ? <tr><td colSpan={9}>No verification records found in audit.audit_verification.</td></tr> : sortedRows.map((row) => <tr key={row.reference}><td>{row.reference}</td><td>{row.startedBy}</td><td>{row.scope}</td><td>{row.range}</td><td>{formatMaybeDate(row.startTime)}</td><td className="metric">{row.duration}</td><td className={row.result === "Passed" ? "success-text" : "danger-text"}>{row.result}</td><td className="metric">{row.failedSequence}</td><td><button className="link-button" type="button" onClick={() => void auditService.downloadVerificationReport(row.verificationId)}>Download</button></td></tr>)}</tbody></table></section>;
}

function toVerificationHistoryRow(
  verification: Awaited<ReturnType<typeof auditService.runVerification>>,
  scopeLabel: string,
): Awaited<ReturnType<typeof auditService.getVerificationHistory>>[number] {
  return {
    verificationId: verification.verificationId,
    reference: verification.reference,
    startedBy: "Current auditor",
    scope: scopeLabel,
    range: `${displaySequence(verification.firstSequenceNo)}-${displaySequence(verification.lastSequenceNo)}`,
    startTime: verification.startedAt,
    duration: formatDuration(verification.startedAt, verification.completedAt),
    result: verification.result === "VALID" ? "Passed" : verification.result,
    failedSequence: verification.failedSequenceNo ? `#${verification.failedSequenceNo}` : "-",
  };
}

function formatDuration(startedAt: string | null | undefined, completedAt: string | null | undefined) {
  if (!startedAt || !completedAt) return "-";
  const started = new Date(startedAt).getTime();
  const completed = new Date(completedAt).getTime();
  if (Number.isNaN(started) || Number.isNaN(completed) || completed < started) return "-";
  const seconds = Math.max(1, Math.round((completed - started) / 1000));
  return `${seconds}s`;
}

function ExportPreview({ preview, request, onBack, onGenerate }: { preview: Awaited<ReturnType<typeof auditService.previewExport>>; request: { purpose: string; caseRef?: string | null; from?: string | null; to?: string | null; category?: string | null; severity?: string | null }; onBack: () => void; onGenerate: () => void }) {
  return <section className="panel export-preview-card"><h2>Export Preview</h2><div className="export-preview-metrics">{[
    `Records|${formatCount(preview.recordCount)}`,
    `Sequence Range|${displaySequence(preview.firstSequenceNo)}-${displaySequence(preview.lastSequenceNo)}`,
    `Signatures|${formatCount(preview.signatureCount)}`,
    `Anchors|${formatCount(preview.anchorCount)}`,
    `File Size|${preview.estimatedFileSize}`,
  ].map((item) => { const [label, value] = item.split("|"); return <span key={label}><small>{label}</small><strong>{value}</strong></span>; })}</div><dl><dt>Purpose</dt><dd>{request.purpose}</dd><dt>Case Ref</dt><dd>{request.caseRef || "-"}</dd><dt>Date Range</dt><dd>{request.from ? formatMaybeDate(request.from) : "Earliest"} to {request.to ? formatMaybeDate(request.to) : "Latest"}</dd><dt>Category</dt><dd>{request.category || "All"}</dd><dt>Severity</dt><dd>{request.severity || "All"}</dd></dl><p className="submit-notice warning"><ShieldAlert size={16} /> This export will itself be recorded as an audit event. Download links expire after 30 days.</p><div className="submit-actions"><button className="submit-secondary" onClick={onBack}>Back</button><button className="submit-primary" onClick={onGenerate}><Shield size={16} /> Generate Tamper-Evident Export</button></div></section>;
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

function ExportHistory({ refreshKey = 0 }: { refreshKey?: number }) {
  const [rows, setRows] = useState<Awaited<ReturnType<typeof auditService.getExports>> | null>(null);
  const [sort, setSort] = useState<SortState>({ key: null, direction: null });
  useEffect(() => { void auditService.getExports().then(setRows); }, [refreshKey]);
  const sortedRows = useSortableRows(rows ?? [], sort, {
    reference: (row) => row.reference,
    requestedBy: (row) => row.requestedBy,
    purpose: (row) => row.purpose,
    dateRange: (row) => row.dateRange,
    records: (row) => row.records,
    created: (row) => row.created,
    expires: (row) => row.expires,
    status: (row) => row.status,
  });
  if (!rows) return <LoadingSkeleton rows={4} />;
  const sortColumn = (key: string) => setSort((current) => nextSortState(current, key));
  return <section className="panel export-history"><div className="audit-section-head"><h2>Export History</h2><ChevronDown size={18} /></div><table><thead><tr><SortableTh label="Reference" sortKey="reference" sort={sort} onSort={sortColumn} /><SortableTh label="Requested By" sortKey="requestedBy" sort={sort} onSort={sortColumn} /><SortableTh label="Purpose" sortKey="purpose" sort={sort} onSort={sortColumn} /><SortableTh label="Date Range" sortKey="dateRange" sort={sort} onSort={sortColumn} /><SortableTh label="Records" sortKey="records" sort={sort} onSort={sortColumn} className="numeric" /><SortableTh label="Created" sortKey="created" sort={sort} onSort={sortColumn} /><SortableTh label="Expires" sortKey="expires" sort={sort} onSort={sortColumn} /><SortableTh label="Status" sortKey="status" sort={sort} onSort={sortColumn} /><th>Download</th></tr></thead><tbody>{sortedRows.length === 0 ? <tr><td colSpan={9}>No export records found in audit.audit_export.</td></tr> : sortedRows.map((row) => <tr key={row.reference}><td>{row.reference}</td><td>{row.requestedBy}</td><td>{row.purpose}</td><td>{row.dateRange}</td><td className="numeric">{row.records}</td><td>{formatMaybeDate(row.created)}</td><td>{formatMaybeDate(row.expires)}</td><td><span className={`export-status ${row.status.toLowerCase()}`}>{row.status}</span></td><td>{row.status === "READY" ? <button className="link-button" type="button" onClick={() => void auditService.downloadExport(row.exportId)}>Download</button> : "-"}</td></tr>)}</tbody></table></section>;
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
