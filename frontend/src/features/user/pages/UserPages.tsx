import { useEffect, useState, type CSSProperties, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { ArrowRight, ArrowUpRight, Bell, Check, ChevronLeft, ChevronRight, CircleCheck, CircleX, Clock3, Copy, Edit3, ExternalLink, Eye, Filter, Globe2, Grid2X2, Info, List, LockKeyhole, Plus, Power, RotateCcw, Save, Search, Send, Settings, Shield, Smartphone, Trash2, TriangleAlert, UserRound, WalletCards, X } from "lucide-react";
import { OtpInput } from "../../../components/auth/OtpInput";
import { EmptyState, ErrorState, LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import { StaggeredCards } from "../../../components/common/Motion";
import { PageSection } from "../../../components/common/SkeletonPrimitives";
import { recipientService, transactionService, userDashboardService, userRiskSettingsService, walletService, type UserRiskThresholdResponse, type WalletVerificationResult } from "../../../services/appServices";
import { NotificationCategory, RiskLevel, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../../../types/domain";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { notificationService } from "../../../services/appServices";
import { settingsService, type AccountProfile, type ActiveSession, type PrivacySettings, type TotpSetupPayload } from "../../../services/settingsService";
import { useAuth } from "../../../state/useAuth";

type ActivityMode = "count" | "amount";

function parseDashboardAmount(amount: string): number {
  const parsed = Number.parseFloat(amount.replace(/[^\d.-]/g, ""));
  return Number.isFinite(parsed) ? parsed : 0;
}

function parseDashboardDate(date: string): Date | null {
  const parsed = new Date(date);
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

function startOfDay(date: Date) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

function formatDailyActivityLabel(date: Date) {
  return date.toLocaleDateString(undefined, { day: "numeric", month: "short" });
}

function formatActivityAxisValue(value: number, mode: ActivityMode) {
  if (mode === "count") return String(Math.round(value));
  return value >= 1000 ? `$${Math.round(value / 1000)}k` : `$${Math.round(value)}`;
}

function buildDailyActivity(transactions: TransactionRecord[], mode: ActivityMode) {
  const today = startOfDay(new Date());
  return Array.from({ length: 7 }, (_, index) => {
    const date = new Date(today);
    date.setDate(today.getDate() - (6 - index));
    const key = date.toDateString();
    const dailyTransactions = transactions.filter((transaction) => {
      const parsed = parseDashboardDate(transaction.date);
      return parsed ? startOfDay(parsed).toDateString() === key : false;
    });
    const value = mode === "count"
      ? dailyTransactions.length
      : dailyTransactions.reduce((total, transaction) => total + parseDashboardAmount(transaction.amount), 0);

    return {
      key,
      label: formatDailyActivityLabel(date),
      value,
    };
  });
}

export function UserDashboardPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof userDashboardService.getDashboard>> | null>(null);
  const [activityMode, setActivityMode] = useState<ActivityMode>("count");
  useEffect(() => { void userDashboardService.getDashboard().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={6} />;
  const spentThisMonth = data.metrics.spentThisMonth.toLocaleString(undefined, { maximumFractionDigits: 2 });
  const dailyActivity = buildDailyActivity(data.transactions, activityMode);
  const maxDailyActivity = Math.max(...dailyActivity.map((day) => day.value), 1);
  const activityAxis = [maxDailyActivity, maxDailyActivity * (2 / 3), maxDailyActivity * (1 / 3), 0];

  return (
    <div className="user-dashboard-page">
      <section className="user-dashboard-main">
        <div className="dashboard-greeting">
          <span>Hi, Welcome back</span>
          <h2>Dashboard</h2>
        </div>

        <StaggeredCards className="user-metric-grid">
          <DashboardMetricCard title="Transactions This Month" value={String(data.metrics.monthTransactions)} detail="From backend records" tone="green" />
          <DashboardMetricCard title="Pending High-Risk Reviews" value={String(data.metrics.pendingHighRisk)} detail="Require re-auth" tone="pink" />
          <DashboardMetricCard title="Active Wallets" value={String(data.metrics.activeWallets)} detail={`Across ${data.metrics.activeNetworks} network${data.metrics.activeNetworks === 1 ? "" : "s"}`} tone="blue" srLabel="Active Wallet Profiles" />
        </StaggeredCards>

        <div className="user-chart-grid">
          <section className="panel user-activity-card" aria-labelledby="transaction-activity-title">
            <div className="dashboard-panel-head">
              <div>
                <h3 id="transaction-activity-title">Transaction Activity</h3>
                <p>Daily transactions by date</p>
              </div>
              <div className="activity-mode-toggle" aria-label="Transaction activity metric">
                <button className={activityMode === "count" ? "active" : ""} type="button" onClick={() => setActivityMode("count")}>Transfers/day</button>
                <button className={activityMode === "amount" ? "active" : ""} type="button" onClick={() => setActivityMode("amount")}>$/day</button>
              </div>
            </div>
            <div className="activity-chart" aria-label="Daily transaction activity">
              <div className="activity-axis">
                {activityAxis.map((value) => <span key={value}>{formatActivityAxisValue(value, activityMode)}</span>)}
              </div>
              {dailyActivity.map((day, index) => {
                const height = day.value === 0 ? 0 : Math.max((day.value / maxDailyActivity) * 132, 8);
                return (
                <div className="activity-month" key={day.key}>
                  <span style={{ height: `${height}px`, "--bar-index": index } as CSSProperties} title={`${day.label}: ${formatActivityAxisValue(day.value, activityMode)}`} />
                  <b>{day.label}</b>
                </div>
                );
              })}
            </div>
            <div className="chart-legend"><span><i className="pink-dot" />{activityMode === "count" ? "Transfers per day" : "Amount per day"}</span></div>
          </section>

          <section className="panel risk-distribution-card" aria-labelledby="risk-distribution-title">
            <div className="dashboard-panel-head">
              <div>
                <h3 id="risk-distribution-title">Risk Distribution</h3>
                <p>All-time classification</p>
              </div>
              <Link className="dashboard-chip green" to="/app/risk-settings">View</Link>
            </div>
            <div className="donut-wrap">
              <div className="risk-donut"><strong>62%</strong><span>Low Risk</span></div>
            </div>
            <div className="risk-legend">
              <span><i className="green-dot" />Low Risk <b>62%</b></span>
              <span><i className="pink-dot" />Medium Risk <b>27%</b></span>
              <span><i className="red-dot" />High Risk <b>11%</b></span>
            </div>
          </section>
        </div>

        <section className="panel dashboard-history" aria-labelledby="dashboard-history-title">
          <div className="dashboard-panel-head">
            <h3 id="dashboard-history-title">Transaction History</h3>
            <Link to="/app/transactions">View all <ExternalLink size={14} aria-hidden="true" /></Link>
          </div>
          <div className="dashboard-table-shell">
            <table>
              <thead>
                <tr><th>Date</th><th>Source Wallet</th><th>Recipient</th><th>Amount</th><th>Network</th><th>Risk</th><th>Status</th><th></th></tr>
              </thead>
              <tbody>
                {data.transactions.map((transaction) => (
                  <tr key={transaction.id}>
                    <td>{transaction.date}</td>
                    <td>{transaction.wallet}</td>
                    <td>{transaction.recipient}</td>
                    <td><strong>{transaction.amount}</strong></td>
                    <td>{transaction.network}</td>
                    <td><DashboardRiskBadge risk={transaction.risk} /></td>
                    <td><DashboardStatusBadge status={transaction.approvalStatus} /></td>
                    <td><Link aria-label={`View ${transaction.id}`} to={`/app/transactions/${transaction.id}`}><ExternalLink size={15} /></Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      </section>

      <aside className="dashboard-rail">
        <section className="rail-spend-panel" aria-labelledby="spent-this-month">
          <div>
            <span id="spent-this-month">Spent This Month</span>
            <strong>{spentThisMonth} <small>USD</small></strong>
          </div>
          <span className="rail-icon"><ArrowUpRight size={18} /></span>
          <div className="rail-sparkline green" aria-hidden="true" />
        </section>

        <section className="recent-security-card" aria-labelledby="recent-security-title">
          <h3 id="recent-security-title"><Shield size={16} /> Recent Security</h3>
          <ul>
            <li><LockKeyhole size={15} /> New login detected <span>2h ago</span></li>
            <li><Check size={15} /> Ledger Main verified <span>1d ago</span></li>
            <li><Bell size={15} /> New trusted recipient added <span>5d ago</span></li>
          </ul>
        </section>
      </aside>
    </div>
  );
}

function DashboardMetricCard({ title, value, detail, tone, srLabel }: { title: string; value: string; detail: string; tone: "green" | "pink" | "blue"; srLabel?: string }) {
  return (
    <article className={`panel dashboard-metric ${tone}`}>
      <div>
        <span>{title}</span>
        {srLabel && <span className="sr-only">{srLabel}</span>}
        <strong>{value}</strong>
        <small>{detail}</small>
      </div>
      <span className="metric-icon"><ArrowUpRight size={18} /></span>
      <div className="metric-sparkline" aria-hidden="true" />
    </article>
  );
}

function DashboardRiskBadge({ risk }: { risk: RiskLevel }) {
  const className = risk === RiskLevel.Critical ? "critical" : risk === RiskLevel.High ? "high" : risk === RiskLevel.Medium ? "medium" : "low";
  return <span className={`dashboard-badge ${className}`}>{risk === RiskLevel.Low ? "Low Risk" : risk}</span>;
}

function DashboardStatusBadge({ status }: { status: TransactionRecord["approvalStatus"] }) {
  const className = status === "Needs Approval" || status === "Cancelled" ? "danger" : status === "Pending" ? "warning" : "success";
  return <span className={`dashboard-badge ${className}`}>{status}</span>;
}

type WalletModalState = { mode: "add" } | { mode: "edit"; wallet: WalletProfile };

export function WalletProfilesPage() {
  const [wallets, setWallets] = useState<WalletProfile[] | null>(null);
  const [query, setQuery] = useState("");
  const [networkFilter, setNetworkFilter] = useState("all");
  const [statusFilter, setStatusFilter] = useState<"all" | "Active" | "Inactive">("all");
  const [view, setView] = useState<"grid" | "table">("grid");
  const [modal, setModal] = useState<WalletModalState | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);

  useEffect(() => {
    let active = true;
    void walletService.getWallets().then((list) => { if (active) setWallets(list); });
    return () => { active = false; };
  }, [refreshKey]);

  if (wallets === null) return <LoadingSkeleton rows={4} />;
  const reload = () => setRefreshKey((key) => key + 1);
  const filtered = wallets.filter((wallet) => {
    const matchesQuery = wallet.label.toLowerCase().includes(query.toLowerCase()) || wallet.network.toLowerCase().includes(query.toLowerCase()) || wallet.maskedAddress.toLowerCase().includes(query.toLowerCase());
    const matchesNetwork = networkFilter === "all" || wallet.network === networkFilter;
    const matchesStatus = statusFilter === "all" || wallet.status === statusFilter;
    return matchesQuery && matchesNetwork && matchesStatus;
  });

  const deactivate = async (walletId: string) => {
    setBusyId(walletId);
    try { await walletService.deactivateWallet(walletId); reload(); }
    finally { setBusyId(null); }
  };

  return (
    <div className="wallet-profile-page">
      <div className="wallet-toolbar">
        <label className="wallet-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search wallets" placeholder="Search wallets..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <select aria-label="Network filter" value={networkFilter} onChange={(event) => setNetworkFilter(event.target.value)}>
          <option value="all">All networks</option>
          <option value="Ethereum Sepolia">Ethereum Sepolia</option>
          <option value="Ethereum Holesky">Ethereum Holesky</option>
        </select>
        <select aria-label="Status filter" value={statusFilter} onChange={(event) => setStatusFilter(event.target.value as "all" | "Active" | "Inactive")}>
          <option value="all">All statuses</option>
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
        </select>
        <div className="wallet-toolbar-spacer" />
        <div className="wallet-view-toggle" aria-label="Wallet view">
          <button className={view === "grid" ? "active" : ""} type="button" aria-label="Grid view" onClick={() => setView("grid")}><Grid2X2 size={17} /></button>
          <button className={view === "table" ? "active" : ""} type="button" aria-label="List view" onClick={() => setView("table")}><List size={18} /></button>
        </div>
        <button className="wallet-add-button" type="button" onClick={() => setModal({ mode: "add" })}><Plus size={18} /> Add Wallet</button>
      </div>

      {wallets.length === 0 ? <EmptyState title="No wallets yet" /> : filtered.length === 0 ? <EmptyState title="No wallets found" /> : view === "grid" ? <WalletProfileGrid wallets={filtered} busyId={busyId} onEdit={(wallet) => setModal({ mode: "edit", wallet })} onDeactivate={deactivate} /> : <WalletProfileTable wallets={filtered} busyId={busyId} onEdit={(wallet) => setModal({ mode: "edit", wallet })} onDeactivate={deactivate} />}
      {modal && <WalletModal state={modal} onClose={() => setModal(null)} onSaved={() => { setModal(null); reload(); }} />}
    </div>
  );
}

interface WalletRowProps {
  wallets: WalletProfile[];
  busyId: string | null;
  onEdit: (wallet: WalletProfile) => void;
  onDeactivate: (walletId: string) => void;
}

function WalletProfileGrid({ wallets, busyId, onEdit, onDeactivate }: WalletRowProps) {
  return (
    <div className="wallet-card-grid">
      {wallets.map((wallet) => (
        <article className={`wallet-profile-card panel ${wallet.status === "Inactive" ? "is-inactive" : ""}`} key={wallet.id}>
          <div className="wallet-card-head">
            <div>
              <strong>{wallet.label}</strong>
              <span>{wallet.network}</span>
            </div>
            <WalletVerification verified={wallet.verificationStatus === "Verified"} />
          </div>
          <code>{wallet.maskedAddress}</code>
          <div className="wallet-card-meta">
            <span>Last active: {wallet.lastActivity}</span>
            <WalletStatus status={wallet.status} />
          </div>
          <WalletActions wallet={wallet} busy={busyId === wallet.id} onEdit={onEdit} onDeactivate={onDeactivate} />
        </article>
      ))}
    </div>
  );
}

function WalletProfileTable({ wallets, busyId, onEdit, onDeactivate }: WalletRowProps) {
  return (
    <div className="wallet-table-panel panel">
      <table>
        <thead><tr><th>Label</th><th>Address</th><th>Network</th><th>Status</th><th>Verified</th><th>Last Activity</th><th>Actions</th></tr></thead>
        <tbody>
          {wallets.map((wallet) => (
            <tr key={wallet.id} className={wallet.status === "Inactive" ? "is-inactive" : ""}>
              <td>{wallet.label}</td>
              <td><code>{wallet.maskedAddress}</code></td>
              <td>{wallet.network}</td>
              <td><WalletStatus status={wallet.status} /></td>
              <td>{wallet.verificationStatus === "Verified" ? <CircleCheck className="wallet-verified-icon" size={18} /> : <CircleX className="wallet-unverified-icon" size={18} />}</td>
              <td>{wallet.lastActivity}</td>
              <td><WalletActions wallet={wallet} busy={busyId === wallet.id} onEdit={onEdit} onDeactivate={onDeactivate} compact /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function WalletVerification({ verified }: { verified: boolean }) {
  return verified ? <span className="wallet-verified"><CircleCheck size={16} />Verified</span> : <span className="wallet-unverified"><Info size={16} />Unverified</span>;
}

function WalletStatus({ status }: { status: "Active" | "Inactive" }) {
  return <span className={`wallet-status ${status === "Active" ? "active" : "inactive"}`}>{status}</span>;
}

function WalletActions({ wallet, busy, compact = false, onEdit, onDeactivate }: { wallet: WalletProfile; busy: boolean; compact?: boolean; onEdit: (wallet: WalletProfile) => void; onDeactivate: (walletId: string) => void }) {
  return (
    <div className={`wallet-actions-row ${compact ? "compact" : ""}`}>
      <button type="button" onClick={() => onEdit(wallet)}><Edit3 size={16} />{!compact && "Edit"}</button>
      <button type="button" disabled={busy || wallet.status !== "Active"} onClick={() => onDeactivate(wallet.id)}><Power size={16} />{!compact && "Deactivate"}</button>
      <Link to={`/app/wallets/${wallet.id}`}><ExternalLink size={16} />{!compact && "Details"}</Link>
    </div>
  );
}

function WalletModal({ state, onClose, onSaved }: { state: WalletModalState; onClose: () => void; onSaved: () => void }) {
  const editing = state.mode === "edit";
  const [label, setLabel] = useState(editing ? state.wallet.label : "");
  const [address, setAddress] = useState("");
  const [network, setNetwork] = useState("SEPOLIA");
  const [description, setDescription] = useState(editing ? state.wallet.description ?? "" : "");
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const submit = async () => {
    setSaving(true);
    setError(null);
    const metadata = description.trim() ? JSON.stringify({ note: description.trim() }) : undefined;
    try {
      if (state.mode === "edit") {
        await walletService.updateWallet(state.wallet.id, { walletLabel: label, metadata });
      } else {
        await walletService.createWallet({ walletLabel: label, walletAddress: address, network, metadata });
      }
      onSaved();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to save wallet.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="modal-backdrop wallet-modal-backdrop">
      <section className="wallet-modal panel" role="dialog" aria-modal="true" aria-labelledby="add-wallet-title">
        <div className="wallet-modal-head">
          <h2 id="add-wallet-title">{editing ? "Edit Wallet Profile" : "Add Wallet Profile"}</h2>
          <button className="icon-button" type="button" aria-label="Close add wallet" onClick={onClose}><X size={22} /></button>
        </div>
        <form className="wallet-modal-form" onSubmit={(event) => { event.preventDefault(); void submit(); }}>
          <label>Wallet Label<input placeholder="e.g. Ledger Main" value={label} onChange={(event) => setLabel(event.target.value)} /></label>
          {!editing && <label>Wallet Address<input placeholder="0x..." value={address} onChange={(event) => setAddress(event.target.value)} /></label>}
          {!editing && <label>Blockchain Network<select value={network} onChange={(event) => setNetwork(event.target.value)}><option value="SEPOLIA">Ethereum Sepolia</option><option value="HOLESKY">Ethereum Holesky</option></select></label>}
          <label>Description (optional)<textarea placeholder="Notes about this wallet..." value={description} onChange={(event) => setDescription(event.target.value)} /></label>
          {error && <p className="alert" role="alert">{error}</p>}
        </form>
        <div className="wallet-modal-actions">
          <button className="submit-secondary" type="button" onClick={onClose}>Cancel</button>
          <button className="submit-primary" type="button" disabled={saving} onClick={() => void submit()}>{saving ? "Saving..." : editing ? "Save Changes" : "Save Wallet"}</button>
        </div>
      </section>
    </div>
  );
}

export function WalletDetailsPage() {
  const { walletId } = useParams();
  const id = walletId ?? "";
  const [wallet, setWallet] = useState<WalletProfile | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);
  const [importing, setImporting] = useState(false);
  const [importMessage, setImportMessage] = useState<string | null>(null);
  useEffect(() => {
    let active = true;
    void walletService.getWallet(id).then((result) => { if (active) setWallet(result); });
    return () => { active = false; };
  }, [id, refreshKey]);
  if (!wallet) return <LoadingSkeleton rows={4} />;
  const isActive = wallet.status === "Active";

  const runImport = async () => {
    setImporting(true);
    setImportMessage(null);
    try {
      const result = await walletService.importHistory(id);
      setImportMessage(
        result.importStatus === "COMPLETED"
          ? `Imported ${result.importedCount} transaction(s) from ${result.providerName ?? "the block explorer"}.`
          : `Import ${result.importStatus.toLowerCase()}.`,
      );
    } catch (err) {
      setImportMessage(err instanceof Error ? err.message : "Import failed.");
    } finally {
      setImporting(false);
    }
  };

  return (
    <div className="admin-page">
      <PageSection title={wallet.label} subtitle={`${wallet.network} · ${wallet.maskedAddress}`}>
        <dl className="detail-list wide">
          <dt>Status</dt><dd>{wallet.status}</dd>
          <dt>Verification</dt><dd><StatusBadge status={wallet.verificationStatus} /></dd>
          <dt>Last activity</dt><dd>{wallet.lastActivity}</dd>
          <dt>Description</dt><dd>{wallet.description ?? "No description"}</dd>
        </dl>
        <div className="risk-actions">
          <button className="secondary-button inline-button" type="button" disabled={importing || !isActive} onClick={() => void runImport()}>{importing ? "Importing..." : "Import from block explorer"}</button>
          <Link className="secondary-button inline-button" to="/app/wallets">Back to wallets</Link>
        </div>
        {!isActive && <p className="muted" role="note">This wallet is deactivated. Its history stays available, but importing and ownership verification are disabled until it is active.</p>}
        {importMessage && <p className="muted" role="status">{importMessage}</p>}
      </PageSection>
      <WalletVerificationPanel walletId={id} verificationStatus={wallet.verificationStatus} isActive={isActive} onVerified={() => setRefreshKey((key) => key + 1)} />
    </div>
  );
}

interface EthereumProvider {
  request(args: { method: string; params?: unknown[] }): Promise<unknown>;
}

function getEthereum(): EthereumProvider | undefined {
  return (window as unknown as { ethereum?: EthereumProvider }).ethereum;
}

function WalletVerificationPanel({ walletId, verificationStatus, isActive, onVerified }: { walletId: string; verificationStatus: WalletProfile["verificationStatus"]; isActive: boolean; onVerified: () => void }) {
  const [message, setMessage] = useState<string | null>(null);
  const [status, setStatus] = useState<"idle" | "requesting" | "signing" | "verifying" | "success" | "failed">("idle");
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<WalletVerificationResult | null>(null);
  const busy = status === "requesting" || status === "signing" || status === "verifying";

  const generateChallenge = async () => {
    setError(null);
    setResult(null);
    setStatus("requesting");
    try {
      const challenge = await walletService.requestVerificationChallenge(walletId);
      setMessage(challenge.messageToSign);
      setStatus("idle");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not generate a challenge.");
      setStatus("idle");
    }
  };

  const signAndVerify = async () => {
    if (!message) return;
    setError(null);
    setStatus("signing");
    try {
      const ethereum = getEthereum();
      if (!ethereum) throw new Error("No browser wallet detected. Install MetaMask to verify ownership.");
      const accounts = await ethereum.request({ method: "eth_requestAccounts" }) as string[];
      const [account] = accounts;
      if (!account) throw new Error("No wallet account was authorized.");
      const signature = await ethereum.request({ method: "personal_sign", params: [message, account] }) as string;
      setStatus("verifying");
      const outcome = await walletService.verifyWallet(walletId, { signature, recoveredAddress: account, signedMessageHash: message });
      setResult(outcome);
      if (outcome.ownershipStatus === "VERIFIED") {
        setStatus("success");
        onVerified();
      } else {
        setStatus("failed");
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Verification failed.");
      setStatus("failed");
    }
  };

  return (
    <PageSection title="Wallet Ownership Verification" subtitle="Sign a server-issued challenge with your wallet. Never provide a seed phrase.">
      <div className="step-state">
        <p className="muted">Current status: <StatusBadge status={verificationStatus} /></p>
        {message && (
          <div className="verify-message">
            <span className="muted">Message to sign:</span>
            <code>{message}</code>
          </div>
        )}
<<<<<<< HEAD
        {status === "success" && <p className="alert success" role="status">Ownership verified. This wallet is now marked Verified.</p>}
        {status === "failed" && result && <p className="alert" role="status">The signing address did not match this wallet. This challenge failed, the wallet is still {result.ownershipStatus.toLowerCase()}. Regenerate a challenge and sign with this wallet's own account to try again.</p>}
=======
        {status === "success" && <p className="alert success" role="status">Ownership verified  Ethis wallet is now marked Verified.</p>}
        {status === "failed" && result && <p className="alert" role="status">The signing address did not match this wallet. This challenge failed  Ethe wallet is still {result.ownershipStatus.toLowerCase()}. Regenerate a challenge and sign with this wallet's own account to try again.</p>}
>>>>>>> origin/dev
        {error && <p className="alert" role="alert">{error}</p>}
        {!isActive && <p className="muted" role="note">Ownership verification is disabled for a deactivated wallet.</p>}
        <div className="risk-actions">
          <button className="primary-button inline-button" type="button" disabled={busy || !isActive} onClick={() => void generateChallenge()}>{status === "requesting" ? "Generating..." : message ? "Regenerate Challenge" : "Generate Challenge"}</button>
          <button className="secondary-button inline-button" type="button" disabled={busy || !message || !isActive} onClick={() => void signAndVerify()}>{status === "signing" ? "Waiting for wallet..." : status === "verifying" ? "Verifying..." : "Connect Wallet & Sign"}</button>
        </div>
      </div>
    </PageSection>
  );
}

type RecipientModalState = { mode: "add" } | { mode: "edit" | "remove"; recipient: TrustedRecipient };

export function RecipientsPage() {
  const [items, setItems] = useState<TrustedRecipient[] | null>(null);
  const [query, setQuery] = useState("");
  const [networkFilter, setNetworkFilter] = useState("all");
  const [modal, setModal] = useState<RecipientModalState | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);

  useEffect(() => {
    let active = true;
    void recipientService.getRecipients().then((list) => { if (active) setItems(list); });
    return () => { active = false; };
  }, [refreshKey]);

  if (items === null) return <LoadingSkeleton rows={4} />;
  const reload = () => setRefreshKey((key) => key + 1);
  const filtered = items.filter((recipient) => {
    const matchesQuery = recipient.label.toLowerCase().includes(query.toLowerCase()) || recipient.network.toLowerCase().includes(query.toLowerCase()) || recipient.maskedAddress.toLowerCase().includes(query.toLowerCase());
    const matchesNetwork = networkFilter === "all" || recipient.network === networkFilter;
    return matchesQuery && matchesNetwork;
  });

  return (
    <div className="recipient-page">
      <div className="wallet-toolbar recipient-toolbar">
        <label className="wallet-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search recipients" placeholder="Search recipients..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <select aria-label="Network filter" value={networkFilter} onChange={(event) => setNetworkFilter(event.target.value)}>
          <option value="all">All networks</option>
          <option value="Ethereum Sepolia">Ethereum Sepolia</option>
          <option value="Ethereum Holesky">Ethereum Holesky</option>
        </select>
        <div className="wallet-toolbar-spacer" />
        <button className="wallet-add-button" type="button" onClick={() => setModal({ mode: "add" })}><Plus size={18} /> Add Recipient</button>
      </div>
      {items.length === 0 ? <EmptyState title="No trusted recipients yet" /> : filtered.length === 0 ? <EmptyState title="No recipients found" /> : (
        <div className="recipient-card-grid">
          {filtered.map((recipient) => (
            <article className="recipient-card panel" key={recipient.id}>
              <div className="recipient-card-head">
                <div><strong>{recipient.label}</strong><span>{recipient.network}</span></div>
                <span>Added {recipient.dateAdded}</span>
              </div>
              <code>{recipient.maskedAddress}</code>
              <p>{recipient.remarks}</p>
              <div className="recipient-actions">
                <button type="button" onClick={() => setModal({ mode: "edit", recipient })}><Edit3 size={16} /> Edit</button>
                <button type="button" onClick={() => setModal({ mode: "remove", recipient })}><Trash2 size={16} /> Remove</button>
              </div>
            </article>
          ))}
        </div>
      )}
      {modal && <RecipientModal state={modal} onClose={() => setModal(null)} onSaved={() => { setModal(null); reload(); }} />}
    </div>
  );
}

function RecipientModal({ state, onClose, onSaved }: { state: RecipientModalState; onClose: () => void; onSaved: () => void }) {
  const remove = state.mode === "remove";
  const editing = state.mode === "edit";
  const existing = state.mode === "add" ? null : state.recipient;
  const [label, setLabel] = useState(existing?.label ?? "");
  const [address, setAddress] = useState("");
  const [network, setNetwork] = useState("SEPOLIA");
  const [remarks, setRemarks] = useState(existing?.remarks ?? "");
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const submit = async () => {
    setSaving(true);
    setError(null);
    try {
      if (state.mode === "remove") {
        await recipientService.removeRecipient(state.recipient.id);
      } else if (state.mode === "edit") {
        await recipientService.updateRecipient(state.recipient.id, { recipientLabel: label, remarks: remarks || undefined });
      } else {
        await recipientService.addRecipient({ recipientLabel: label, recipientAddress: address, network, remarks: remarks || undefined });
      }
      onSaved();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to save recipient.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="modal-backdrop wallet-modal-backdrop">
      <section className="wallet-modal panel" role="dialog" aria-modal="true" aria-labelledby="trusted-recipient-modal-title">
        <div className="wallet-modal-head">
          <h2 id="trusted-recipient-modal-title">{remove ? "Remove Trusted Recipient" : editing ? "Edit Trusted Recipient" : "Add Trusted Recipient"}</h2>
          <button className="icon-button" type="button" aria-label="Close trusted recipient dialog" onClick={onClose}><X size={22} /></button>
        </div>
        {remove ? <p className="alert">Remove <strong>{existing?.label}</strong>? Future transactions to this address may be considered higher risk.</p> : (
          <form className="wallet-modal-form" onSubmit={(event) => { event.preventDefault(); void submit(); }}>
            <label>Recipient Label<input placeholder="e.g. Alice's Savings" value={label} onChange={(event) => setLabel(event.target.value)} /></label>
            {!editing && <label>Wallet Address<input placeholder="0x..." value={address} onChange={(event) => setAddress(event.target.value)} /></label>}
            {!editing && <label>Blockchain Network<select value={network} onChange={(event) => setNetwork(event.target.value)}><option value="SEPOLIA">Ethereum Sepolia</option><option value="HOLESKY">Ethereum Holesky</option></select></label>}
            <label>Remarks (optional)<textarea placeholder="Notes about this recipient..." value={remarks} onChange={(event) => setRemarks(event.target.value)} /></label>
          </form>
        )}
        {error && <p className="alert" role="alert">{error}</p>}
        <div className="wallet-modal-actions">
          <button className="submit-secondary" type="button" onClick={onClose}>Cancel</button>
          <button className={remove ? "submit-primary danger" : "submit-primary"} type="button" disabled={saving} onClick={() => void submit()}>{saving ? "Saving..." : remove ? "Remove" : editing ? "Save" : "Add Recipient"}</button>
        </div>
      </section>
    </div>
  );
}

type SubmitStep = "details" | "review" | "submitting" | "result" | "submitted";
type RecipientMode = "custom" | "trusted";
const createEmptyOtp = () => ["", "", "", "", "", ""];

<<<<<<< HEAD
// backend NetworkType enum only has these two testnets
=======
// Backend NetworkType enum only supports these two testnets  Enarrower than
// the Ethereum/Bitcoin/Polygon options used elsewhere for wallets/recipients.
>>>>>>> origin/dev
const BACKEND_NETWORKS: { value: string; label: string }[] = [
  { value: "SEPOLIA", label: "Ethereum Sepolia" },
  { value: "HOLESKY", label: "Ethereum Holesky" },
];

interface TransactionDraft {
  sourceWalletId: string;
  sourceWalletLabel: string;
  recipientMode: RecipientMode;
  recipientAddress: string;
  trustedRecipientId: string;
  amount: string;
  network: string;
  timestamp: string;
  note: string;
}

interface PendingReauthentication {
  record: TransactionRecord;
  challengeId: string;
}

function currentLocalDateTimeInputValue() {
  const now = new Date();
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60_000);
  return local.toISOString().slice(0, 16);
}

function createInitialTransactionDraft(): TransactionDraft {
  return {
    sourceWalletId: "",
    sourceWalletLabel: "",
    recipientMode: "custom",
    recipientAddress: "",
    trustedRecipientId: "",
    amount: "",
    network: "SEPOLIA",
    timestamp: currentLocalDateTimeInputValue(),
    note: "",
  };
}

const submitSteps = [
  { id: "details", label: "Details" },
  { id: "review", label: "Review" },
  { id: "submitted", label: "Result" },
] as const;

function selectedRecipient(draft: TransactionDraft, recipients: TrustedRecipient[]) {
  return recipients.find((recipient) => recipient.id === draft.trustedRecipientId);
}

function recipientAddressForSubmission(draft: TransactionDraft, recipients: TrustedRecipient[]) {
  return draft.recipientMode === "trusted"
    ? selectedRecipient(draft, recipients)?.address ?? ""
    : draft.recipientAddress.trim();
}

function normalizeAmountInput(value: string) {
  const cleaned = value.replace(/[^\d.]/g, "");
  const [whole, ...decimalParts] = cleaned.split(".");
  return decimalParts.length === 0 ? whole : `${whole}.${decimalParts.join("")}`;
}

function formatRecipient(draft: TransactionDraft, recipients: TrustedRecipient[]) {
  if (draft.recipientMode === "trusted") {
    const recipient = selectedRecipient(draft, recipients);
    return recipient ? `${recipient.label} (${recipient.maskedAddress})` : "";
  }

  return draft.recipientAddress;
}

function SubmitProgress({ step }: { step: SubmitStep }) {
  const activeIndex = step === "details" ? 0 : step === "review" || step === "submitting" ? 1 : 2;
  return (
    <div className="submit-progress" aria-label="Transaction submission progress">
      {submitSteps.map((item, index) => {
        const complete = index < activeIndex || step === "submitted";
        const active = index === activeIndex && step !== "submitted";
        return (
          <div className={`submit-step ${active ? "active" : ""} ${complete ? "complete" : ""}`} key={item.id}>
            <span className="submit-step-dot">{complete ? <Check size={15} /> : index + 1}</span>
            <span>{item.label}</span>
            {index < submitSteps.length - 1 && <i aria-hidden="true" />}
          </div>
        );
      })}
    </div>
  );
}

export function SubmitTransactionPage() {
  const [step, setStep] = useState<SubmitStep>("details");
  const [draft, setDraft] = useState<TransactionDraft>(createInitialTransactionDraft);
  const [wallets, setWallets] = useState<WalletProfile[]>([]);
  const [trustedRecipients, setTrustedRecipients] = useState<TrustedRecipient[]>([]);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [submitted, setSubmitted] = useState<TransactionRecord | null>(null);
  const [pendingReauth, setPendingReauth] = useState<PendingReauthentication | null>(null);
  const [authenticatorCode, setAuthenticatorCode] = useState(createEmptyOtp);
<<<<<<< HEAD
  const [reauthPassword, setReauthPassword] = useState("");
=======
>>>>>>> origin/dev
  const [reauthenticating, setReauthenticating] = useState(false);
  const authenticatorCodeValue = authenticatorCode.join("");

  useEffect(() => {
    void walletService.getWallets().then((loaded) => {
      setWallets(loaded);
      if (loaded[0]) {
        setDraft((current) => ({ ...current, sourceWalletId: loaded[0].id, sourceWalletLabel: loaded[0].label }));
      }
    });
  }, []);

  useEffect(() => {
    void recipientService.getRecipients().then((loaded) => {
      setTrustedRecipients(loaded);
      if (loaded[0]) {
        setDraft((current) => ({ ...current, trustedRecipientId: current.trustedRecipientId || loaded[0].id }));
      }
    });
  }, []);

  function updateDraft<K extends keyof TransactionDraft>(field: K, value: TransactionDraft[K]) {
    setDraft((current) => ({ ...current, [field]: value }));
  }

  function resetFlow() {
    setDraft((current) => ({
      ...createInitialTransactionDraft(),
      sourceWalletId: current.sourceWalletId,
      sourceWalletLabel: current.sourceWalletLabel,
      trustedRecipientId: current.trustedRecipientId || trustedRecipients[0]?.id || "",
    }));
    setSubmitError(null);
    setSubmitted(null);
    setPendingReauth(null);
    setAuthenticatorCode(createEmptyOtp());
    setReauthenticating(false);
    setStep("details");
  }

  async function handleConfirmSubmission() {
    setSubmitError(null);
    setStep("submitting");
    try {
      const submission = await transactionService.submitTransaction({
        walletProfileId: draft.sourceWalletId,
        amount: Number.parseFloat(draft.amount.replace(/,/g, "")),
        networkType: draft.network,
        recipientAddress: recipientAddressForSubmission(draft, trustedRecipients),
        transactionTimestamp: new Date(draft.timestamp).toISOString(),
      });

      if (submission.pendingReauthChallengeId) {
        setSubmitted(submission.record);
        setPendingReauth({
          record: submission.record,
          challengeId: submission.pendingReauthChallengeId,
        });
        setAuthenticatorCode(createEmptyOtp());
        setStep("review");
        return;
      }

      setSubmitted(submission.record);
      setStep("submitted");
    } catch (error) {
      setSubmitError(error instanceof Error ? error.message : "Failed to submit transaction.");
      setStep("review");
    }
  }

  async function handleCompleteReauthentication() {
<<<<<<< HEAD
    if (!pendingReauth || authenticatorCodeValue.length !== 6 || !reauthPassword || reauthenticating) return;
=======
    if (!pendingReauth || authenticatorCodeValue.length !== 6 || reauthenticating) return;
>>>>>>> origin/dev

    setSubmitError(null);
    setReauthenticating(true);
    try {
      await transactionService.approveTransaction(pendingReauth.record.id, {
        reauthChallengeId: pendingReauth.challengeId,
<<<<<<< HEAD
        password: reauthPassword,
=======
>>>>>>> origin/dev
        authenticatorCode: authenticatorCodeValue,
        remarks: draft.note || undefined,
      });
      setSubmitted({ ...pendingReauth.record, approvalStatus: "Successful" });
      setPendingReauth(null);
      setAuthenticatorCode(createEmptyOtp());
<<<<<<< HEAD
      setReauthPassword("");
=======
>>>>>>> origin/dev
      setStep("submitted");
    } catch (error) {
      const message = error instanceof Error ? error.message : "Reauthentication failed.";
      if (message === "Reauthentication failed." && pendingReauth) {
        setSubmitted({ ...pendingReauth.record, approvalStatus: "Cancelled" });
        setPendingReauth(null);
        setAuthenticatorCode(createEmptyOtp());
        setStep("submitted");
        return;
      }

      setSubmitError(message);
    } finally {
      setReauthenticating(false);
    }
  }

  async function handleCancelReauthentication() {
    if (!pendingReauth || reauthenticating) return;

    setSubmitError(null);
    setReauthenticating(true);
    try {
      await transactionService.rejectTransaction(pendingReauth.record.id, {
        reauthChallengeId: pendingReauth.challengeId,
        remarks: "Reauthentication cancelled.",
      });
      setSubmitted({ ...pendingReauth.record, approvalStatus: "Cancelled" });
      setPendingReauth(null);
      setAuthenticatorCode(createEmptyOtp());
      setStep("submitted");
    } catch (error) {
      setSubmitError(error instanceof Error ? error.message : "Unable to reject transaction.");
    } finally {
      setReauthenticating(false);
    }
  }

  return (
    <div className="submit-page">
      <div className="submit-flow">
        <SubmitProgress step={step} />

        {step === "details" && (
          <section aria-labelledby="transaction-details-title">
            <h2 id="transaction-details-title">Transaction Details</h2>
            <form className="submit-card submit-form" onSubmit={(event) => { event.preventDefault(); setStep("review"); }}>
              <label className="submit-field submit-field-full">
                <span>Source Wallet</span>
                <select
                  value={draft.sourceWalletId}
                  onChange={(event) => {
                    const wallet = wallets.find((w) => w.id === event.target.value);
                    setDraft((current) => ({ ...current, sourceWalletId: event.target.value, sourceWalletLabel: wallet?.label ?? "" }));
                  }}
                >
                  {wallets.map((wallet) => (
                    <option key={wallet.id} value={wallet.id}>{wallet.label}</option>
                  ))}
                </select>
              </label>

              <div className="submit-field submit-field-full">
                <span>Recipient Address</span>
                <div className="submit-segmented" aria-label="Recipient type">
                  <button className={draft.recipientMode === "custom" ? "active" : ""} type="button" onClick={() => setDraft((current) => ({ ...current, recipientMode: "custom" }))}>Custom Address</button>
                  <button
                    className={draft.recipientMode === "trusted" ? "active" : ""}
                    type="button"
                    onClick={() => setDraft((current) => ({
                      ...current,
                      recipientMode: "trusted",
                      trustedRecipientId: current.trustedRecipientId || trustedRecipients[0]?.id || "",
                    }))}
                  >
                    Trusted Recipient
                  </button>
                </div>
                {draft.recipientMode === "custom" ? (
                  <input value={draft.recipientAddress} onChange={(event) => updateDraft("recipientAddress", event.target.value)} placeholder="0x... or bc1q..." />
                ) : trustedRecipients.length === 0 ? (
                  <p className="muted">No trusted recipients yet.</p>
                ) : (
                  <select value={draft.trustedRecipientId} onChange={(event) => updateDraft("trustedRecipientId", event.target.value)}>
                    {trustedRecipients.map((recipient) => (
                      <option key={recipient.id} value={recipient.id}>{recipient.label} - {recipient.maskedAddress}</option>
                    ))}
                  </select>
                )}
              </div>

              <label className="submit-field">
                <span>Amount</span>
                <input value={draft.amount} onChange={(event) => updateDraft("amount", normalizeAmountInput(event.target.value))} placeholder="0.00" inputMode="decimal" />
              </label>
              <label className="submit-field">
                <span>Network</span>
                <select value={draft.network} onChange={(event) => updateDraft("network", event.target.value)}>
                  {BACKEND_NETWORKS.map((network) => (
                    <option key={network.value} value={network.value}>{network.label}</option>
                  ))}
                </select>
              </label>
              <label className="submit-field">
                <span>Timestamp</span>
                <input type="datetime-local" value={draft.timestamp} onChange={(event) => updateDraft("timestamp", event.target.value)} />
              </label>
              <label className="submit-field submit-field-full">
                <span>Note (optional)</span>
                <textarea value={draft.note} onChange={(event) => updateDraft("note", event.target.value)} placeholder="Optional note..." />
              </label>
            </form>
            <button className="submit-primary" type="button" onClick={() => setStep("review")} disabled={!draft.sourceWalletId || !draft.amount || !recipientAddressForSubmission(draft, trustedRecipients)}>
              Review Transaction <ArrowRight size={16} aria-hidden="true" />
            </button>
          </section>
        )}

        {step === "review" && (
          <section aria-labelledby="review-transaction-title">
            <h2 id="review-transaction-title">Review Transaction</h2>
            <dl className="submit-card review-list">
              <div><dt>Source Wallet</dt><dd>{draft.sourceWalletLabel}</dd></div>
              <div><dt>Recipient</dt><dd>{formatRecipient(draft, trustedRecipients)}</dd></div>
              <div><dt>Amount</dt><dd>{draft.amount}</dd></div>
              <div><dt>Network</dt><dd>{BACKEND_NETWORKS.find((n) => n.value === draft.network)?.label ?? draft.network}</dd></div>
              <div><dt>Timestamp</dt><dd>{draft.timestamp}</dd></div>
              <div><dt>Note</dt><dd>{draft.note || "None"}</dd></div>
            </dl>
            {submitError && <div className="submit-notice danger"><TriangleAlert size={16} aria-hidden="true" /> {submitError}</div>}
            {pendingReauth ? (
              <section className="submit-card transaction-reauth-card" aria-labelledby="transaction-reauth-title">
                <div className="auth-brand compact-brand">
                  <span className="brand-mark" aria-hidden="true"><Shield size={22} /></span>
                  <strong>AegisVault</strong>
                </div>
<<<<<<< HEAD
                <h2 id="transaction-reauth-title">Re-authentication required</h2>
                <p className="muted">Enter your account password and the 6-digit code from your authenticator app</p>
=======
                <h2 id="transaction-reauth-title">Two-factor verification</h2>
                <p className="muted">Enter the 6-digit code from your authenticator app</p>
>>>>>>> origin/dev
                <div className="transaction-risk-inline">
                  <TriangleAlert size={16} aria-hidden="true" />
                  <span>{pendingReauth.record.risk} Risk - reauthentication required</span>
                </div>
                <div className="code-expiry" aria-hidden="true">
                  <Clock3 size={16} />
                  <span>Code expires soon</span>
                  <i />
                </div>
                <label className="field">
<<<<<<< HEAD
                  Account password
                  <input
                    type="password"
                    autoComplete="current-password"
                    value={reauthPassword}
                    onChange={(event) => {
                      setReauthPassword(event.target.value);
                      setSubmitError(null);
                    }}
                    disabled={reauthenticating}
                  />
                </label>
                <label className="field">
=======
>>>>>>> origin/dev
                  Verification code
                  <OtpInput
                    value={authenticatorCode}
                    onChange={(next) => {
                      setAuthenticatorCode(next);
                      setSubmitError(null);
                    }}
                    disabled={reauthenticating}
                  />
                </label>
                <div className="transaction-reauth-actions">
                  <button className="secondary-button" type="button" disabled={reauthenticating} onClick={() => void handleCancelReauthentication()}>
                    Back
                  </button>
<<<<<<< HEAD
                  <button className="primary-button" type="button" disabled={authenticatorCodeValue.length !== 6 || !reauthPassword || reauthenticating} onClick={() => void handleCompleteReauthentication()}>
                    {reauthenticating ? "Verifying..." : "Verify & Approve"}
=======
                  <button className="primary-button" type="button" disabled={authenticatorCodeValue.length !== 6 || reauthenticating} onClick={() => void handleCompleteReauthentication()}>
                    {reauthenticating ? "Verifying..." : "Verify Code"}
>>>>>>> origin/dev
                  </button>
                </div>
              </section>
            ) : (
              <div className="submit-notice warning"><Info size={16} aria-hidden="true" /> Review all details carefully before submitting.</div>
            )}
            {!pendingReauth && (
              <div className="submit-actions">
                <button className="submit-secondary" type="button" onClick={() => setStep("details")}>Back</button>
                <button className="submit-primary" type="button" onClick={() => void handleConfirmSubmission()}>Confirm Submission</button>
              </div>
            )}
          </section>
        )}

        {step === "submitting" && (
          <section className="submitted-panel" aria-labelledby="submitting-title">
            <h2 id="submitting-title">Submitting Transaction...</h2>
          </section>
        )}

        {step === "submitted" && submitted && (
          <section className="submitted-panel" aria-labelledby="submitted-title">
            <span className={`success-icon compact ${submitted.approvalStatus === "Cancelled" ? "danger" : ""}`}>
              {submitted.approvalStatus === "Cancelled" ? <CircleX size={36} aria-hidden="true" /> : <Check size={36} aria-hidden="true" />}
            </span>
            <h2 id="submitted-title">{submitted.approvalStatus === "Cancelled" ? "Transaction Rejected" : "Transaction Record Submitted"}</h2>
            <p>{submitted.approvalStatus === "Cancelled" ? "The transaction was rejected because reauthentication failed." : "The record has been saved."}</p>
            <dl className="submit-card submitted-summary">
              <div><dt>Transaction Hash</dt><dd><code>{submitted.hash}</code></dd></div>
              <div><dt>Recipient</dt><dd>{submitted.recipient}</dd></div>
              <div><dt>Risk Level</dt><dd className={`risk-text ${submitted.risk.toLowerCase()}`}>{submitted.risk} Risk</dd></div>
              <div><dt>Status</dt><dd className={`status-text ${submitted.approvalStatus === "Cancelled" ? "cancelled" : "successful"}`}>{submitted.approvalStatus}</dd></div>
            </dl>
            <button className="submit-primary" type="button" onClick={resetFlow}>Submit Another</button>
          </section>
        )}
      </div>
    </div>
  );
}
<<<<<<< HEAD

type HistoryFilters = {
  walletProfileId: string;
  fromDate: string;
  toDate: string;
  riskLevel: "" | "LOW" | "MEDIUM" | "HIGH" | "CRITICAL";
};

const emptyHistoryFilters: HistoryFilters = { walletProfileId: "", fromDate: "", toDate: "", riskLevel: "" };
=======
>>>>>>> origin/dev

export function TransactionHistoryPage() {
  const [rows, setRows] = useState<TransactionRecord[]>([]);
  const [selected, setSelected] = useState<HistoryTransaction | null>(null);
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
<<<<<<< HEAD
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [filters, setFilters] = useState<HistoryFilters>(emptyHistoryFilters);
  const [appliedFilters, setAppliedFilters] = useState<HistoryFilters>(emptyHistoryFilters);
  const [walletOptions, setWalletOptions] = useState<WalletProfile[]>([]);
  useEffect(() => { void walletService.getWallets().then(setWalletOptions).catch(() => setWalletOptions([])); }, []);
  // FR-5.1: filters are applied server-side
  useEffect(() => {
    void transactionService.getTransactions({
      walletProfileId: appliedFilters.walletProfileId || undefined,
      fromDate: appliedFilters.fromDate ? new Date(appliedFilters.fromDate).toISOString() : undefined,
      toDate: appliedFilters.toDate ? new Date(`${appliedFilters.toDate}T23:59:59`).toISOString() : undefined,
      riskLevel: appliedFilters.riskLevel || undefined,
    }).then(setRows);
  }, [appliedFilters]);
=======
  useEffect(() => { void transactionService.getTransactions().then(setRows); }, []);
>>>>>>> origin/dev
  const allRows = getTransactionHistoryRows(rows);
  const filtered = allRows.filter((row) => `${row.wallet} ${row.hash} ${row.recipient}`.toLowerCase().includes(query.toLowerCase()));
  const pageSize = 5;
  const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, pageCount);
  const pagedRows = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);
<<<<<<< HEAD
  const activeFilterCount = [appliedFilters.walletProfileId, appliedFilters.fromDate, appliedFilters.toDate, appliedFilters.riskLevel].filter(Boolean).length;

  // reset pagination when search/filters change. done during render because the
  // eslint react-hooks rule rejects sync setState inside an effect
  const filterKey = `${query}|${JSON.stringify(appliedFilters)}`;
  const [prevFilterKey, setPrevFilterKey] = useState(filterKey);
  if (filterKey !== prevFilterKey) {
    setPrevFilterKey(filterKey);
    setPage(1);
  }
=======

  useEffect(() => {
    setPage(1);
  }, [query]);
>>>>>>> origin/dev

  return (
    <div className="transaction-history-page">
      <div className="history-toolbar">
        <label className="wallet-search history-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search by wallet, hash, recipient" placeholder="Search by wallet, hash, recipient..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <button className="history-filter-button" type="button" onClick={() => setFiltersOpen(true)}>
          <Filter size={18} /> Filters{activeFilterCount > 0 && ` (${activeFilterCount})`}
        </button>
      </div>
      {filtersOpen && (
        <div className="history-drawer-backdrop" role="presentation" onClick={() => setFiltersOpen(false)}>
          <aside className="transaction-drawer audit-filter-drawer" role="dialog" aria-modal="true" aria-labelledby="history-filter-title" onClick={(event) => event.stopPropagation()}>
            <div className="drawer-title-row">
              <h2 id="history-filter-title">Filters</h2>
              <button className="link-button" type="button" onClick={() => setFiltersOpen(false)}>Close</button>
            </div>
            <label className="audit-filter-field">
              <span>Wallet</span>
              <select value={filters.walletProfileId} onChange={(event) => setFilters({ ...filters, walletProfileId: event.target.value })}>
                <option value="">All wallets</option>
                {walletOptions.map((wallet) => <option key={wallet.id} value={wallet.id}>{wallet.label}</option>)}
              </select>
            </label>
            <label className="audit-filter-field">
              <span>From date</span>
              <input type="date" value={filters.fromDate} onChange={(event) => setFilters({ ...filters, fromDate: event.target.value })} />
            </label>
            <label className="audit-filter-field">
              <span>To date</span>
              <input type="date" value={filters.toDate} onChange={(event) => setFilters({ ...filters, toDate: event.target.value })} />
            </label>
            <label className="audit-filter-field">
              <span>Risk class</span>
              <select value={filters.riskLevel} onChange={(event) => setFilters({ ...filters, riskLevel: event.target.value as HistoryFilters["riskLevel"] })}>
                <option value="">All risk levels</option>
                <option value="LOW">Low</option>
                <option value="MEDIUM">Medium</option>
                <option value="HIGH">High</option>
                <option value="CRITICAL">Critical</option>
              </select>
            </label>
            <div className="audit-modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={() => { setFilters(emptyHistoryFilters); setAppliedFilters(emptyHistoryFilters); setFiltersOpen(false); }}>Clear</button>
              <button className="primary-button inline-button" type="button" onClick={() => { setAppliedFilters(filters); setFiltersOpen(false); }}>Apply</button>
            </div>
          </aside>
        </div>
      )}
      <div className="history-table-panel panel">
        <table>
          <thead><tr><th>Date</th><th>Wallet</th><th>Recipient</th><th>Amount</th><th>Network</th><th>Risk</th><th>Status</th><th>Source</th><th></th></tr></thead>
          <tbody>
            {pagedRows.map((transaction) => (
              <tr key={transaction.id}>
                <td>{transaction.fullDate}</td>
                <td>{transaction.wallet}</td>
                <td>{transaction.recipient}</td>
                <td><strong>{transaction.amount}</strong></td>
                <td>{transaction.network}</td>
                <td><DashboardRiskBadge risk={transaction.risk} /></td>
                <td><DashboardStatusBadge status={transaction.approvalStatus} /></td>
                <td>{transaction.source}</td>
                <td><button className="icon-button" type="button" aria-label={`Open ${transaction.id}`} onClick={() => setSelected(transaction)}><ExternalLink size={16} /></button></td>
              </tr>
            ))}
          </tbody>
        </table>
        <div className="history-pagination">
          <span>{filtered.length} result{filtered.length === 1 ? "" : "s"} - Page {currentPage} of {pageCount}</span>
          <div>
            <button type="button" disabled={currentPage === 1} onClick={() => setPage((value) => Math.max(1, value - 1))}><ChevronLeft size={16} /></button>
            {Array.from({ length: pageCount }, (_, index) => index + 1).map((pageNumber) => (
              <button className={pageNumber === currentPage ? "active" : ""} type="button" key={pageNumber} onClick={() => setPage(pageNumber)}>{pageNumber}</button>
            ))}
            <button type="button" disabled={currentPage === pageCount} onClick={() => setPage((value) => Math.min(pageCount, value + 1))}><ChevronRight size={16} /></button>
          </div>
        </div>
      </div>
      {selected && <TransactionDetailsDrawer transaction={selected} onClose={() => setSelected(null)} />}
    </div>
  );
}

type HistoryTransaction = TransactionRecord & { fullDate: string };

function getTransactionHistoryRows(rows: TransactionRecord[]): HistoryTransaction[] {
  return rows.map((row) => ({
    ...row,
    fullDate: row.date.replace("25 Jun", "2026-06-25").replace("24 Jun", "2026-06-24").replace(" - ", " "),
  }));
}

function TransactionDetailsDrawer({ transaction, onClose }: { transaction: HistoryTransaction; onClose: () => void }) {
  return (
    <div className="history-drawer-backdrop">
      <aside className="transaction-drawer" aria-labelledby="drawer-title">
        <div className="drawer-title-row">
          <h2 id="drawer-title">Transaction Details</h2>
          <button className="icon-button" type="button" aria-label="Close transaction details" onClick={onClose}><X size={22} /></button>
        </div>
        <div className="drawer-badge-row">
          <DashboardRiskBadge risk={transaction.risk} />
          <DashboardStatusBadge status={transaction.approvalStatus} />
          <span>Manual submission</span>
        </div>
        <dl className="drawer-detail-card">
          <div><dt>Transaction Date</dt><dd>{transaction.fullDate}</dd></div>
          <div><dt>Source Wallet</dt><dd>{transaction.wallet}</dd></div>
          <div><dt>Recipient</dt><dd>{transaction.recipient}</dd></div>
          <div><dt>Amount</dt><dd>{transaction.amount}</dd></div>
          <div><dt>Network</dt><dd>{transaction.network}</dd></div>
        </dl>
        <section className="drawer-card">
          <div className="drawer-card-head"><span>Transaction Hash</span><button type="button"><Copy size={16} /> Copy</button></div>
          <code>{transaction.hash}</code>
        </section>
        <section className="drawer-card">
          <strong>Risk Evaluation</strong>
          <DashboardRiskBadge risk={transaction.risk} />
          <p>{transaction.risk === RiskLevel.High ? "Exceeds high-value threshold; untrusted recipient" : "Transaction matches expected patterns"}</p>
        </section>
        <section className="drawer-card">
          <strong>Approval History</strong>
          <p><i /> 2026-06-25 14:25 <span>Record submitted</span></p>
        </section>
      </aside>
    </div>
  );
}

export function TransactionDetailsPage() {
  const { transactionId } = useParams();
  const [tx, setTx] = useState<TransactionRecord | null>(null);
  useEffect(() => { void transactionService.getTransaction(transactionId ?? "").then(setTx); }, [transactionId]);
  if (!tx) return <LoadingSkeleton rows={4} />;
  return <div className="admin-page"><PageSection title="Transaction Details"><dl className="detail-list wide"><dt>Hash</dt><dd>{tx.hash}</dd><dt>Wallet</dt><dd>{tx.wallet}</dd><dt>Recipient</dt><dd>{tx.recipient}</dd><dt>Risk</dt><dd><StatusBadge status={`${tx.risk} Risk`} /></dd><dt>Approval</dt><dd>{tx.approvalStatus}</dd><dt>Timeline</dt><dd>Submitted ↁEEvaluated ↁEAwaiting action</dd></dl></PageSection></div>;
}

const userRiskSettingsDefaults = {
  value: 10000,
  repeatCount: 3,
  timeWindow: 24,
};

const riskParameterCodes = {
  highValue: "HIGH_VALUE_TRANSACTION_THRESHOLD",
  repeatedCount: "REPEATED_TRANSACTION_COUNT",
  timeWindow: "REPEATED_ACTIVITY_WINDOW_HOURS",
} as const;

function readThresholdValue(thresholds: UserRiskThresholdResponse["thresholds"], parameterCode: string, key: "effectiveValue" | "systemDefaultValue" | "minValue" | "maxValue", fallback: number) {
  const threshold = thresholds.find((item) => item.parameterCode === parameterCode);
  const value = Number(threshold?.[key] ?? fallback);
  return Number.isFinite(value) ? value : fallback;
}

export function UserRiskSettingsPage() {
  const { user } = useAuth();
  const [min, setMin] = useState(1000);
  const [max, setMax] = useState(50000);
  const [repeatMin, setRepeatMin] = useState(1);
  const [repeatMax, setRepeatMax] = useState(20);
  const [timeMin, setTimeMin] = useState(1);
  const [timeMax, setTimeMax] = useState(720);
  const [defaults, setDefaults] = useState(userRiskSettingsDefaults);
  const [value, setValue] = useState(userRiskSettingsDefaults.value);
  const [repeatCount, setRepeatCount] = useState(userRiskSettingsDefaults.repeatCount);
  const [timeWindow, setTimeWindow] = useState(userRiskSettingsDefaults.timeWindow);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [saving, setSaving] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const invalid = value < min || value > max || repeatCount < repeatMin || repeatCount > repeatMax || timeWindow < timeMin || timeWindow > timeMax;

  // no-user case is derived at render instead of set inside the effect,
  // the eslint react-hooks rule rejects sync setState in effects
  const noUser = !user?.id;

  useEffect(() => {
    if (!user?.id) return;

    let active = true;

    userRiskSettingsService.getThresholds(user.id)
      .then((result) => {
        if (!active) return;

        const nextDefaults = {
          value: readThresholdValue(result.thresholds, riskParameterCodes.highValue, "systemDefaultValue", userRiskSettingsDefaults.value),
          repeatCount: readThresholdValue(result.thresholds, riskParameterCodes.repeatedCount, "systemDefaultValue", userRiskSettingsDefaults.repeatCount),
          timeWindow: readThresholdValue(result.thresholds, riskParameterCodes.timeWindow, "systemDefaultValue", userRiskSettingsDefaults.timeWindow),
        };

        setDefaults(nextDefaults);
        setValue(readThresholdValue(result.thresholds, riskParameterCodes.highValue, "effectiveValue", nextDefaults.value));
        setMin(readThresholdValue(result.thresholds, riskParameterCodes.highValue, "minValue", 1000));
        setMax(readThresholdValue(result.thresholds, riskParameterCodes.highValue, "maxValue", 50000));
        setRepeatCount(readThresholdValue(result.thresholds, riskParameterCodes.repeatedCount, "effectiveValue", nextDefaults.repeatCount));
        setRepeatMin(readThresholdValue(result.thresholds, riskParameterCodes.repeatedCount, "minValue", 1));
        setRepeatMax(readThresholdValue(result.thresholds, riskParameterCodes.repeatedCount, "maxValue", 20));
        setTimeWindow(readThresholdValue(result.thresholds, riskParameterCodes.timeWindow, "effectiveValue", nextDefaults.timeWindow));
        setTimeMin(readThresholdValue(result.thresholds, riskParameterCodes.timeWindow, "minValue", 1));
        setTimeMax(readThresholdValue(result.thresholds, riskParameterCodes.timeWindow, "maxValue", 720));
      })
      .catch(() => {
        if (active) setLoadError(true);
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [user?.id]);

  async function saveRiskSettings() {
    if (!user?.id || invalid || saving) return;
    setSaving(true);
    try {
      await userRiskSettingsService.updateThresholds(user.id, [
        { parameterCode: riskParameterCodes.highValue, thresholdValue: String(value) },
        { parameterCode: riskParameterCodes.repeatedCount, thresholdValue: String(repeatCount) },
        { parameterCode: riskParameterCodes.timeWindow, thresholdValue: String(timeWindow) },
      ]);
      setToast("Risk settings saved.");
    } catch {
      setToast("Unable to save risk settings.");
    } finally {
      setSaving(false);
    }
  }

  function resetRiskSettings() {
    setValue(defaults.value);
    setRepeatCount(defaults.repeatCount);
    setTimeWindow(defaults.timeWindow);
  }

  if (noUser || loadError) return <ErrorState title="Unable to load risk settings" />;
  if (loading) return <LoadingSkeleton rows={6} />;

  return (
    <div className="user-risk-page">
      <section className="risk-intro panel">
        <Shield size={22} />
        <div>
          <h2>Personal Risk Thresholds</h2>
          <p>These settings control how transactions are classified for your account. They operate within bounds set by your administrator. Changes require re-authentication if thresholds are significantly lowered.</p>
        </div>
      </section>
      <RiskSettingCard
        title="High-Value Transaction Threshold"
        description="Transactions above this amount will be flagged as high-value. Example: set to 5,000 USD to flag transactions over $5,000."
        label="High-value threshold"
        value={value}
        suffix="USD"
        minLabel={`${min.toLocaleString()} USD`}
        maxLabel={`Max: ${max.toLocaleString()} USD`}
        onChange={setValue}
      />
      {invalid && <p className="risk-error">One or more values are outside allowed boundaries.</p>}
      <RiskSettingCard
        title="Repeated Transaction Frequency"
        description="Flag when this many similar transactions occur within the time window. Example: 3 means flag after the 3rd similar transaction."
        label="Repeated transaction count"
        value={repeatCount}
        suffix="tx"
        minLabel={`${repeatMin} tx`}
        maxLabel={`Max: ${repeatMax} tx`}
        onChange={setRepeatCount}
      />
      <RiskSettingCard
        title="Time Window"
        description="The rolling time window for detecting repeated activity. Example: 24 hours means patterns within the last day are monitored."
        label="Activity time window"
        value={timeWindow}
        suffix="hrs"
        minLabel={`${timeMin} hrs`}
        maxLabel={`Max: ${timeMax} hrs`}
        onChange={setTimeWindow}
      />
      <section className="risk-preview panel">
        <h3>Current Configuration Preview</h3>
        <p>Transactions over <strong>${value.toLocaleString()} USD</strong> will be classified as high-value. If <strong>{repeatCount} or more</strong> similar transactions occur within <strong>{timeWindow} hours</strong>, repeated activity will be flagged.</p>
      </section>
      <div className="risk-settings-actions">
        <button className="submit-secondary" type="button" onClick={resetRiskSettings}><RotateCcw size={16} /> Reset to Defaults</button>
        <button className="submit-primary" type="button" disabled={invalid || saving} onClick={() => void saveRiskSettings()}><Save size={16} /> {saving ? "Saving..." : "Save Changes"}</button>
      </div>
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

function RiskSettingCard({ title, description, label, value, suffix, minLabel, maxLabel, onChange }: { title: string; description: string; label: string; value: number; suffix: string; minLabel: string; maxLabel: string; onChange: (value: number) => void }) {
  return (
    <section className="risk-setting-card panel">
      <div>
        <h2>{title}</h2>
        <p>{description}</p>
      </div>
      <label className="risk-value-input">
        <span className="sr-only">{label}</span>
        <input aria-label={label} value={value} onChange={(event) => onChange(Number(event.target.value))} />
        <b>{suffix}</b>
      </label>
      <div className="risk-range-labels"><span>{minLabel}</span><span>{maxLabel}</span></div>
    </section>
  );
}

function severityTone(severity: string): NotificationPageItem["severity"] {
  const value = severity.toLowerCase();
  if (value === "critical") return "critical";
  if (value === "high" || value === "medium") return "warning";
  return "info";
}

export function UserNotificationsPage() {
  const [items, setItems] = useState<NotificationPageItem[]>([]);
  const [loaded, setLoaded] = useState(false);
  const [filter, setFilter] = useState("All");
  const [toast, setToast] = useState<string | null>(null);
  // FR-5.2: notifications come from /api/notifications
  useEffect(() => {
    void notificationService.getNotifications()
      .then((list) => setItems(list.map((item) => ({
        id: item.id,
        title: item.title,
        message: item.message,
        category: item.category,
        severity: severityTone(String(item.severity)),
        timestamp: item.timestamp,
        unread: item.unread,
      }))))
      .catch(() => setItems([]))
      .finally(() => setLoaded(true));
  }, []);
  const unreadCount = items.filter((item) => item.unread).length;
  const filters = [
    { label: "All", icon: Bell, count: items.length },
    { label: "Unread", icon: Bell, count: unreadCount },
    { label: NotificationCategory.AccountSecurity, icon: Shield, count: items.filter((item) => item.category === NotificationCategory.AccountSecurity && item.unread).length },
    { label: NotificationCategory.Transactions, icon: Send, count: items.filter((item) => item.category === NotificationCategory.Transactions && item.unread).length },
    { label: NotificationCategory.WalletRecipients, icon: WalletCards, count: items.filter((item) => item.category === NotificationCategory.WalletRecipients && item.unread).length },
    { label: NotificationCategory.System, icon: Settings, count: items.filter((item) => item.category === NotificationCategory.System && item.unread).length },
  ];
  const filtered = filter === "All" ? items : filter === "Unread" ? items.filter((item) => item.unread) : items.filter((item) => item.category === filter);

  function markAll() {
    const unreadIds = items.filter((item) => item.unread).map((item) => item.id);
    setItems((current) => current.map((item) => ({ ...item, unread: false })));
    void notificationService.markAllRead(unreadIds);
    setToast("All notifications marked as read.");
  }

  function markOne(id: string) {
    setItems((current) => current.map((item) => item.id === id ? { ...item, unread: false } : item));
    void notificationService.markRead(id);
  }

  return (
    <div className="notifications-page">
      <div className="notifications-summary">
        <span>{unreadCount} unread</span>
        <button type="button" onClick={markAll}><Check size={16} /> Mark all as read</button>
      </div>
      <div className="notification-filters">
        {filters.map((item) => {
          const Icon = item.icon;
          return (
            <button className={filter === item.label ? "active" : ""} key={item.label} type="button" onClick={() => setFilter(item.label)}>
              <Icon size={15} /> {item.label} {item.count > 0 && <b>{item.count}</b>}
            </button>
          );
        })}
      </div>
      <div className="notification-page-list">
        {!loaded ? <LoadingSkeleton rows={4} /> : filtered.length ? filtered.map((item) => <NotificationPageRow item={item} key={item.id} onMarkRead={() => markOne(item.id)} />) : <EmptyState title="No notifications in this category" />}
      </div>
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

interface NotificationPageItem {
  id: string;
  title: string;
  legacyTitle?: string;
  message: string;
  category: NotificationCategory;
  severity: "critical" | "warning" | "info";
  timestamp: string;
  unread: boolean;
  actionLabel?: string;
}

function NotificationPageRow({ item, onMarkRead }: { item: NotificationPageItem; onMarkRead?: () => void }) {
  return (
    <article className={`notification-page-row ${item.severity} ${item.unread ? "unread" : ""}`}>
      <div>
        <h2>{item.unread && <i />} {item.title}{item.legacyTitle && <span className="sr-only">{item.legacyTitle}</span>}</h2>
        <p>{item.message}</p>
        <span>{item.timestamp}</span>
        {item.actionLabel && <Link to={item.category === NotificationCategory.Transactions ? "/app/transactions" : item.category === NotificationCategory.WalletRecipients ? "/app/recipients" : "/app/security"}>{item.actionLabel}</Link>}
      </div>
      <aside>
        <span>{item.severity}</span>
        {item.unread && <button className="icon-button" type="button" aria-label="Mark notification as read" onClick={onMarkRead}><Check size={16} /></button>}
      </aside>
    </article>
  );
}

export function UserSecuritySettingsPage() {
  const { user } = useAuth();
  // FR-1.4: profile card is driven by GET /api/WebPortal/me
  const [profile, setProfile] = useState<AccountProfile | null>(null);
  const [profileError, setProfileError] = useState(false);
  const [sessions, setSessions] = useState<ActiveSession[]>([]);
  const [privacy, setPrivacy] = useState<PrivacySettings>(() => settingsService.loadPrivacySettings());
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [changingPassword, setChangingPassword] = useState(false);
  const [totpModal, setTotpModal] = useState<"replace" | "backup" | null>(null);
  const [toast, setToast] = useState<string | null>(null);

  useEffect(() => {
    void settingsService.getProfile().then(setProfile).catch(() => setProfileError(true));
    void settingsService.getSessions().then(setSessions);
  }, []);

  function updatePrivacy(next: PrivacySettings) {
    setPrivacy(next);
    void settingsService.savePrivacySettings(next);
  }

  async function handleChangePassword() {
    if (!currentPassword || !newPassword || changingPassword) return;
    if (newPassword !== confirmPassword) {
      setToast("New password and confirmation do not match.");
      return;
    }
    setChangingPassword(true);
    try {
      await settingsService.changePassword(currentPassword, newPassword);
      setCurrentPassword("");
      setNewPassword("");
      setConfirmPassword("");
      setToast("Password changed successfully.");
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Password change failed.");
    } finally {
      setChangingPassword(false);
    }
  }

  const formatDate = (value: string | null | undefined) => {
    if (!value) return "-";
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleDateString();
  };

  return (
    <div className="security-settings-page">
      <SettingsSection icon={<UserRound size={19} />} title="Profile" subtitle="Your public display name and account information.">
        <div className="security-form-grid">
          <label>Display Name<input value={profile?.displayName ?? user?.displayName ?? ""} readOnly /></label>
          <label>Email Address<input value={profile?.email ?? user?.email ?? ""} disabled /><small>Email changes require identity verification.</small></label>
        </div>
        <dl className="security-inline-meta">
          <div><dt>Account Created</dt><dd>{formatDate(profile?.createdAt)}</dd></div>
          <div><dt>Status</dt><dd className="success-text">{profile?.status ?? (profileError ? "Unavailable" : "Loading...")}</dd></div>
          <div><dt>Role</dt><dd>{profile?.role === "USER" ? "Standard User" : profile?.role ?? "-"}</dd></div>
          <div><dt>Last Login</dt><dd>{formatDate(profile?.lastLoginAt)}</dd></div>
        </dl>
      </SettingsSection>

      <SettingsSection icon={<LockKeyhole size={19} />} title="Password" subtitle="Change your account password after confirming your current one.">
        <div className="security-form-grid password">
          <PasswordInput label="Current Password" value={currentPassword} onChange={setCurrentPassword} autoComplete="current-password" />
          <PasswordInput label="New Password" value={newPassword} onChange={setNewPassword} autoComplete="new-password" />
          <PasswordInput label="Confirm New Password" value={confirmPassword} onChange={setConfirmPassword} autoComplete="new-password" />
        </div>
        <p className="muted">Last changed: {formatDate(profile?.security.passwordChangedAt)}</p>
        <button className="security-primary" type="button" disabled={!currentPassword || !newPassword || !confirmPassword || changingPassword} onClick={() => void handleChangePassword()}>
          {changingPassword ? "Changing..." : "Change Password"}
        </button>
      </SettingsSection>

      <SettingsSection icon={<Shield size={19} />} title="Two-Factor Authentication" subtitle="Manage your TOTP authenticator app and backup codes.">
<<<<<<< HEAD
        <div className="authenticator-status">
          <div><strong>Authenticator App</strong><p>{profile?.security.totpEnabled ? "TOTP authentication is active and protecting your account." : "TOTP setup is pending — confirm your authenticator to finish."}</p></div>
          <WalletStatus status={profile?.security.totpEnabled ? "Active" : "Inactive"} />
=======
        <div className="authenticator-status"><div><strong>Authenticator App</strong><p>TOTP authentication is active and protecting your account.</p></div><WalletStatus status="Active" /></div>
        <div className="security-action-grid">
          <article><strong>Replace authenticator app</strong><p>Set up a new TOTP app - current codes will be invalidated.</p><button type="button">Requires re-authentication</button></article>
          <article><strong>Regenerate backup codes</strong><p>Create a new set of one-time backup codes.</p><button className="danger-text" type="button">Requires re-authentication</button></article>
>>>>>>> origin/dev
        </div>
        <div className="security-action-grid">
          <article><strong>Replace authenticator app</strong><p>Set up a new TOTP app - current codes will be invalidated.</p><button type="button" onClick={() => setTotpModal("replace")}>Replace (re-authentication required)</button></article>
          <article><strong>Regenerate backup codes</strong><p>Create a new set of one-time backup codes.</p><button className="danger-text" type="button" onClick={() => setTotpModal("backup")}>Regenerate (re-authentication required)</button></article>
        </div>
        <p className="muted">Authenticator last rotated: {formatDate(profile?.security.totpRotatedAt)}</p>
      </SettingsSection>

      <SettingsSection icon={<Eye size={19} />} title="Privacy" subtitle="Control how sensitive data is displayed across the application.">
        <div className="privacy-card">
          {Object.entries(privacy).map(([key, value]) => (
            <label className="privacy-toggle-row" key={key}>
              <span><strong>{privacyLabels[key as keyof PrivacySettings][0]}</strong><small>{privacyLabels[key as keyof PrivacySettings][1]}</small></span>
              <input type="checkbox" checked={value} onChange={(event) => updatePrivacy({ ...privacy, [key]: event.target.checked })} />
            </label>
          ))}
        </div>
        <p className="muted">Privacy Mode is useful when viewing your dashboard in a public or shared environment. Preferences are stored on this device.</p>
      </SettingsSection>

      <SettingsSection icon={<Globe2 size={19} />} title="Active Sessions" subtitle="Devices currently signed in to your account.">
        <div className="session-card-grid">
          {sessions.map((session) => <SessionCard session={{ browser: session.browser, os: session.operatingSystem, location: session.approximateLocation, time: session.lastActive, current: session.current }} key={session.id} />)}
        </div>
      </SettingsSection>

      {totpModal === "replace" && (
        <ReplaceAuthenticatorModal
          onClose={() => { setTotpModal(null); void settingsService.getProfile().then(setProfile).catch(() => undefined); }}
          onToast={setToast}
        />
      )}
      {totpModal === "backup" && <RegenerateBackupCodesModal onClose={() => setTotpModal(null)} onToast={setToast} />}
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

// FR-1.5: password re-auth, then show the new secret and confirm a code
function ReplaceAuthenticatorModal({ onClose, onToast }: { onClose: () => void; onToast: (message: string) => void }) {
  const [password, setPassword] = useState("");
  const [setup, setSetup] = useState<TotpSetupPayload | null>(null);
  const [code, setCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function requestNewSecret() {
    setBusy(true);
    setError(null);
    try {
      setSetup(await settingsService.replaceTotp(password));
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : "Password is incorrect.");
    } finally {
      setBusy(false);
    }
  }

  async function confirmNewAuthenticator() {
    setBusy(true);
    setError(null);
    try {
      await settingsService.confirmTotp(code);
      onToast("Authenticator replaced and confirmed.");
      onClose();
    } catch (confirmError) {
      setError(confirmError instanceof Error ? confirmError.message : "Invalid verification code.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onClick={onClose}>
      <section className="panel modal" role="dialog" aria-modal="true" aria-labelledby="replace-totp-title" onClick={(event) => event.stopPropagation()}>
        <h2 id="replace-totp-title">Replace Authenticator</h2>
        {!setup ? (
          <>
            <p>Confirm your password to generate a new authenticator secret. Your current authenticator codes stop working immediately after.</p>
            <label className="field">Account password
              <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Cancel</button>
              <button className="primary-button inline-button" type="button" disabled={!password || busy} onClick={() => void requestNewSecret()}>{busy ? "Verifying..." : "Continue"}</button>
            </div>
          </>
        ) : (
          <>
            <p>Add this key to your authenticator app, then enter a code from it to confirm.</p>
            <dl className="detail-list">
              <dt>Manual entry key</dt><dd><code>{setup.manualKey}</code></dd>
              <dt>otpauth URI</dt><dd><code className="mono-break">{setup.otpauthUri}</code></dd>
            </dl>
            <label className="field">Verification code
              <input inputMode="numeric" maxLength={6} value={code} onChange={(event) => setCode(event.target.value.replace(/\D/g, ""))} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Finish later</button>
              <button className="primary-button inline-button" type="button" disabled={code.length !== 6 || busy} onClick={() => void confirmNewAuthenticator()}>{busy ? "Confirming..." : "Confirm Authenticator"}</button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}

// FR-1.5 / FR-1.6: password re-auth, then show the new single-use codes
function RegenerateBackupCodesModal({ onClose, onToast }: { onClose: () => void; onToast: (message: string) => void }) {
  const [password, setPassword] = useState("");
  const [codes, setCodes] = useState<string[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function regenerate() {
    setBusy(true);
    setError(null);
    try {
      setCodes(await settingsService.regenerateBackupCodes(password));
      onToast("Backup codes regenerated. Store them securely.");
    } catch (regenerateError) {
      setError(regenerateError instanceof Error ? regenerateError.message : "Password is incorrect.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onClick={onClose}>
      <section className="panel modal" role="dialog" aria-modal="true" aria-labelledby="backup-codes-title" onClick={(event) => event.stopPropagation()}>
        <h2 id="backup-codes-title">Regenerate Backup Codes</h2>
        {!codes ? (
          <>
            <p>Confirm your password to generate a new set of single-use backup codes. Existing unused codes are invalidated.</p>
            <label className="field">Account password
              <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Cancel</button>
              <button className="primary-button inline-button" type="button" disabled={!password || busy} onClick={() => void regenerate()}>{busy ? "Generating..." : "Generate Codes"}</button>
            </div>
          </>
        ) : (
          <>
            <p>Save these codes now — each can be used once and they will not be shown again.</p>
            <ul className="backup-code-grid">
              {codes.map((backupCode) => <li key={backupCode}><code>{backupCode}</code></li>)}
            </ul>
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={() => { void navigator.clipboard?.writeText(codes.join("\n")); onToast("Backup codes copied."); }}><Copy size={15} /> Copy all</button>
              <button className="primary-button inline-button" type="button" onClick={onClose}>Done</button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}

const privacyLabels: Record<keyof PrivacySettings, [string, string]> = {
  privacyMode: ["Privacy Mode", "Hide all addresses, amounts and identifiers"],
  maskWalletAddresses: ["Mask wallet addresses", "Truncate addresses throughout the app"],
  maskTransactionAmounts: ["Mask transaction amounts", "Replace amounts with ••••"],
  maskDashboardValues: ["Mask dashboard values", "Hide summary card figures"],
};

function SettingsSection({ icon, title, subtitle, children }: { icon: ReactNode; title: string; subtitle: string; children: ReactNode }) {
  return (
    <section className="settings-section">
      <div className="settings-heading"><span>{icon}</span><div><h2>{title}</h2><p>{subtitle}</p></div></div>
      {children}
    </section>
  );
}

function PasswordInput({ label, value, onChange, autoComplete }: { label: string; value: string; onChange: (value: string) => void; autoComplete?: string }) {
  return <label>{label}<div className="security-password-field"><input type="password" autoComplete={autoComplete} value={value} onChange={(event) => onChange(event.target.value)} /><Eye size={17} /></div></label>;
}

function SessionCard({ session }: { session: { browser: string; os: string; location: string; time: string; current: boolean } }) {
  return (
    <article className="session-card">
      <div><Smartphone size={16} /><strong>{session.browser}</strong>{session.current && <span>Current</span>}</div>
      <p>{session.os}</p>
      <p>{session.location}</p>
      <footer><span>{session.time}</span>{!session.current && <button type="button">Revoke</button>}</footer>
    </article>
  );
}
