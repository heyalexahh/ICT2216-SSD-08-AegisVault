import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Eye, EyeOff, Shield } from "lucide-react";
import { useAuth } from "../../../state/useAuth";
import { Role } from "../../../types/domain";

export function LoginPage() {
  const { loginAs } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);
  const [showPassword, setShowPassword] = useState(false);
  const [loadingRole, setLoadingRole] = useState<Role | null>(null);
  const canPreviewRoles = import.meta.env.DEV && import.meta.env.VITE_USE_MOCK_API === "true";

  async function login(role: Role) {
    setError(null);
    setLoadingRole(role);
    await loginAs(role);
    navigate(role === Role.Administrator ? "/admin/dashboard" : role === Role.Auditor ? "/audit/overview" : "/app/dashboard");
  }

  return (
    <main className="auth-page">
      <section className="auth-panel panel" style={{ padding: 32 }}>
        <div className="auth-top" style={{ marginBottom: 24 }}>
          <span className="brand-mark">
            <Shield size={22} />
          </span>
          <strong>AegisVault</strong>
        </div>
        <h1>Sign in</h1>
        <p className="muted">Use your password and two-factor code to access AegisVault.</p>
        <label className="field">
          Email
          <input className="text-input" type="email" autoComplete="email" />
        </label>
        <label className="field">
          Password
          <span className="password-field"><input className="text-input" type={showPassword ? "text" : "password"} autoComplete="current-password" /><button type="button" className="icon-button" aria-label="Show or hide password" onClick={() => setShowPassword((value) => !value)}>{showPassword ? <EyeOff /> : <Eye />}</button></span>
        </label>
        <label className="checkbox-row"><input type="checkbox" /> Remember this browser</label>
        {error && <p className="alert">{error}</p>}
        <button className="primary-button" type="button" onClick={() => setError("Unable to sign in with the provided credentials.")}>Sign In</button>
        <div className="auth-links"><Link to="/recover">Forgot password?</Link><Link to="/register">Create account</Link><Link to="/rate-limited">View rate-limit state</Link></div>
        {canPreviewRoles && <div className="dev-preview"><strong>Development Preview</strong><p className="muted">Mock role access for frontend skeleton review only.</p><button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void login(Role.User)}>{loadingRole === Role.User ? "Loading..." : "Continue as Standard User"}</button><button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void login(Role.Administrator)}>Continue as Administrator</button><button className="secondary-button" type="button" disabled={loadingRole !== null} onClick={() => void login(Role.Auditor)}>Continue as Auditor</button></div>}
      </section>
    </main>
  );
}
