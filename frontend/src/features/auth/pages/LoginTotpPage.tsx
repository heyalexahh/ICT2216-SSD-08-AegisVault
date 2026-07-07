import { useCallback, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowLeft, Loader2, Shield } from "lucide-react";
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

  const submitCode = useCallback(async (value = codeValue) => {
    if (value.length !== 6) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }
    if (isSubmitting || lastSubmittedCode.current === value) return;
    lastSubmittedCode.current = value;
    setError(null);
    setSubmitting(true);
    try {
      const { user } = await completeTotpLogin(value);
      const destination = user.role === Role.Administrator ? "/admin/dashboard" : user.role === Role.Auditor ? "/audit/overview" : "/app/dashboard";
      navigate(destination, { replace: true });
    } catch {
      setError("Unable to verify this code. Try again or use a backup code.");
    } finally {
      setSubmitting(false);
    }
  }, [codeValue, completeTotpLogin, isSubmitting, navigate]);

  function handleCodeChange(next: string[]) {
    const nextValue = next.join("");
    setCode(next);
    setError(null);

    if (nextValue.length !== 6) {
      lastSubmittedCode.current = null;
      return;
    }

    void submitCode(nextValue);
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void submitCode();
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
        <label className="field totp-code-field">
          Verification code
          <OtpInput value={code} onChange={handleCodeChange} disabled={isSubmitting} />
        </label>
        {isSubmitting && <div className="totp-loading" role="status" aria-live="polite"><Loader2 size={18} /> Verifying code...</div>}
        {error && <p className="alert" role="alert">{error}</p>}
        <div className="auth-row totp-footer-links">
          <Link className="muted-auth-link" to="/login"><ArrowLeft size={16} /> Return to Sign In</Link>
          <Link className="primary-auth-link" to="/login/backup-code">Use Backup Code instead</Link>
        </div>
      </form>
    </main>
  );
}
