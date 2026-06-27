import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { Bell, Plus, Send, Shield, WalletCards } from "lucide-react";
import { SummaryCard } from "../../../components/common/SummaryCard";
import { EmptyState, LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import { NumberField } from "../../../components/common/FormFields";
import { DonutLegend, MiniBars, NotificationList, PageSection, TransactionTable, WalletCards as WalletCardList } from "../../../components/common/SkeletonPrimitives";
import { notificationService, recipientService, transactionService, userDashboardService, walletService } from "../../../services/appServices";
import { NotificationCategory, type AppNotification, type TransactionRecord, type TrustedRecipient, type WalletProfile } from "../../../types/domain";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { settingsService, type ActiveSession, type PrivacySettings } from "../../../services/settingsService";
import { useAuth } from "../../../state/useAuth";

export function UserDashboardPage() {
  const [data, setData] = useState<Awaited<ReturnType<typeof userDashboardService.getDashboard>> | null>(null);
  useEffect(() => { void userDashboardService.getDashboard().then(setData); }, []);
  if (!data) return <LoadingSkeleton rows={6} />;
  return (
    <div className="admin-page">
      <div className="dashboard-grid"><SummaryCard label="Active Wallet Profiles" value={String(data.metrics.activeWallets)} detail="Verified and active" icon={<WalletCards />} /><SummaryCard label="Trusted Recipients" value={String(data.metrics.trustedRecipients)} detail="Across networks" icon={<Shield />} /><SummaryCard label="Transactions This Month" value={String(data.metrics.monthTransactions)} detail="+4 from last month" icon={<Send />} /><SummaryCard label="Pending High-Risk Reviews" value={String(data.metrics.pendingHighRisk)} detail="Require re-auth" icon={<Bell />} /></div>
      <div className="admin-dashboard-layout"><PageSection title="Transaction Activity" subtitle="Approvals vs high-risk records"><MiniBars labels={["Jan", "Feb", "Mar", "Apr", "May", "Jun"]} /><p className="sr-only">Transaction activity has increased gradually this month.</p></PageSection><PageSection title="Risk Distribution" subtitle="All-time classification"><DonutLegend items={[["Low Risk", "62%"], ["Medium Risk", "27%"], ["High Risk", "11%"]]} /></PageSection></div>
      <PageSection title="Recent Transactions" action={<Link to="/app/transactions">View all</Link>}><TransactionTable rows={data.transactions} /></PageSection>
      <div className="admin-dashboard-layout two"><PageSection title="Wallet Overview"><WalletCardList wallets={data.wallets.slice(0, 3)} /></PageSection><PageSection title="Security Alerts"><NotificationList items={data.alerts} /></PageSection></div>
      <PageSection title="Quick Actions"><div className="quick-actions"><Link to="/app/wallets/new">Add Wallet</Link><Link to="/app/recipients">Add Trusted Recipient</Link><Link to="/app/transactions/submit">Submit Transaction</Link><Link to="/app/transactions">Transaction History</Link></div></PageSection>
    </div>
  );
}

export function WalletProfilesPage() {
  const [wallets, setWallets] = useState<WalletProfile[]>([]);
  const [query, setQuery] = useState("");
  const [view, setView] = useState<"grid" | "table">("grid");
  useEffect(() => { void walletService.getWallets().then(setWallets); }, []);
  const filtered = wallets.filter((wallet) => wallet.label.toLowerCase().includes(query.toLowerCase()) || wallet.network.toLowerCase().includes(query.toLowerCase()));
  return <div className="admin-page"><div className="filter-bar"><input className="text-input" aria-label="Search wallets" placeholder="Search wallets" value={query} onChange={(e) => setQuery(e.target.value)} /><select aria-label="Network filter"><option>All networks</option><option>Ethereum</option><option>Bitcoin</option></select><select aria-label="Status filter"><option>All statuses</option><option>Active</option><option>Inactive</option></select><select aria-label="Verification filter"><option>All verification</option><option>Verified</option><option>Unverified</option></select><button className="secondary-button inline-button" onClick={() => setView(view === "grid" ? "table" : "grid")}>{view === "grid" ? "Table" : "Grid"} view</button><Link className="primary-button inline-button" to="/app/wallets/new"><Plus size={16} /> Add Wallet</Link></div>{filtered.length === 0 ? <EmptyState title="No wallets found" /> : view === "grid" ? <WalletCardList wallets={filtered} /> : <PageSection title="Wallet Profiles"><table><tbody>{filtered.map((w) => <tr key={w.id}><td>{w.label}</td><td>{w.maskedAddress}</td><td>{w.network}</td><td><StatusBadge status={w.verificationStatus} /></td><td><Link to={`/app/wallets/${w.id}`}>View</Link></td></tr>)}</tbody></table></PageSection>}</div>;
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
  const [modal, setModal] = useState<"add" | "edit" | "remove" | null>(null);
  useEffect(() => { void recipientService.getRecipients().then(setItems); }, []);
  return <div className="admin-page"><div className="filter-bar"><input className="text-input" aria-label="Search recipients" placeholder="Search recipients" /><select aria-label="Network filter"><option>All networks</option></select><button className="primary-button inline-button" onClick={() => setModal("add")}>Add Recipient</button></div><PageSection title="Trusted Recipients"><table><thead><tr><th>Label</th><th>Address</th><th>Network</th><th>Date Added</th><th>Remarks</th><th>Actions</th></tr></thead><tbody>{items.map((r) => <tr key={r.id}><td>{r.label}</td><td>{r.maskedAddress}</td><td>{r.network}</td><td>{r.dateAdded}</td><td>{r.remarks}</td><td><button className="link-button" onClick={() => setModal("edit")}>Edit</button><button className="link-button danger-text" onClick={() => setModal("remove")}>Remove</button></td></tr>)}</tbody></table></PageSection>{modal && <RecipientModal mode={modal} onClose={() => setModal(null)} />}</div>;
}

function RecipientModal({ mode, onClose }: { mode: "add" | "edit" | "remove"; onClose: () => void }) {
  const remove = mode === "remove";
  return <div className="modal-backdrop"><section className="modal panel" role="dialog" aria-modal="true"><h2>{remove ? "Remove Trusted Recipient" : mode === "add" ? "Add Trusted Recipient" : "Edit Trusted Recipient"}</h2>{remove ? <p className="alert">Future transactions to this address may be considered higher risk.</p> : <form className="stack-form"><input className="text-input" aria-label="Recipient label" placeholder="Recipient label" /><input className="text-input" aria-label="Wallet address" placeholder="Wallet address" /><select className="text-input" aria-label="Network"><option>Ethereum</option><option>Bitcoin</option></select><textarea className="text-input" aria-label="Remarks" placeholder="Remarks" /></form>}<div className="modal-actions"><button className="secondary-button inline-button" onClick={onClose}>Cancel</button><button className={remove ? "danger-button" : "primary-button inline-button"} onClick={onClose}>{remove ? "Remove" : "Save"}</button></div></section></div>;
}

export function SubmitTransactionPage() {
  const [step, setStep] = useState(1);
  const [result, setResult] = useState<Awaited<ReturnType<typeof transactionService.evaluate>> | null>(null);
  return <div className="admin-page"><PageSection title="Submit Transaction" subtitle={`Step ${step} of 3`}>{step === 1 && <form className="risk-section"><select className="text-input" aria-label="Source wallet"><option>Ledger Main</option></select><input className="text-input" aria-label="Recipient address" placeholder="Recipient address" /><select className="text-input" aria-label="Trusted recipient"><option>Select trusted recipient</option></select><input className="text-input" aria-label="Amount" placeholder="Amount" /><input className="text-input" aria-label="Asset" placeholder="Asset" /><select className="text-input" aria-label="Network"><option>Ethereum</option></select><input className="text-input" aria-label="Timestamp" type="datetime-local" /><input className="text-input" aria-label="Transaction hash" placeholder="Transaction hash" /><button className="primary-button inline-button" type="button" onClick={() => setStep(2)}>Review Transaction</button></form>}{step === 2 && <div><dl className="detail-list wide"><dt>Source wallet</dt><dd>Ledger Main</dd><dt>Recipient</dt><dd>0x9e2c...b3a1</dd><dt>Trusted status</dt><dd>Unknown</dd><dt>Amount</dt><dd>15,000 USDC</dd></dl><div className="risk-actions"><button className="secondary-button inline-button" onClick={() => setStep(1)}>Back</button><button className="primary-button inline-button" onClick={() => { setStep(3); void transactionService.evaluate().then(setResult); }}>Confirm Submission</button></div></div>}{step === 3 && (!result ? <LoadingSkeleton rows={3} /> : <div><StatusBadge status={`${result.risk} Risk`} /><h2>Risk score {result.score}</h2><ul>{result.rules.map((rule) => <li key={rule}>{rule}</li>)}</ul><p>{result.explanation}</p><button className="primary-button inline-button">Approve Transaction Record</button><button className="secondary-button inline-button">High-Risk Re-Authentication</button></div>)}</PageSection></div>;
}

export function TransactionHistoryPage() {
  const [rows, setRows] = useState<TransactionRecord[]>([]);
  useEffect(() => { void transactionService.getTransactions().then(setRows); }, []);
  return <div className="admin-page"><div className="filter-bar"><input className="text-input" aria-label="Search by transaction hash" placeholder="Search by transaction hash" /><select aria-label="Wallet filter"><option>All wallets</option></select><select aria-label="Risk filter"><option>All risk levels</option></select><select aria-label="Approval status filter"><option>All statuses</option></select></div><PageSection title="Transaction History"><TransactionTable rows={rows} /></PageSection></div>;
}

export function TransactionDetailsPage() {
  const { transactionId } = useParams();
  const [tx, setTx] = useState<TransactionRecord | null>(null);
  useEffect(() => { void transactionService.getTransaction(transactionId ?? "").then(setTx); }, [transactionId]);
  if (!tx) return <LoadingSkeleton rows={4} />;
  return <div className="admin-page"><PageSection title="Transaction Details"><dl className="detail-list wide"><dt>Hash</dt><dd>{tx.hash}</dd><dt>Wallet</dt><dd>{tx.wallet}</dd><dt>Recipient</dt><dd>{tx.recipient}</dd><dt>Risk</dt><dd><StatusBadge status={`${tx.risk} Risk`} /></dd><dt>Approval</dt><dd>{tx.approvalStatus}</dd><dt>Timeline</dt><dd>Submitted → Evaluated → Awaiting action</dd></dl></PageSection></div>;
}

export function UserRiskSettingsPage() {
  const [min] = useState(1000);
  const [max] = useState(50000);
  const [value, setValue] = useState(10000);
  const invalid = value < min || value > max;
  return <div className="admin-page"><PageSection title="Risk Settings" subtitle="Values must remain within administrator-defined boundaries."><NumberField label="High-value threshold" value={value} suffix="USD" error={invalid ? "Value is outside allowed boundaries." : undefined} onChange={setValue} /><NumberField label="Repeated transaction count" value={3} suffix="tx" onChange={() => undefined} /><NumberField label="Activity time window" value={24} suffix="hrs" onChange={() => undefined} /><p className="muted">Allowed range: ${min.toLocaleString()} - ${max.toLocaleString()} USD. Current system default: $10,000 USD.</p><div className="risk-actions"><button className="secondary-button inline-button" onClick={() => setValue(10000)}>Reset to defaults</button><button className="primary-button inline-button" disabled={invalid}>Review & Save</button></div></PageSection></div>;
}

export function UserNotificationsPage() {
  const [items, setItems] = useState<AppNotification[]>([]);
  const [filter, setFilter] = useState("All");
  const [toast, setToast] = useState<string | null>(null);
  useEffect(() => { void notificationService.getNotifications().then(setItems); }, []);
  const filtered = filter === "All" ? items : filter === "Unread" ? items.filter((n) => n.unread) : items.filter((n) => n.category === filter);
  async function markAll() { await notificationService.markAllRead(); setItems(await notificationService.getNotifications()); setToast("All notifications marked as read."); }
  return <div className="admin-page"><div className="filter-tabs">{["All", "Unread", ...Object.values(NotificationCategory)].map((tab) => <button className={filter === tab ? "active" : ""} key={tab} onClick={() => setFilter(tab)}>{tab}</button>)}<button className="secondary-button inline-button" onClick={() => void markAll()}>Mark all as read ({items.filter((n) => n.unread).length})</button></div>{filtered.length ? <PageSection title="Notifications"><NotificationList items={filtered} onRead={(id) => void notificationService.markRead(id).then(() => notificationService.getNotifications().then(setItems))} /></PageSection> : <EmptyState title="No notifications in this category" />}{toast && <Toast message={toast} onDismiss={() => setToast(null)} />}</div>;
}

export function UserSecuritySettingsPage() {
  const { user } = useAuth();
  const [sessions, setSessions] = useState<ActiveSession[]>([]);
  const [privacy, setPrivacy] = useState<PrivacySettings>({ privacyMode: true, maskWalletAddresses: true, maskTransactionAmounts: true, maskDashboardValues: true });
  useEffect(() => { void settingsService.getSessions().then(setSessions); }, []);
  return <div className="admin-page settings-page"><PageSection title="Profile"><dl className="detail-list wide"><dt>Display name</dt><dd>{user?.displayName}</dd><dt>Email</dt><dd>{user?.email}</dd><dt>Status</dt><dd>{user && <StatusBadge status={user.status} />}</dd><dt>Role</dt><dd>{user?.role}</dd></dl></PageSection><PageSection title="Password"><form className="risk-section"><input className="text-input" aria-label="Current password" type="password" placeholder="Current password" /><input className="text-input" aria-label="New password" type="password" placeholder="New password" /><input className="text-input" aria-label="Confirm new password" type="password" placeholder="Confirm new password" /><button className="primary-button inline-button" type="button">Change Password</button></form></PageSection><PageSection title="Two-Factor Authentication"><p className="muted">TOTP is enabled. Re-authentication is required to replace authenticator apps or regenerate backup codes.</p><button className="secondary-button inline-button">Replace authenticator</button><button className="secondary-button inline-button">Regenerate backup codes</button></PageSection><PageSection title="Privacy">{Object.entries(privacy).map(([key, value]) => <label className="checkbox-row" key={key}><input type="checkbox" checked={value} onChange={(e) => setPrivacy((current) => ({ ...current, [key]: e.target.checked }))} />{key.replace(/([A-Z])/g, " $1")}</label>)}</PageSection><PageSection title="Active Sessions"><table><tbody>{sessions.map((session) => <tr key={session.id}><td>{session.browser}</td><td>{session.operatingSystem}</td><td>{session.approximateLocation}</td><td>{session.lastActive}</td><td>{session.current ? "Current session" : <button className="link-button">Revoke</button>}</td></tr>)}</tbody></table><button className="danger-button">Revoke all other sessions</button></PageSection></div>;
}
