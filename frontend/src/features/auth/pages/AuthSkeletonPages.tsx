import { useMemo, useState, type FormEvent } from "react";
import { Link, useLocation, useNavigate, useSearchParams, Navigate } from "react-router-dom";
import { Check, Download, Eye, EyeOff, ShieldAlert } from "lucide-react";
import { OtpInput } from "../../../components/auth/OtpInput";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";
import { AuthLayout } from "../../../layouts/AuthLayout";
import { ApiError } from "../../../services/apiClient";
import { authService, passwordRules } from "../../../services/authService";
import { useAuth } from "../../../state/useAuth";
import { Role } from "../../../types/domain";

export function RegisterAccountPage() {
  const navigate = useNavigate();
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [acceptedTerms, setAcceptedTerms] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const [isSubmitting, setSubmitting] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const ruleResults = useMemo(() => passwordRules.map((rule) => ({ ...rule, passed: rule.test(password) })), [password]);

<<<<<<< HEAD
  // don't derive these from `submitted` or the first submit click reads stale state
=======
  // Real validity flags — used both by handleSubmit and by the display strings below. Keeping the
  // check independent of `submitted` state avoids the classic setState-timing pitfall where
  // reading `submitted` inside the same handler that just called setSubmitted(true) still sees
  // the old value, so bad values could slip through on the first submit click.
>>>>>>> origin/dev
  const displayNameInvalid = !displayName.trim();
  const emailInvalid = !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email);
  const passwordInvalid = !ruleResults.every((rule) => rule.passed);
  const confirmInvalid = password !== confirmPassword;
  const termsInvalid = !acceptedTerms;
  const isInvalid = displayNameInvalid || emailInvalid || passwordInvalid || confirmInvalid || termsInvalid;

  const errors = {
    displayName: submitted && displayNameInvalid ? "Enter your display name." : "",
    email: submitted && emailInvalid ? "Enter a valid email address." : "",
    password: submitted && passwordInvalid ? "Use a password that meets every requirement." : "",
    confirmPassword: submitted && confirmInvalid ? "Passwords must match." : "",
    terms: submitted && termsInvalid ? "Acknowledge the security terms to continue." : "",
  };

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSubmitted(true);
    setServerError(null);
    if (isInvalid) return;
    setSubmitting(true);
    try {
      await authService.beginRegistration({ displayName, email, password });
      navigate("/register/2fa");
    } catch (err) {
      const message = err instanceof ApiError ? err.message : "Unable to create the account right now. Try again in a moment.";
      setServerError(message);
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthLayout title="Create Account" backTo="/">
      <RegistrationProgress currentStep={1} />
      <h1>Create your account</h1>
      <h2 className="auth-subheading">Account details</h2>
      <p className="muted">Set up your AegisVault account credentials.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field" htmlFor="register-name">
          Display name
          <input id="register-name" className="text-input" autoComplete="name" value={displayName} onChange={(event) => setDisplayName(event.target.value)} aria-invalid={Boolean(errors.displayName)} aria-describedby={errors.displayName ? "register-name-error" : undefined} />
          {errors.displayName && <em id="register-name-error" role="alert">{errors.displayName}</em>}
        </label>
        <label className="field" htmlFor="register-email">
          Email address
          <input id="register-email" className="text-input" type="email" autoComplete="email" placeholder="you@example.com" value={email} onChange={(event) => setEmail(event.target.value)} aria-invalid={Boolean(errors.email)} aria-describedby={errors.email ? "register-email-error" : undefined} />
          {errors.email && <em id="register-email-error" role="alert">{errors.email}</em>}
        </label>
        <label className="field" htmlFor="register-password">
          Password
          <span className="password-field">
            <input id="register-password" className="text-input" type={showPassword ? "text" : "password"} autoComplete="new-password" value={password} onChange={(event) => setPassword(event.target.value)} aria-invalid={Boolean(errors.password)} aria-describedby="password-requirements" />
            <button className="icon-button" type="button" aria-label="Show or hide password" onClick={() => setShowPassword((value) => !value)}>{showPassword ? <EyeOff size={18} /> : <Eye size={18} />}</button>
          </span>
          {errors.password && <em role="alert">{errors.password}</em>}
        </label>
        <label className="field" htmlFor="register-confirm-password">
          Confirm password
          <input id="register-confirm-password" className="text-input" type={showPassword ? "text" : "password"} autoComplete="new-password" value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} aria-invalid={Boolean(errors.confirmPassword)} aria-describedby={errors.confirmPassword ? "register-confirm-error" : undefined} />
          {errors.confirmPassword && <em id="register-confirm-error" role="alert">{errors.confirmPassword}</em>}
        </label>
        <ul className="password-checklist" id="password-requirements" aria-label="Password requirements">
          {ruleResults.map((rule) => <li key={rule.id} className={rule.passed ? "passed" : ""}><Check size={14} />{rule.label}</li>)}
        </ul>
        <label className="checkbox-row">
          <input type="checkbox" checked={acceptedTerms} onChange={(event) => setAcceptedTerms(event.target.checked)} aria-describedby={errors.terms ? "register-terms-error" : undefined} />
          I agree to the Terms of Service and Privacy Policy
        </label>
        {errors.terms && <p className="field-error" id="register-terms-error" role="alert">{errors.terms}</p>}
        {serverError && <p className="alert" role="alert">{serverError}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Creating..." : "Continue"}</button>
      </form>
      <p className="auth-switch">Already have an account? <Link to="/login">Sign In</Link></p>
    </AuthLayout>
  );
}

export function BackupCodesPageComplete() {
  const navigate = useNavigate();
  const location = useLocation();
<<<<<<< HEAD
  // codes come via router state so a refresh loses them, they can't be re-fetched (SFR-1.9)
=======
  // Codes arrive in router state from TotpSetupPage. On refresh state is lost — codes can't
  // be re-fetched (SFR-1.9: never redisplay backup codes after issuance), so we show a
  // "codes already used or refreshed" note instead. User already has an active session at
  // this point so this isn't a lockout, just a UX dead-end for that specific page.
>>>>>>> origin/dev
  const codes = ((location.state as { backupCodes?: string[] } | null)?.backupCodes) ?? [];
  const [confirmed, setConfirmed] = useState(false);
  const [copied, setCopied] = useState(false);

  async function copyAll() {
    await navigator.clipboard?.writeText(codes.join("\n"));
    setCopied(true);
  }

  function downloadCodes() {
    const blob = new Blob([codes.join("\n")], { type: "text/plain" });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = "aegisvault-backup-codes.txt";
    anchor.click();
    URL.revokeObjectURL(url);
  }

  function continueToComplete() {
    if (!confirmed) return;
    navigate("/register/complete");
  }

  const hasCodes = codes.length > 0;

  return (
    <AuthLayout title="Create Account" backTo="/register/2fa">
      <RegistrationProgress currentStep={3} />
      <h1>Save your backup codes</h1>
      <p className="muted">These one-time codes will not be displayed again. Store them somewhere safe before continuing.</p>
      <p className="submit-notice warning"><ShieldAlert size={16} /> Each code can be used once if your authenticator is unavailable.</p>
      {hasCodes && <div className="code-grid">{codes.map((code) => <code key={code}>{code}</code>)}</div>}
      {!hasCodes && <p className="alert" role="alert">Your backup codes are no longer available on this page. If you missed them, sign in and regenerate them from your account security settings.</p>}
      {hasCodes && (
        <div className="risk-actions">
          <button className="secondary-button inline-button" type="button" onClick={() => void copyAll()}>Copy All</button>
          <button className="secondary-button inline-button" type="button" onClick={downloadCodes}><Download size={16} /> Download Codes</button>
        </div>
      )}
      {copied && <p className="status-note" role="status">Backup codes copied.</p>}
      <label className="checkbox-row"><input type="checkbox" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} /> I have stored these codes safely</label>
      <button className="primary-button" type="button" disabled={!confirmed} onClick={continueToComplete}>Continue</button>
    </AuthLayout>
  );
}

export function RecoveryRequestPage() {
  const navigate = useNavigate();
  const [email, setEmail] = useState("");
  const [isSubmitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      setError("Enter a valid email address.");
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      await authService.requestPasswordReset(email);
      navigate("/recover/verify", { state: { email } });
    } catch (err) {
<<<<<<< HEAD
      // show the backend message, mainly the NFSR-6.1 429 rate-limit one
=======
      // Surface the backend message — notably the 429 "too many recovery requests" from the
      // NFSR-6.1 per-email rate limit.
>>>>>>> origin/dev
      const message = err instanceof ApiError ? err.message : "Unable to submit the request. Try again in a moment.";
      setError(message);
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthLayout title="Account Recovery" backTo="/login">
      <h1>Recover account</h1>
      <p className="muted">Enter your email address. If an account exists, a six-digit recovery code will be sent.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field" htmlFor="recover-email">Email address
          <input id="recover-email" className="text-input" type="email" autoComplete="email" placeholder="you@example.com" value={email} onChange={(event) => setEmail(event.target.value)} />
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Sending..." : "Send Recovery Code"}</button>
        <Link to="/recover/backup-code">Use backup code instead</Link>
      </form>
    </AuthLayout>
  );
}

export function RecoveryVerifyPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams] = useSearchParams();
<<<<<<< HEAD
  // email comes via router state or ?email= from the reset email link, the code is never in the URL, user types it
=======
  // Email arrives via router state (in-app flow) or ?email= (deep link from the reset email,
  // including admin-forced resets). The code is never in the URL — the user types it.
>>>>>>> origin/dev
  const email = (location.state as { email?: string } | null)?.email
    ?? searchParams.get("email")
    ?? "";
  const [code, setCode] = useState(["", "", "", "", "", ""]);
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setSubmitting] = useState(false);
  const [isResending, setResending] = useState(false);
  const [resent, setResent] = useState(false);
  const codeValue = code.join("");

  if (!email) return <Navigate to="/recover" replace />;

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (codeValue.length !== 6) {
      setError("Enter the six-digit code from your email.");
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      await authService.verifyResetCode(email, codeValue);
      navigate("/recover/reset-password", { state: { email, code: codeValue } });
    } catch {
      setError("Invalid or expired recovery code.");
    } finally {
      setSubmitting(false);
    }
  }

  async function resend() {
    setResending(true);
    setResent(false);
    try {
      await authService.requestPasswordReset(email);
      setResent(true);
    } catch {
      setError("Unable to resend right now.");
    } finally {
      setResending(false);
    }
  }

  return (
    <AuthLayout title="Account Recovery" backTo="/recover">
      <h1>Verify email OTP</h1>
      <p className="muted">Enter the six-digit recovery code sent to {email}. Codes expire in 5 minutes.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field">Email recovery code
          <OtpInput value={code} onChange={(next) => { setCode(next); setError(null); }} disabled={isSubmitting} />
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        {resent && !error && <p className="status-note" role="status">A new code has been sent.</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Verifying..." : "Verify Code"}</button>
        <button className="secondary-button" type="button" onClick={() => void resend()} disabled={isResending}>{isResending ? "Sending..." : "Resend code"}</button>
        <Link to="/recover/backup-code">Use backup code instead</Link>
      </form>
    </AuthLayout>
  );
}

<<<<<<< HEAD
// verify-reset-code takes a backup code too, so this reuses /recover/reset-password with the backup code as "code"
=======
// Recovery-flow: user forgot their password and doesn't have email access — they enter their
// email + backup code, then set a new password. verify-reset-code accepts either an email OTP
// or a backup code, so this hands off to the existing /recover/reset-password page with the
// backup code as the "code" state field.
>>>>>>> origin/dev
export function BackupCodeRecoveryPage() {
  const navigate = useNavigate();
  const [email, setEmail] = useState("");
  const [code, setCode] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      setError("Enter a valid email address.");
      return;
    }
    if (!code.trim()) {
      setError("Enter your backup code.");
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      await authService.verifyResetCode(email, code.trim().toUpperCase());
      navigate("/recover/reset-password", { state: { email, code: code.trim().toUpperCase() } });
    } catch {
      setError("Invalid or already-used backup code.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthLayout title="Account Recovery" backTo="/recover">
      <h1>Use backup code</h1>
      <p className="muted">Enter your email and a backup code you saved during 2FA setup. Each code works once.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field">Email address
          <input className="text-input" type="email" autoComplete="email" placeholder="you@example.com" value={email} onChange={(event) => setEmail(event.target.value)} />
        </label>
        <label className="field">Backup code
          <input className="text-input" autoComplete="one-time-code" placeholder="XXXXXXXXXX" value={code} onChange={(event) => setCode(event.target.value.toUpperCase())} />
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Verifying..." : "Verify Backup Code"}</button>
        <Link to="/recover">Send an email code instead</Link>
      </form>
    </AuthLayout>
  );
}

<<<<<<< HEAD
// lost-authenticator login. verify-totp accepts a backup code too, it tells them apart by shape (6-digit vs 10-char)
=======
// Login-flow: user has their password but lost their authenticator — they enter a backup code
// as an alternative to the 6-digit TOTP. Backend's verify-totp accepts both when the pending
// cookie is set, distinguishing by shape (6-digit vs 10-char). On success it swaps for a full
// session and returns the user profile just like the TOTP path.
>>>>>>> origin/dev
export function LoginBackupCodePage() {
  const { completeTotpLogin } = useAuth();
  const navigate = useNavigate();
  const [code, setCode] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!code.trim()) {
      setError("Enter your backup code.");
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      const { user } = await completeTotpLogin(code.trim().toUpperCase());
      const destination = user.role === Role.Administrator ? "/admin/dashboard"
        : user.role === Role.Auditor ? "/audit/overview"
        : "/app/dashboard";
      navigate(destination, { replace: true });
    } catch {
      setError("Invalid or already-used backup code.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthLayout title="Sign In" backTo="/login/2fa">
      <h1>Use backup code</h1>
      <p className="muted">Enter a backup code you saved when you set up two-factor authentication. Each code works once.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field">Backup code
          <input className="text-input" autoComplete="one-time-code" placeholder="XXXXXXXXXX" value={code} onChange={(event) => setCode(event.target.value.toUpperCase())} />
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Verifying..." : "Verify Backup Code"}</button>
        <Link to="/login/2fa">Use authenticator app instead</Link>
      </form>
    </AuthLayout>
  );
}

export function ResetPasswordPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const state = location.state as { email?: string; code?: string } | null;
  const email = state?.email ?? "";
  const code = state?.code ?? "";
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const [isSubmitting, setSubmitting] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const ruleResults = useMemo(() => passwordRules.map((rule) => ({ ...rule, passed: rule.test(password) })), [password]);

  if (!email || !code) return <Navigate to="/recover" replace />;

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSubmitted(true);
    setServerError(null);
    if (!ruleResults.every((rule) => rule.passed) || password !== confirmPassword) return;
    setSubmitting(true);
    try {
      await authService.resetPassword(email, code, password);
      navigate("/recover/complete", { replace: true });
    } catch (err) {
<<<<<<< HEAD
      // show the backend's message if there is one instead of always blaming the code
=======
      // Surface the backend's message when it sent one — e.g. "new password must be different
      // from your current password" — instead of always blaming the code.
>>>>>>> origin/dev
      const message = err instanceof ApiError ? err.message : "Unable to reset your password. The code may have expired — request a new one.";
      setServerError(message);
    } finally {
      setSubmitting(false);
    }
  }

  const mismatch = submitted && password !== confirmPassword ? "Passwords must match." : "";
  const missingRules = submitted && !ruleResults.every((rule) => rule.passed) ? "Use a password that meets every requirement." : "";

  return (
    <AuthLayout title="Account Recovery" backTo="/recover/verify">
      <h1>Set new password</h1>
      <p className="muted">All existing sessions will be signed out after recovery.</p>
      <form className="stack-form" onSubmit={handleSubmit} noValidate>
        <label className="field">New password
          <span className="password-field">
            <input className="text-input" aria-label="New password" type={showPassword ? "text" : "password"} autoComplete="new-password" value={password} onChange={(event) => setPassword(event.target.value)} />
            <button className="icon-button" type="button" aria-label="Show or hide password" onClick={() => setShowPassword((value) => !value)}>{showPassword ? <EyeOff size={18} /> : <Eye size={18} />}</button>
          </span>
          {missingRules && <em role="alert">{missingRules}</em>}
        </label>
        <label className="field">Confirm new password
          <input className="text-input" aria-label="Confirm new password" type={showPassword ? "text" : "password"} autoComplete="new-password" value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} />
          {mismatch && <em role="alert">{mismatch}</em>}
        </label>
        <ul className="password-checklist" aria-label="Password requirements">
          {ruleResults.map((rule) => <li key={rule.id} className={rule.passed ? "passed" : ""}><Check size={14} />{rule.label}</li>)}
        </ul>
        {serverError && <p className="alert" role="alert">{serverError}</p>}
        <button className="primary-button" type="submit" disabled={isSubmitting}>{isSubmitting ? "Resetting..." : "Reset Password"}</button>
      </form>
    </AuthLayout>
  );
}

export function RecoveryCompletePage() {
  return <AuthLayout title="Account Recovery" backTo="/login"><div className="center"><div className="success-icon compact"><Check size={28} /></div><h1>Recovery completed</h1><p className="muted">Your password was reset and existing sessions were signed out.</p><Link className="primary-button" to="/login">Return to Sign In</Link></div></AuthLayout>;
}
