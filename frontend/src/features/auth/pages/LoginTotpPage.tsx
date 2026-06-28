import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowLeft, Clock3, Shield } from "lucide-react";
import { OtpInput } from "../../../components/auth/OtpInput";
import { useAuth } from "../../../state/useAuth";
import { Role } from "../../../types/domain";

const createEmptyOtp = () => ["", "", "", "", "", ""];

export function LoginTotpPage() {
  const { completeTotpLogin } = useAuth();
  const navigate = useNavigate();
  const [code, setCode] = useState(createEmptyOtp);
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setSubmitting] = useState(false);
  const codeValue = code.join("");

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (codeValue.length !== 6) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      const loggedInUser = await completeTotpLogin(codeValue);
      const destination = loggedInUser.role === Role.Administrator ? "/admin/dashboard" : loggedInUser.role === Role.Auditor ? "/audit/overview" : "/app/dashboard";
      navigate(destination, { replace: true });
    } catch {
      setError("Unable to verify this code. Try again or use a backup code.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <main className="auth-page">
      <form className="auth-card compact" onSubmit={handleSubmit} noValidate>
        <div className="auth-brand compact-brand">
          <span className="brand-mark" aria-hidden="true"><Shield size={22} /></span>
          <strong>AegisVault</strong>
        </div>
        <h1>Two-factor verification</h1>
        <p className="muted">Enter the 6-digit code from your authenticator app</p>
        <div className="code-expiry" aria-hidden="true">
          <Clock3 size={16} />
          <span>Code expires soon</span>
          <i />
        </div>
        <label className="field">
          Verification code
          <OtpInput value={code} onChange={(next) => { setCode(next); setError(null); }} disabled={isSubmitting} />
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Verifying..." : "Verify Code"}</button>
        <div className="auth-row">
          <Link to="/login"><ArrowLeft size={16} /> Return to Sign In</Link>
          <Link to="/recover/backup-code">Use Backup Code instead</Link>
        </div>
      </form>
    </main>
  );
}
