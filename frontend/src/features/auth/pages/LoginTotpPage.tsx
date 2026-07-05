import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowLeft, Shield } from "lucide-react";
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
  const lastSubmittedCode = useRef<string | null>(null);
  const codeValue = code.join("");

  async function submitCode(codeToVerify: string) {
    if (codeToVerify.length !== 6) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }
    setError(null);
    setSubmitting(true);
    lastSubmittedCode.current = codeToVerify;
    try {
      const loggedInUser = await completeTotpLogin(codeToVerify);
      const destination = loggedInUser.role === Role.Administrator ? "/admin/dashboard" : loggedInUser.role === Role.Auditor ? "/audit/overview" : "/app/dashboard";
      navigate(destination, { replace: true });
    } catch {
      setError("Unable to verify this code. Try again or use a backup code.");
    } finally {
      setSubmitting(false);
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
  }

  useEffect(() => {
    if (codeValue.length !== 6 || isSubmitting || lastSubmittedCode.current === codeValue) return;
    void submitCode(codeValue);
  }, [codeValue, isSubmitting]);

  return (
    <main className="auth-page">
      <form className="auth-card compact" onSubmit={handleSubmit} noValidate>
        <div className="auth-brand compact-brand">
          <span className="brand-mark" aria-hidden="true"><Shield size={22} /></span>
          <strong>AegisVault</strong>
        </div>
        <h1>Two-factor verification</h1>
        <p className="muted">Enter the 6-digit code from your authenticator app</p>
        <label className="field totp-field">
          Verification code
          <OtpInput value={code} onChange={(next) => { if (next.join("").length < 6) lastSubmittedCode.current = null; setCode(next); setError(null); }} disabled={isSubmitting} />
        </label>
        {isSubmitting && (
          <div className="totp-verifying" role="status" aria-live="polite">
            <span className="auth-spinner" aria-hidden="true" />
            Verifying code...
          </div>
        )}
        {error && <p className="alert" role="alert">{error}</p>}
        <div className="auth-row">
          <Link className="auth-link-muted" to="/login"><ArrowLeft size={16} /> Return to Sign In</Link>
          <Link className="auth-link-primary" to="/recover/backup-code">Use Backup Code instead</Link>
        </div>
      </form>
    </main>
  );
}
