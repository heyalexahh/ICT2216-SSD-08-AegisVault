import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Eye, EyeOff, Shield } from "lucide-react";
import { ApiError } from "../../../services/apiClient";
import { useAuth } from "../../../state/useAuth";
import { Role } from "../../../types/domain";

export function LoginPage() {
  const navigate = useNavigate();
  const { beginPasswordLogin } = useAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [showPassword, setShowPassword] = useState(false);
  const [isSubmitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      setError("Enter a valid email address.");
      return;
    }
    if (!password) {
      setError("Enter your password.");
      return;
    }
    setSubmitting(true);
    try {
      const result = await beginPasswordLogin(email, password);
      if (result.totpRequired) {
        navigate("/login/2fa");
      } else if (result.mustCompleteSetup && result.user) {
        // TOTP was never enrolled (registration bailed after the account was created).
        // Pin the user to the setup page — the dashboard shouldn't be reachable until 2FA is on.
        navigate("/register/2fa", { replace: true });
      } else if (result.user) {
        const destination =
          result.user.role === Role.Administrator ? "/admin/dashboard"
          : result.user.role === Role.Auditor ? "/audit/overview"
          : "/app/dashboard";
        navigate(destination, { replace: true });
      }
    } catch (err) {
      // Backend already returns spec-appropriate wording (generic for wrong credentials,
      // specific for lockout / rate limit) — surface it instead of a fixed string.
      const message = err instanceof ApiError ? err.message : "Unable to sign in with the provided credentials.";
      setError(message);
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <main className="welcome-page login-screen">
      <section className="welcome-intro" aria-label="AegisVault security overview">
        <div className="auth-brand">
          <span className="brand-mark" aria-hidden="true">
            <Shield size={22} />
          </span>
          <strong>AegisVault</strong>
        </div>
        <div className="welcome-copy">
          <h1>Secure crypto transaction monitoring</h1>
          <p>Monitor, evaluate, and manage cryptocurrency transaction records with enterprise-grade risk analysis and audit trails.</p>
          <ul className="security-points">
            <li>End-to-end risk evaluation</li>
            <li>Multi-factor authentication</li>
            <li>Tamper-evident audit logs</li>
          </ul>
        </div>
        <p className="auth-footnote">AegisVault does not store private keys or execute blockchain transfers.</p>
      </section>

      <section className="welcome-action" aria-labelledby="login-title">
        <form className="auth-card compact" onSubmit={handleSubmit} noValidate>
          <h1 id="login-title">Sign In</h1>
          <p className="muted">Welcome back. Sign in to your secure account.</p>
          <label className="field" htmlFor="login-email">
            Email address
            <input id="login-email" className="text-input" type="email" autoComplete="email" placeholder="you@example.com" value={email} onChange={(event) => setEmail(event.target.value)} />
          </label>
          <label className="field" htmlFor="login-password">
            Password
            <span className="password-field">
              <input id="login-password" className="text-input" type={showPassword ? "text" : "password"} autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} />
              <button type="button" className="icon-button" aria-label="Show or hide password" onClick={() => setShowPassword((value) => !value)}>
                {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
              </button>
            </span>
          </label>
          <div className="auth-row">
            <label className="checkbox-row"><input type="checkbox" /> Remember this device</label>
            <Link to="/recover">Forgot password?</Link>
          </div>
          {error && <p className="alert" role="alert">{error}</p>}
          <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Signing in..." : "Sign In"}</button>
          <p className="auth-switch">Don&apos;t have an account? <Link to="/register">Create account</Link></p>
        </form>
      </section>
    </main>
  );
}
