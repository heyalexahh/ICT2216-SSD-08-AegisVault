import { Shield } from "lucide-react";
import { Link, useNavigate } from "react-router-dom";
import { useState } from "react";
import { useAuth } from "../../../state/useAuth";
import { Role } from "../../../types/domain";

export function WelcomePage() {
  const { loginAs } = useAuth();
  const navigate = useNavigate();
  const [loadingRole, setLoadingRole] = useState<Role | null>(null);
  const [error, setError] = useState<string | null>(null);
  const canPreviewRoles = import.meta.env.DEV && import.meta.env.VITE_USE_MOCK_API === "true";

  async function preview(role: Role) {
    setError(null);
    setLoadingRole(role);
    try {
      await loginAs(role);
      navigate(role === Role.Administrator ? "/admin/dashboard" : role === Role.Auditor ? "/audit/overview" : "/app/dashboard");
    } catch {
      setError("Development preview is unavailable.");
    } finally {
      setLoadingRole(null);
    }
  }

  return (
    <main className="welcome-page">
      <section className="welcome-intro" aria-labelledby="welcome-title">
        <div className="auth-brand">
          <span className="brand-mark" aria-hidden="true">
            <Shield size={22} />
          </span>
          <strong>AegisVault</strong>
        </div>
        <div className="welcome-copy">
          <h1 id="welcome-title">Secure crypto transaction monitoring</h1>
          <p>Monitor, evaluate, and manage cryptocurrency transaction records with enterprise-grade risk analysis and audit trails.</p>
          <ul className="security-points">
            <li>End-to-end risk evaluation</li>
            <li>Multi-factor authentication</li>
            <li>Tamper-evident audit logs</li>
          </ul>
        </div>
        <p className="auth-footnote">AegisVault does not store private keys or execute blockchain transfers.</p>
      </section>

      <section className="welcome-action" aria-label="Get started">
        <div className="auth-card compact">
          <h2>Welcome</h2>
          <p className="muted">Start with a secure account or sign in to continue monitoring wallet activity.</p>
          <div className="auth-action-stack">
            <Link className="primary-button" to="/login">Sign In</Link>
            <Link className="secondary-button" to="/register">Create Account</Link>
          </div>
          {canPreviewRoles && (
            <div className="dev-preview">
              <strong>Development Preview</strong>
              <p className="muted">Mock role access for frontend skeleton review only.</p>
              {error && <p className="alert" role="alert">{error}</p>}
              <button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void preview(Role.User)}>
                {loadingRole === Role.User ? "Loading..." : "Continue as Standard User"}
              </button>
              <button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void preview(Role.Administrator)}>
                {loadingRole === Role.Administrator ? "Loading..." : "Continue as Administrator"}
              </button>
              <button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void preview(Role.Auditor)}>
                {loadingRole === Role.Auditor ? "Loading..." : "Continue as Auditor"}
              </button>
            </div>
          )}
        </div>
      </section>
    </main>
  );
}
