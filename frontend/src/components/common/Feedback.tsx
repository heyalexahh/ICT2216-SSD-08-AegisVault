import type { ReactNode } from "react";
import { createPortal } from "react-dom";

export function LoadingSkeleton({ rows = 3 }: { rows?: number }) {
  return (
    <div className="skeleton-stack" aria-label="Loading">
      {Array.from({ length: rows }, (_, index) => (
        <span className="skeleton-line" key={index} />
      ))}
    </div>
  );
}

export function EmptyState({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="state-panel">
      <strong>{title}</strong>
      {children && <p className="muted">{children}</p>}
    </div>
  );
}

export function ErrorState({ title = "Unable to load data" }: { title?: string }) {
  return (
    <div className="state-panel error-state" role="alert">
      <strong>{title}</strong>
      <p>Refresh the page or try again later.</p>
    </div>
  );
}

export function Toast({ message, onDismiss }: { message: string; onDismiss: () => void }) {
  // Portal to <body> so the position:fixed toast anchors to the viewport. Rendered inline it sits
  // inside the page's transformed (.motion-page-enter) container, which becomes the containing block
  // for fixed descendants — pinning the toast to the bottom of the scrollable page instead.
  return createPortal(
    <div className="toast" role="status">
      <span>{message}</span>
      <button type="button" className="icon-button" onClick={onDismiss} aria-label="Dismiss notification">
        x
      </button>
    </div>,
    document.body,
  );
}
