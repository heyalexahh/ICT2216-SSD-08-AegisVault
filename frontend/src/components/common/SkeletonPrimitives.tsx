import { Link } from "react-router-dom";
import { SeverityLevel, type AppNotification, type AuditEvent, type TransactionRecord, type WalletProfile } from "../../types/domain";
import { StatusBadge } from "./StatusBadge";

export function PageSection({ title, subtitle, children, action }: { title: string; subtitle?: string; children: React.ReactNode; action?: React.ReactNode }) {
  return (
    <section className="panel admin-card">
      <div className="panel-heading">
        <div><h2>{title}</h2>{subtitle && <p className="muted">{subtitle}</p>}</div>
        {action}
      </div>
      {children}
    </section>
  );
}

export function MiniBars({ labels }: { labels: string[] }) {
  return <div className="mini-bars" aria-hidden="true">{labels.map((label, index) => <span key={label} style={{ height: `${34 + index * 18}px` }} title={label} />)}</div>;
}

export function DonutLegend({ items }: { items: Array<[string, string]> }) {
  return <div className="legend-list">{items.map(([label, value]) => <span key={label}><i />{label}<b>{value}</b></span>)}</div>;
}

export function TransactionTable({ rows }: { rows: TransactionRecord[] }) {
  return (
    <div className="table-shell"><table><thead><tr><th>Date</th><th>Wallet</th><th>Recipient</th><th>Amount</th><th>Network</th><th>Risk</th><th>Status</th><th>Action</th></tr></thead>
      <tbody>{rows.map((tx) => <tr key={tx.id}><td>{tx.date}</td><td>{tx.wallet}</td><td>{tx.recipient}</td><td>{tx.amount}</td><td>{tx.network}</td><td><StatusBadge status={`${tx.risk} Risk`} /></td><td><StatusBadge status={tx.approvalStatus} /></td><td><Link to={`/app/transactions/${tx.id}`}>View</Link></td></tr>)}</tbody></table></div>
  );
}

export function WalletCards({ wallets }: { wallets: WalletProfile[] }) {
  return <div className="card-grid">{wallets.map((wallet) => <article className="mini-card" key={wallet.id}><strong>{wallet.label}</strong><p>{wallet.network} · {wallet.maskedAddress}</p><StatusBadge status={wallet.verificationStatus} /><span className="muted">{wallet.lastActivity}</span><Link to={`/app/wallets/${wallet.id}`}>View</Link></article>)}</div>;
}

export function NotificationList({ items, onRead }: { items: AppNotification[]; onRead?: (id: string) => void }) {
  return <div className="activity-list">{items.map((item) => <article key={item.id}><StatusBadge status={item.severity === SeverityLevel.Critical ? "Critical" : item.severity} /><div><strong>{item.title}</strong><p>{item.message}</p></div><span>{item.timestamp}{item.unread && <button className="link-button" type="button" onClick={() => onRead?.(item.id)}>Mark read</button>}</span></article>)}</div>;
}

export function AuditTable({ rows }: { rows: AuditEvent[] }) {
  return <div className="table-shell"><table><thead><tr><th>Seq</th><th>Timestamp</th><th>Actor</th><th>Role</th><th>Event Type</th><th>Category</th><th>Target</th><th>Severity</th><th>Result</th><th>Integrity Status</th><th>View</th></tr></thead><tbody>{rows.map((event) => <tr key={event.id}><td>#{event.sequence}</td><td>{event.timestamp}</td><td>{event.actor}</td><td>{event.role}</td><td>{event.eventType}</td><td>{event.category}</td><td>{event.target}</td><td><StatusBadge status={event.severity} /></td><td>{event.result}</td><td><StatusBadge status={event.chain} /></td><td><Link to={`/audit/logs/${event.id}`}>View</Link></td></tr>)}</tbody></table></div>;
}
