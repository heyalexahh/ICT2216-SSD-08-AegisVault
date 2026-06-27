import type { ReactNode } from "react";

interface SummaryCardProps {
  label: string;
  value: string;
  detail: string;
  icon?: ReactNode;
}

export function SummaryCard({ label, value, detail, icon }: SummaryCardProps) {
  return (
    <article className="panel summary-card">
      <div style={{ display: "flex", justifyContent: "space-between", color: "var(--color-text-secondary)" }}>
        <span>{label}</span>
        {icon}
      </div>
      <strong>{value}</strong>
      <span className="muted">{detail}</span>
    </article>
  );
}
