import { ArrowLeft, Shield } from "lucide-react";
import { useNavigate } from "react-router-dom";
import type { ReactNode } from "react";

export function AuthLayout({ children }: { children: ReactNode }) {
  const navigate = useNavigate();
  return (
    <main className="auth-page">
      <section className="auth-panel">
        <div className="auth-top">
          <button className="icon-button" type="button" aria-label="Go back" onClick={() => navigate(-1)}>
            <ArrowLeft size={21} />
          </button>
          <span className="brand-mark" aria-hidden="true">
            <Shield size={22} />
          </span>
          <strong>Create Account</strong>
        </div>
        {children}
      </section>
    </main>
  );
}
