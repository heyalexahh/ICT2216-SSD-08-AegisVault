import { Shield } from "lucide-react";
import { Link } from "react-router-dom";

export function WelcomePage() {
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
        </div>
      </section>
    </main>
  );
}
