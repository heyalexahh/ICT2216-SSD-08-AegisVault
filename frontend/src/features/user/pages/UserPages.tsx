import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { ArrowRight, ArrowUpRight, Bell, Check, CircleCheck, CircleX, Copy, Edit3, ExternalLink, Eye, Filter, Globe2, Grid2X2, Info, List, LockKeyhole, Plus, Power, RotateCcw, Save, Search, Send, Settings, Shield, Smartphone, Trash2, TriangleAlert, UserRound, WalletCards, X } from "lucide-react";
import { EmptyState, LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import { PageSection } from "../../../components/common/SkeletonPrimitives";
import { recipientService, userDashboardService, walletService } from "../../../services/appServices";
import { NotificationCategory, RiskLevel, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../../../types/domain";
import { transactionApiClient, type NetworkType as BackendNetworkType, type TransactionResponse as BackendTransactionResponse } from "../../../services/transactionApiClient";
import { StatusBadge } from "../../../components/common/StatusBadge";
import type { PrivacySettings } from "../../../services/settingsService";
import { useAuth } from "../../../state/useAuth";

export function UserDashboardPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof userDashboardService.getDashboard>> | null>(null);
  useEffect(() => { void userDashboardService.getDashboard().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={6} />;
  const primaryWallet = data.wallets[0];
  const pendingApprovals = data.transactions.filter((transaction) => transaction.approvalStatus === "Needs Approval" || transaction.approvalStatus === "Pending").length;

  return (
    <div className="user-dashboard-page">
      <section className="user-dashboard-main">
        <div className="dashboard-greeting">
          <span>Hi, Welcome back</span>
          <h2>Dashboard</h2>
        </div>

        <div className="user-metric-grid">
          <DashboardMetricCard title="Transactions This Month" value={String(data.metrics.monthTransactions)} detail="4 from last month" tone="green" />
          <DashboardMetricCard title="Pending High-Risk Reviews" value={String(data.metrics.pendingHighRisk)} detail="Require re-auth" tone="pink" />
          <DashboardMetricCard title="Active Wallets" value={String(data.metrics.activeWallets)} detail="Across 4 networks" tone="blue" srLabel="Active Wallet Profiles" />
        </div>

        <div className="user-chart-grid">
          <section className="panel user-activity-card" aria-labelledby="transaction-activity-title">
            <div className="dashboard-panel-head">
              <div>
                <h3 id="transaction-activity-title">Transaction Activity</h3>
                <p>Approvals vs. high-risk - 2026</p>
              </div>
              <span className="dashboard-chip pink">Monthly</span>
            </div>
            <div className="activity-chart" aria-label="Monthly transaction activity">
              <div className="activity-axis"><span>28</span><span>21</span><span>14</span><span>7</span><span>0</span></div>
              {[
                ["Jan", 50],
                ["Feb", 74],
                ["Mar", 45],
                ["Apr", 92],
                ["May", 120],
                ["Jun", 88],
                ["Jul", 70],
              ].map(([month, height]) => (
                <div className="activity-month" key={month}>
                  <span style={{ height: `${height}px` }} />
                  <b>{month}</b>
                </div>
              ))}
            </div>
            <div className="chart-legend"><span><i className="green-dot" />Approved</span><span><i className="pink-dot" />High Risk</span></div>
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
        <section className="quick-submit-panel" aria-labelledby="quick-submit-title">
          <div className="dashboard-panel-head">
            <h3 id="quick-submit-title">Quick Submit</h3>
            <span className="rail-icon"><Send size={18} /></span>
          </div>
          <div className="wallet-highlight">
            <span>Source Wallet</span>
            <strong>{primaryWallet.label}</strong>
            <small>{primaryWallet.maskedAddress}</small>
          </div>
          <label>Wallet<input /></label>
          <label>Recipient Address<input placeholder="0x... or bc1q..." /></label>
          <label>Amount<input placeholder="0.00" inputMode="decimal" /></label>
          <Link className="rail-submit-button" to="/app/transactions/submit">Submit</Link>
        </section>

        <section className="rail-spend-panel" aria-labelledby="spent-this-month">
          <div>
            <span id="spent-this-month">Spent This Month</span>
            <strong>22,450 <small>USD</small></strong>
          </div>
          <span className="rail-icon"><ArrowUpRight size={18} /></span>
          <div className="rail-sparkline green" aria-hidden="true" />
        </section>

        <section className="pending-card" aria-labelledby="pending-approvals-title">
          <h3 id="pending-approvals-title"><TriangleAlert size={18} /> {pendingApprovals + 1} Pending Approvals</h3>
          <p>High-risk transactions await re-authentication before they can be recorded.</p>
          <Link to="/app/transactions/submit">Review Now</Link>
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
  const className = risk === RiskLevel.High ? "high" : risk === RiskLevel.Medium ? "medium" : "low";
  return <span className={`dashboard-badge ${className}`}>{risk === RiskLevel.Low ? "Low Risk" : risk}</span>;
}

function DashboardStatusBadge({ status }: { status: TransactionRecord["approvalStatus"] }) {
  const className = status === "Needs Approval" ? "danger" : status === "Pending" ? "warning" : "success";
  return <span className={`dashboard-badge ${className}`}>{status}</span>;
}

export function WalletProfilesPage() {
  const [wallets, setWallets] = useState<WalletProfile[]>([]);
  const [query, setQuery] = useState("");
  const [view, setView] = useState<"grid" | "table">("grid");
  const [modalOpen, setModalOpen] = useState(false);
  useEffect(() => { void walletService.getWallets().then(setWallets); }, []);
  if (wallets.length === 0) return <LoadingSkeleton rows={4} />;
  const displayWallets = getWalletProfileRows(wallets);
  const filtered = displayWallets.filter((wallet) => wallet.label.toLowerCase().includes(query.toLowerCase()) || wallet.network.toLowerCase().includes(query.toLowerCase()) || wallet.address.toLowerCase().includes(query.toLowerCase()));

  return (
    <div className="wallet-profile-page">
      <div className="wallet-toolbar">
        <label className="wallet-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search wallets" placeholder="Search wallets..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <select aria-label="Network filter"><option>All networks</option><option>Ethereum</option><option>Bitcoin</option><option>Cosmos</option><option>Polygon</option></select>
        <select aria-label="Status filter"><option>All statuses</option><option>Active</option><option>Inactive</option></select>
        <div className="wallet-toolbar-spacer" />
        <div className="wallet-view-toggle" aria-label="Wallet view">
          <button className={view === "grid" ? "active" : ""} type="button" aria-label="Grid view" onClick={() => setView("grid")}><Grid2X2 size={17} /></button>
          <button className={view === "table" ? "active" : ""} type="button" aria-label="List view" onClick={() => setView("table")}><List size={18} /></button>
        </div>
        <button className="wallet-add-button" type="button" onClick={() => setModalOpen(true)}><Plus size={18} /> Add Wallet</button>
      </div>

      {filtered.length === 0 ? <EmptyState title="No wallets found" /> : view === "grid" ? <WalletProfileGrid wallets={filtered} /> : <WalletProfileTable wallets={filtered} />}
      {modalOpen && <AddWalletModal onClose={() => setModalOpen(false)} />}
    </div>
  );
}

interface WalletProfileRow {
  id: string;
  label: string;
  address: string;
  network: string;
  status: "Active" | "Inactive";
  verified: boolean;
  lastActivity: string;
}

function getWalletProfileRows(wallets: WalletProfile[]): WalletProfileRow[] {
  const rows = wallets.map((wallet) => ({
    id: wallet.id,
    label: wallet.label,
    address: wallet.id === "wal-1" ? "0x7f3a...d4e5" : wallet.id === "wal-2" ? "bc1qxy...0w1h" : wallet.id === "wal-3" ? "0x3b1d...7f8a" : "0x9e2c...f5e8",
    network: wallet.id === "wal-4" ? "Polygon" : wallet.network,
    status: wallet.status,
    verified: wallet.verificationStatus === "Verified",
    lastActivity: wallet.id === "wal-4" ? "45d ago" : wallet.lastActivity,
  }));

  return [
    ...rows.slice(0, 3),
    { id: "wal-5", label: "DeFi Wallet", address: "cosmos...0z2p", network: "Cosmos", status: "Active", verified: true, lastActivity: "2d ago" },
    rows[3],
  ];
}

function WalletProfileGrid({ wallets }: { wallets: WalletProfileRow[] }) {
  return (
    <div className="wallet-card-grid">
      {wallets.map((wallet) => (
        <article className="wallet-profile-card panel" key={wallet.id}>
          <div className="wallet-card-head">
            <div>
              <strong>{wallet.label}</strong>
              <span>{wallet.network}</span>
            </div>
            <WalletVerification verified={wallet.verified} />
          </div>
          <code>{wallet.address}</code>
          <div className="wallet-card-meta">
            <span>Last active: {wallet.lastActivity}</span>
            <WalletStatus status={wallet.status} />
          </div>
          <WalletActions active={wallet.status === "Active"} walletId={wallet.id} />
        </article>
      ))}
    </div>
  );
}

function WalletProfileTable({ wallets }: { wallets: WalletProfileRow[] }) {
  return (
    <div className="wallet-table-panel panel">
      <table>
        <thead><tr><th>Label</th><th>Address</th><th>Network</th><th>Status</th><th>Verified</th><th>Last Activity</th><th>Actions</th></tr></thead>
        <tbody>
          {wallets.map((wallet) => (
            <tr key={wallet.id}>
              <td>{wallet.label}</td>
              <td><code>{wallet.address}</code></td>
              <td>{wallet.network}</td>
              <td><WalletStatus status={wallet.status} /></td>
              <td>{wallet.verified ? <CircleCheck className="wallet-verified-icon" size={18} /> : <CircleX className="wallet-unverified-icon" size={18} />}</td>
              <td>{wallet.lastActivity}</td>
              <td><WalletActions active={wallet.status === "Active"} walletId={wallet.id} compact /></td>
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

function WalletActions({ active, walletId, compact = false }: { active: boolean; walletId: string; compact?: boolean }) {
  return (
    <div className={`wallet-actions-row ${compact ? "compact" : ""}`}>
      <button type="button"><Edit3 size={16} />{!compact && "Edit"}</button>
      <button type="button"><Power size={16} />{!compact && (active ? "Deactivate" : "Activate")}</button>
      <Link to={`/app/wallets/${walletId}`}><ExternalLink size={16} />{!compact && "Details"}</Link>
    </div>
  );
}

function AddWalletModal({ onClose }: { onClose: () => void }) {
  return (
    <div className="modal-backdrop wallet-modal-backdrop">
      <section className="wallet-modal panel" role="dialog" aria-modal="true" aria-labelledby="add-wallet-title">
        <div className="wallet-modal-head">
          <h2 id="add-wallet-title">Add Wallet Profile</h2>
          <button className="icon-button" type="button" aria-label="Close add wallet" onClick={onClose}><X size={22} /></button>
        </div>
        <form className="wallet-modal-form">
          <label>Wallet Label<input placeholder="e.g. Ledger Main" /></label>
          <label>Wallet Address<input placeholder="0x... or bc1q..." /></label>
          <label>Blockchain Network<input /></label>
          <label>Description (optional)<textarea placeholder="Notes about this wallet..." /></label>
        </form>
        <div className="wallet-modal-actions">
          <button className="submit-secondary" type="button" onClick={onClose}>Cancel</button>
          <button className="submit-primary" type="button" onClick={onClose}>Save Wallet</button>
        </div>
      </section>
    </div>
  );
}

export function WalletFormPage() {
  return <div className="admin-page"><PageSection title="Add Wallet Profile" subtitle="Never enter private keys or seed phrases."><form className="risk-section"><input className="text-input" aria-label="Wallet label" placeholder="Wallet label" /><input className="text-input" aria-label="Wallet address" placeholder="Wallet address" /><select className="text-input" aria-label="Blockchain network"><option>Ethereum</option><option>Bitcoin</option><option>Polygon</option></select><textarea className="text-input" aria-label="Description" placeholder="Optional description" /><button className="primary-button inline-button" type="button">Save Wallet</button><Link className="secondary-button inline-button" to="/app/wallets">Cancel</Link></form></PageSection></div>;
}

export function WalletDetailsPage() {
  const { walletId } = useParams();
  const [wallet, setWallet] = useState<WalletProfile | null>(null);
  const [state, setState] = useState("Generate challenge");
  useEffect(() => { void walletService.getWallet(walletId ?? "").then(setWallet); }, [walletId]);
  if (!wallet) return <LoadingSkeleton rows={4} />;
  return <div className="admin-page"><PageSection title={wallet.label} subtitle={`${wallet.network} · ${wallet.maskedAddress}`}><dl className="detail-list wide"><dt>Status</dt><dd>{wallet.status}</dd><dt>Verification</dt><dd><StatusBadge status={wallet.verificationStatus} /></dd><dt>Last activity</dt><dd>{wallet.lastActivity}</dd><dt>Description</dt><dd>{wallet.description ?? "No description"}</dd></dl><div className="risk-actions"><button className="secondary-button inline-button">Edit</button><button className="danger-button">Deactivate</button></div></PageSection><PageSection title="Wallet Ownership Verification" subtitle="Sign a server-issued challenge. Never provide a seed phrase."><div className="step-state"><strong>{state}</strong><p className="muted">States: generated, connect wallet, sign challenge, in progress, success, failed, expired.</p><button className="primary-button inline-button" onClick={() => setState("Challenge generated")}>Generate Challenge</button><button className="secondary-button inline-button" onClick={() => setState("Verification successful")}>Simulate Success</button></div></PageSection></div>;
}

export function RecipientsPage() {
  const [items, setItems] = useState<TrustedRecipient[]>([]);
  const [query, setQuery] = useState("");
  const [modal, setModal] = useState<"add" | "edit" | "remove" | null>(null);
  useEffect(() => { void recipientService.getRecipients().then(setItems); }, []);
  const recipientsRows = getTrustedRecipientRows(items);
  const filtered = recipientsRows.filter((recipient) => recipient.label.toLowerCase().includes(query.toLowerCase()) || recipient.network.toLowerCase().includes(query.toLowerCase()) || recipient.address.toLowerCase().includes(query.toLowerCase()));

  return (
    <div className="recipient-page">
      <div className="wallet-toolbar recipient-toolbar">
        <label className="wallet-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search recipients" placeholder="Search recipients..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <select aria-label="Network filter"><option>All networks</option><option>Ethereum</option><option>Bitcoin</option><option>Cosmos</option></select>
        <div className="wallet-toolbar-spacer" />
        <button className="wallet-add-button" type="button" onClick={() => setModal("add")}><Plus size={18} /> Add Recipient</button>
      </div>
      <div className="recipient-card-grid">
        {filtered.map((recipient) => (
          <article className="recipient-card panel" key={recipient.id}>
            <div className="recipient-card-head">
              <div><strong>{recipient.label}</strong><span>{recipient.network}</span></div>
              <span>Added {recipient.added}</span>
            </div>
            <code>{recipient.address}</code>
            <p>{recipient.remarks}</p>
            <div className="recipient-actions">
              <button type="button" onClick={() => setModal("edit")}><Edit3 size={16} /> Edit</button>
              <button type="button" onClick={() => setModal("remove")}><Trash2 size={16} /> Remove</button>
            </div>
          </article>
        ))}
      </div>
      {modal && <RecipientModal mode={modal} onClose={() => setModal(null)} />}
    </div>
  );
}

function RecipientModal({ mode, onClose }: { mode: "add" | "edit" | "remove"; onClose: () => void }) {
  const remove = mode === "remove";
  return (
    <div className="modal-backdrop wallet-modal-backdrop">
      <section className="wallet-modal panel" role="dialog" aria-modal="true" aria-labelledby="trusted-recipient-modal-title">
        <div className="wallet-modal-head">
          <h2 id="trusted-recipient-modal-title">{remove ? "Remove Trusted Recipient" : mode === "add" ? "Add Trusted Recipient" : "Edit Trusted Recipient"}</h2>
          <button className="icon-button" type="button" aria-label="Close trusted recipient dialog" onClick={onClose}><X size={22} /></button>
        </div>
        {remove ? <p className="alert">Future transactions to this address may be considered higher risk.</p> : (
          <form className="wallet-modal-form">
            <label>Recipient Label<input placeholder="e.g. Alice's Savings" /></label>
            <label>Wallet Address<input placeholder="0x... or bc1q..." /></label>
            <label>Blockchain Network<input /></label>
            <label>Remarks (optional)<textarea placeholder="Notes about this recipient..." /></label>
          </form>
        )}
        <div className="wallet-modal-actions">
          <button className="submit-secondary" type="button" onClick={onClose}>Cancel</button>
          <button className={remove ? "submit-primary danger" : "submit-primary"} type="button" onClick={onClose}>{remove ? "Remove" : mode === "add" ? "Continue" : "Save"}</button>
        </div>
      </section>
    </div>
  );
}

interface TrustedRecipientRow {
  id: string;
  label: string;
  network: string;
  address: string;
  remarks: string;
  added: string;
}

function getTrustedRecipientRows(items: TrustedRecipient[]): TrustedRecipientRow[] {
  return [
    { id: "tr-1", label: "Alice's Savings", network: "Ethereum", address: "0x7f3a4c...d4e5", remarks: "Personal savings wallet", added: "2026-05-10" },
    { id: "tr-2", label: "Exchange Cold Storage", network: "Bitcoin", address: "bc1qxy2k...0w1h", remarks: "Kraken cold storage", added: "2026-04-22" },
    { id: "tr-3", label: "DeFi Protocol Vault", network: "Ethereum", address: "0x3b1da8...7f8a", remarks: "Approved protocol contract", added: "2026-03-15" },
    { id: "tr-4", label: "Cosmos Hub Validator", network: "Cosmos", address: "cosmos1q...0z2p", remarks: "Staking validator", added: "2026-02-01" },
  ].concat(items.length > 10 ? [] : []);
}

// NOTE: "result" (risk evaluation) and the re-auth/approval step are
// deliberately not wired to the backend here — see transactionApiClient.ts.
type SubmitStep = "details" | "review" | "submitting" | "submitted";
type RecipientMode = "custom" | "trusted";

// Backend only supports these two networks (NetworkType enum on
// TransactionRecord) — narrower than the Ethereum/Bitcoin/Polygon options
// used elsewhere in this app for wallets/recipients. Flagging the mismatch
// rather than silently mapping one to the other.
const BACKEND_NETWORKS: BackendNetworkType[] = ["SEPOLIA", "HOLESKY"];

interface TransactionDraft {
  sourceWalletId: string;
  sourceWalletLabel: string;
  recipientMode: RecipientMode;
  recipientAddress: string;
  trustedRecipient: string;
  amount: string;
  network: BackendNetworkType;
  timestamp: string;
  transactionHash: string;
  note: string;
}

const initialTransactionDraft: TransactionDraft = {
  sourceWalletId: "",
  sourceWalletLabel: "",
  recipientMode: "custom",
  recipientAddress: "",
  trustedRecipient: "",
  amount: "",
  network: "SEPOLIA",
  timestamp: new Date().toISOString().slice(0, 16),
  transactionHash: "",
  note: "",
};

const submitSteps = [
  { id: "details", label: "Details" },
  { id: "review", label: "Review" },
  { id: "submitted", label: "Result" },
] as const;

function formatRecipient(draft: TransactionDraft) {
  return draft.recipientMode === "trusted" ? draft.trustedRecipient : draft.recipientAddress;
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
  const [draft, setDraft] = useState<TransactionDraft>(initialTransactionDraft);
  const [wallets, setWallets] = useState<WalletProfile[]>([]);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [submitted, setSubmitted] = useState<BackendTransactionResponse | null>(null);

  useEffect(() => {
    void walletService.getWallets().then((loaded) => {
      setWallets(loaded);
      if (loaded[0]) {
        setDraft((current) => ({ ...current, sourceWalletId: loaded[0].id, sourceWalletLabel: loaded[0].label }));
      }
    });
  }, []);

  function updateDraft<K extends keyof TransactionDraft>(field: K, value: TransactionDraft[K]) {
    setDraft((current) => ({ ...current, [field]: value }));
  }

  function resetFlow() {
    setDraft((current) => ({ ...initialTransactionDraft, sourceWalletId: current.sourceWalletId, sourceWalletLabel: current.sourceWalletLabel }));
    setSubmitError(null);
    setSubmitted(null);
    setStep("details");
  }

  async function handleConfirmSubmission() {
    setSubmitError(null);
    setStep("submitting");
    try {
      const amount = Number.parseFloat(draft.amount.replace(/,/g, ""));
      const response = await transactionApiClient.submitTransaction({
        walletProfileId: draft.sourceWalletId,
        amount,
        networkType: draft.network,
        transactionHash: draft.transactionHash,
        transactionTimestamp: new Date(draft.timestamp).toISOString(),
      });
      setSubmitted(response);
      setStep("submitted");
    } catch (error) {
      setSubmitError(error instanceof Error ? error.message : "Failed to submit transaction.");
      setStep("review");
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

              {/* NOTE: TransactionRecord on the backend has no recipient-address field
                  (flagged earlier against the class diagram), so this section is kept
                  for context/display only and is not sent in the submit request. */}
              <div className="submit-field submit-field-full">
                <span>Recipient Address <small className="muted">(not yet persisted by the backend)</small></span>
                <div className="submit-segmented" aria-label="Recipient type">
                  <button className={draft.recipientMode === "custom" ? "active" : ""} type="button" onClick={() => setDraft((current) => ({ ...current, recipientMode: "custom" }))}>Custom Address</button>
                  <button className={draft.recipientMode === "trusted" ? "active" : ""} type="button" onClick={() => setDraft((current) => ({ ...current, recipientMode: "trusted" }))}>Trusted Recipient</button>
                </div>
                {draft.recipientMode === "custom" ? (
                  <input value={draft.recipientAddress} onChange={(event) => updateDraft("recipientAddress", event.target.value)} placeholder="0x... or bc1q..." />
                ) : (
                  <select value={draft.trustedRecipient} onChange={(event) => updateDraft("trustedRecipient", event.target.value)}>
                    <option>Treasury Cold Wallet</option>
                    <option>Operations Wallet</option>
                    <option>Payroll Wallet</option>
                  </select>
                )}
              </div>

              <label className="submit-field">
                <span>Amount</span>
                <input value={draft.amount} onChange={(event) => updateDraft("amount", event.target.value)} placeholder="0.00" inputMode="decimal" />
              </label>
              <label className="submit-field">
                <span>Network</span>
                <select value={draft.network} onChange={(event) => updateDraft("network", event.target.value as BackendNetworkType)}>
                  {BACKEND_NETWORKS.map((network) => (
                    <option key={network} value={network}>{network}</option>
                  ))}
                </select>
              </label>
              <label className="submit-field">
                <span>Timestamp</span>
                <input type="datetime-local" value={draft.timestamp} onChange={(event) => updateDraft("timestamp", event.target.value)} />
              </label>
              <label className="submit-field submit-field-full">
                <span>Transaction Hash</span>
                <input value={draft.transactionHash} onChange={(event) => updateDraft("transactionHash", event.target.value)} placeholder="0x..." />
              </label>
              <label className="submit-field submit-field-full">
                <span>Note (optional)</span>
                <textarea value={draft.note} onChange={(event) => updateDraft("note", event.target.value)} placeholder="Optional note..." />
              </label>
            </form>
            <button className="submit-primary" type="button" onClick={() => setStep("review")} disabled={!draft.sourceWalletId || !draft.amount || !draft.transactionHash}>
              Review Transaction <ArrowRight size={16} aria-hidden="true" />
            </button>
          </section>
        )}

        {step === "review" && (
          <section aria-labelledby="review-transaction-title">
            <h2 id="review-transaction-title">Review Transaction</h2>
            <dl className="submit-card review-list">
              <div><dt>Source Wallet</dt><dd>{draft.sourceWalletLabel}</dd></div>
              <div><dt>Recipient</dt><dd>{formatRecipient(draft)}</dd></div>
              <div><dt>Amount</dt><dd>{draft.amount}</dd></div>
              <div><dt>Network</dt><dd>{draft.network}</dd></div>
              <div><dt>Timestamp</dt><dd>{draft.timestamp}</dd></div>
              <div><dt>Transaction Hash</dt><dd>{draft.transactionHash}</dd></div>
              <div><dt>Note</dt><dd>{draft.note || "None"}</dd></div>
            </dl>
            {submitError && <div className="submit-notice danger"><TriangleAlert size={16} aria-hidden="true" /> {submitError}</div>}
            <div className="submit-notice warning"><Info size={16} aria-hidden="true" /> Review all details carefully before submitting.</div>
            <div className="submit-actions">
              <button className="submit-secondary" type="button" onClick={() => setStep("details")}>Back</button>
              <button className="submit-primary" type="button" onClick={() => void handleConfirmSubmission()}>Confirm Submission</button>
            </div>
          </section>
        )}

        {step === "submitting" && (
          <section className="submitted-panel" aria-labelledby="submitting-title">
            <h2 id="submitting-title">Submitting Transaction...</h2>
          </section>
        )}

        {step === "submitted" && submitted && (
          <section className="submitted-panel" aria-labelledby="submitted-title">
            <span className="success-icon compact"><Check size={36} aria-hidden="true" /></span>
            <h2 id="submitted-title">Transaction Record Submitted</h2>
            <p>The record has been saved.</p>
            <dl className="submit-card submitted-summary">
              <div><dt>Transaction ID</dt><dd>{submitted.transactionId}</dd></div>
              <div><dt>Status</dt><dd className="risk-text low">{submitted.transactionStatus}</dd></div>
            </dl>
            <button className="submit-primary" type="button" onClick={resetFlow}>Submit Another</button>
          </section>
        )}
      </div>
    </div>
  );
}

// NOTE: history/details below call the real backend (GET /api/transactions,
// GET /api/transactions/{id}) instead of the mocked transactionService, and
// show the raw TransactionStatus rather than a computed risk/approval badge,
// since risk evaluation display is out of scope for this pass.
export function TransactionHistoryPage() {
  const [rows, setRows] = useState<BackendTransactionResponse[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [selected, setSelected] = useState<BackendTransactionResponse | null>(null);
  const [query, setQuery] = useState("");

  useEffect(() => {
    setLoading(true);
    transactionApiClient
      .getTransactionHistory()
      .then((history) => setRows(history))
      .catch((error) => setLoadError(error instanceof Error ? error.message : "Failed to load transactions."))
      .finally(() => setLoading(false));
  }, []);

  const filtered = rows.filter((row) => `${row.walletProfileId} ${row.transactionHash ?? ""}`.toLowerCase().includes(query.toLowerCase()));

  if (loading) return <LoadingSkeleton rows={6} />;

  return (
    <div className="transaction-history-page">
      <div className="history-toolbar">
        <label className="wallet-search history-search">
          <Search size={18} aria-hidden="true" />
          <input aria-label="Search by wallet or hash" placeholder="Search by wallet or hash..." value={query} onChange={(event) => setQuery(event.target.value)} />
        </label>
        <button className="history-filter-button" type="button"><Filter size={18} /> Filters</button>
      </div>
      {loadError && <div className="submit-notice danger"><TriangleAlert size={16} aria-hidden="true" /> {loadError}</div>}
      <div className="history-table-panel panel">
        <table>
          <thead><tr><th>Timestamp</th><th>Wallet</th><th>Amount</th><th>Network</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {filtered.map((transaction) => (
              <tr key={transaction.transactionId}>
                <td>{transaction.transactionTimestamp ? new Date(transaction.transactionTimestamp).toLocaleString() : "—"}</td>
                <td>{transaction.walletProfileId}</td>
                <td><strong>{transaction.amount}</strong></td>
                <td>{transaction.networkType}</td>
                <td><TransactionStatusBadge status={transaction.transactionStatus} /></td>
                <td><button className="icon-button" type="button" aria-label={`Open ${transaction.transactionId}`} onClick={() => setSelected(transaction)}><ExternalLink size={16} /></button></td>
              </tr>
            ))}
          </tbody>
        </table>
        {filtered.length === 0 && <EmptyState title="No transactions found" />}
      </div>
      {selected && <TransactionDetailsDrawer transaction={selected} onClose={() => setSelected(null)} />}
    </div>
  );
}

function TransactionStatusBadge({ status }: { status: BackendTransactionResponse["transactionStatus"] }) {
  const tone = status === "REJECTED" ? "danger" : status === "APPROVED" ? "success" : status === "HIGH_RISK" ? "danger" : status === "MEDIUM_RISK" ? "warning" : "info";
  return <span className={`dashboard-badge ${tone}`}>{status.replace("_", " ")}</span>;
}

function TransactionDetailsDrawer({ transaction, onClose }: { transaction: BackendTransactionResponse; onClose: () => void }) {
  return (
    <div className="history-drawer-backdrop">
      <aside className="transaction-drawer" aria-labelledby="drawer-title">
        <div className="drawer-title-row">
          <h2 id="drawer-title">Transaction Details</h2>
          <button className="icon-button" type="button" aria-label="Close transaction details" onClick={onClose}><X size={22} /></button>
        </div>
        <div className="drawer-badge-row">
          <TransactionStatusBadge status={transaction.transactionStatus} />
        </div>
        <dl className="drawer-detail-card">
          <div><dt>Transaction Date</dt><dd>{transaction.transactionTimestamp ? new Date(transaction.transactionTimestamp).toLocaleString() : "—"}</dd></div>
          <div><dt>Source Wallet</dt><dd>{transaction.walletProfileId}</dd></div>
          <div><dt>Amount</dt><dd>{transaction.amount}</dd></div>
          <div><dt>Network</dt><dd>{transaction.networkType}</dd></div>
        </dl>
        <section className="drawer-card">
          <div className="drawer-card-head"><span>Transaction Hash</span><button type="button"><Copy size={16} /> Copy</button></div>
          <code>{transaction.transactionHash ?? "—"}</code>
        </section>
      </aside>
    </div>
  );
}

export function TransactionDetailsPage() {
  const { transactionId } = useParams();
  const [tx, setTx] = useState<BackendTransactionResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  useEffect(() => {
    if (!transactionId) return;
    transactionApiClient
      .getTransaction(transactionId)
      .then(setTx)
      .catch((error) => setLoadError(error instanceof Error ? error.message : "Failed to load transaction."));
  }, [transactionId]);

  if (loadError) return <div className="submit-notice danger"><TriangleAlert size={16} aria-hidden="true" /> {loadError}</div>;
  if (!tx) return <LoadingSkeleton rows={4} />;

  return (
    <div className="admin-page">
      <PageSection title="Transaction Details">
        <dl className="detail-list wide">
          <dt>Hash</dt><dd>{tx.transactionHash ?? "—"}</dd>
          <dt>Wallet</dt><dd>{tx.walletProfileId}</dd>
          <dt>Amount</dt><dd>{tx.amount}</dd>
          <dt>Network</dt><dd>{tx.networkType}</dd>
          <dt>Status</dt><dd><TransactionStatusBadge status={tx.transactionStatus} /></dd>
        </dl>
      </PageSection>
    </div>
  );
}

export function UserRiskSettingsPage() {
  const [min] = useState(1000);
  const [max] = useState(50000);
  const [value, setValue] = useState(10000);
  const [repeatCount, setRepeatCount] = useState(3);
  const [timeWindow, setTimeWindow] = useState(24);
  const invalid = value < min || value > max;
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
        minLabel="1,000 USD"
        maxLabel="Max: 50,000 USD"
        onChange={setValue}
      />
      {invalid && <p className="risk-error">Value is outside allowed boundaries.</p>}
      <RiskSettingCard
        title="Repeated Transaction Frequency"
        description="Flag when this many similar transactions occur within the time window. Example: 3 means flag after the 3rd similar transaction."
        label="Repeated transaction count"
        value={repeatCount}
        suffix="tx"
        minLabel="1 tx"
        maxLabel="Max: 10 tx"
        onChange={setRepeatCount}
      />
      <RiskSettingCard
        title="Time Window"
        description="The rolling time window for detecting repeated activity. Example: 24 hours means patterns within the last day are monitored."
        label="Activity time window"
        value={timeWindow}
        suffix="hrs"
        minLabel="1 hrs"
        maxLabel="Max: 168 hrs"
        onChange={setTimeWindow}
      />
      <section className="risk-preview panel">
        <h3>Current Configuration Preview</h3>
        <p>Transactions over <strong>${value.toLocaleString()} USD</strong> will be classified as high-value. If <strong>{repeatCount} or more</strong> similar transactions occur within <strong>{timeWindow} hours</strong>, repeated activity will be flagged.</p>
      </section>
      <div className="risk-settings-actions">
        <button className="submit-secondary" type="button" onClick={() => { setValue(10000); setRepeatCount(3); setTimeWindow(24); }}><RotateCcw size={16} /> Reset to Defaults</button>
        <button className="submit-primary" type="button" disabled={invalid}><Save size={16} /> Save Changes</button>
      </div>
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

export function UserNotificationsPage() {
  const [items, setItems] = useState<NotificationPageItem[]>(notificationPageItems);
  const [filter, setFilter] = useState("All");
  const [toast, setToast] = useState<string | null>(null);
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
    setItems((current) => current.map((item) => ({ ...item, unread: false })));
    setToast("All notifications marked as read.");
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
        {filtered.length ? filtered.map((item) => <NotificationPageRow item={item} key={item.id} />) : <EmptyState title="No notifications in this category" />}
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

const notificationPageItems: NotificationPageItem[] = [
  { id: "np-1", title: "High-risk transaction approved", legacyTitle: "High-risk transaction pending", message: "Transaction record TX-2024-003 was approved after re-authentication.", category: NotificationCategory.Transactions, severity: "critical", timestamp: "2h ago", unread: true, actionLabel: "View transaction" },
  { id: "np-2", title: "New login detected", message: "A login was recorded from a Chrome browser on Windows. If this was not you, review your sessions.", category: NotificationCategory.AccountSecurity, severity: "warning", timestamp: "3h ago", unread: true, actionLabel: "Review sessions" },
  { id: "np-3", title: "Trusted recipient added", message: "A new trusted recipient was registered to your account.", category: NotificationCategory.WalletRecipients, severity: "info", timestamp: "1d ago", unread: true, actionLabel: "View recipients" },
  { id: "np-4", title: "Wallet ownership verified", message: "Ledger Main wallet ownership has been successfully verified.", category: NotificationCategory.WalletRecipients, severity: "info", timestamp: "2d ago", unread: false },
  { id: "np-5", title: "TOTP settings updated", message: "Your two-factor authentication configuration was modified. No action required if you made this change.", category: NotificationCategory.AccountSecurity, severity: "warning", timestamp: "3d ago", unread: false },
  { id: "np-6", title: "Account recovery completed", message: "A password reset was completed for your account. All previous sessions were terminated.", category: NotificationCategory.AccountSecurity, severity: "critical", timestamp: "5d ago", unread: false },
  { id: "np-7", title: "Password changed", message: "Your account password was updated successfully.", category: NotificationCategory.AccountSecurity, severity: "info", timestamp: "5d ago", unread: false },
  { id: "np-8", title: "System maintenance scheduled", message: "Planned maintenance is scheduled. No service interruption is expected.", category: NotificationCategory.System, severity: "info", timestamp: "1w ago", unread: false },
];

function NotificationPageRow({ item }: { item: NotificationPageItem }) {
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
        {item.unread && <Check size={16} />}
      </aside>
    </article>
  );
}

export function UserSecuritySettingsPage() {
  const { user } = useAuth();
  const [privacy, setPrivacy] = useState<PrivacySettings>({ privacyMode: true, maskWalletAddresses: true, maskTransactionAmounts: true, maskDashboardValues: true });
  return (
    <div className="security-settings-page">
      <SettingsSection icon={<UserRound size={19} />} title="Profile" subtitle="Your public display name and account information.">
        <div className="security-form-grid">
          <label>Display Name<input defaultValue={user?.displayName === "User" ? "A. Smith" : user?.displayName} /></label>
          <label>Email Address<input defaultValue={user?.email ?? "user@example.com"} disabled /><small>Email changes require identity verification.</small></label>
        </div>
        <dl className="security-inline-meta">
          <div><dt>Account Created</dt><dd>2026-01-15</dd></div>
          <div><dt>Status</dt><dd className="success-text">Active</dd></div>
          <div><dt>Role</dt><dd>Standard User</dd></div>
        </dl>
        <button className="security-primary" type="button">Save Changes</button>
      </SettingsSection>

      <SettingsSection icon={<LockKeyhole size={19} />} title="Password" subtitle="Change your account password. All other sessions will be signed out.">
        <div className="security-form-grid password">
          <PasswordInput label="Current Password" />
          <PasswordInput label="New Password" />
          <PasswordInput label="Confirm New Password" />
        </div>
        <button className="security-primary" type="button">Change Password</button>
      </SettingsSection>

      <SettingsSection icon={<Shield size={19} />} title="Two-Factor Authentication" subtitle="Manage your TOTP authenticator app and backup codes.">
        <div className="authenticator-status"><div><strong>Authenticator App</strong><p>TOTP authentication is active and protecting your account.</p></div><WalletStatus status="Active" /></div>
        <div className="security-action-grid">
          <article><strong>Replace authenticator app</strong><p>Set up a new TOTP app - current codes will be invalidated.</p><button type="button">Requires re-authentication →</button></article>
          <article><strong>Regenerate backup codes</strong><p>Create a new set of one-time backup codes.</p><button className="danger-text" type="button">Requires re-authentication →</button></article>
        </div>
      </SettingsSection>

      <SettingsSection icon={<Eye size={19} />} title="Privacy" subtitle="Control how sensitive data is displayed across the application.">
        <div className="privacy-card">
          {Object.entries(privacy).map(([key, value]) => (
            <label className="privacy-toggle-row" key={key}>
              <span><strong>{privacyLabels[key as keyof PrivacySettings][0]}</strong><small>{privacyLabels[key as keyof PrivacySettings][1]}</small></span>
              <input type="checkbox" checked={value} onChange={(event) => setPrivacy((current) => ({ ...current, [key]: event.target.checked }))} />
            </label>
          ))}
        </div>
        <p className="muted">Privacy Mode is useful when viewing your dashboard in a public or shared environment.</p>
      </SettingsSection>

      <SettingsSection icon={<Globe2 size={19} />} title="Active Sessions" subtitle="Devices currently signed in to your account.">
        <div className="session-card-grid">
          {securitySessions.map((session) => <SessionCard session={session} key={session.browser} />)}
        </div>
        <button className="security-danger" type="button">Revoke All Other Sessions</button>
      </SettingsSection>
    </div>
  );
}

const privacyLabels: Record<keyof PrivacySettings, [string, string]> = {
  privacyMode: ["Privacy Mode", "Hide all addresses, amounts and identifiers"],
  maskWalletAddresses: ["Mask wallet addresses", "Truncate addresses throughout the app"],
  maskTransactionAmounts: ["Mask transaction amounts", "Replace amounts with ••••"],
  maskDashboardValues: ["Mask dashboard values", "Hide summary card figures"],
};

const securitySessions = [
  { browser: "Chrome 125", os: "Windows 11", location: "London, UK (approx.)", time: "Now", current: true },
  { browser: "Safari 17", os: "macOS Sonoma", location: "Manchester, UK (approx.)", time: "2d ago", current: false },
  { browser: "Firefox 127", os: "Ubuntu 24.04", location: "London, UK (approx.)", time: "5d ago", current: false },
];

function SettingsSection({ icon, title, subtitle, children }: { icon: ReactNode; title: string; subtitle: string; children: ReactNode }) {
  return (
    <section className="settings-section">
      <div className="settings-heading"><span>{icon}</span><div><h2>{title}</h2><p>{subtitle}</p></div></div>
      {children}
    </section>
  );
}

function PasswordInput({ label }: { label: string }) {
  return <label>{label}<div className="security-password-field"><input type="password" defaultValue="password123" /><Eye size={17} /></div></label>;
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
