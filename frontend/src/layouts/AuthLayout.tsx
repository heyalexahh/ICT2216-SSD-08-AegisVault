import { ArrowLeft, Shield } from "lucide-react";
import { useNavigate } from "react-router-dom";
import type { ReactNode } from "react";

export function AuthLayout({ children, title = "Create Account", backTo }: { children: ReactNode; title?: string; backTo?: string }) {
  const navigate = useNavigate();
  return (
    <main className="auth-page">
      <section className="auth-panel auth-card">
        <div className="auth-top">
          <button className="icon-button" type="button" aria-label="Go back" onClick={() => backTo ? navigate(backTo) : navigate(-1)}>
            <ArrowLeft size={21} />
          </button>
          <span className="brand-mark" aria-hidden="true">
            <Shield size={22} />
          </span>
          <strong>{title}</strong>
        </div>
        {children}
      </section>
    </main>
  );
}
