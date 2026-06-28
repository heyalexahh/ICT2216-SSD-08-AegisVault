import { useEffect, useMemo, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Check, Download, Eye, EyeOff, ShieldAlert } from "lucide-react";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";
import { AuthLayout } from "../../../layouts/AuthLayout";
import { authService, passwordRules } from "../../../services/authService";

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
  const errors = {
    displayName: submitted && !displayName.trim() ? "Enter your display name." : "",
    email: submitted && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email) ? "Enter a valid email address." : "",
    password: submitted && !ruleResults.every((rule) => rule.passed) ? "Use a password that meets every requirement." : "",
    confirmPassword: submitted && password !== confirmPassword ? "Passwords must match." : "",
    terms: submitted && !acceptedTerms ? "Acknowledge the security terms to continue." : "",
  };

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSubmitted(true);
    setServerError(null);
    if (Object.values(errors).some(Boolean) || !displayName.trim() || !acceptedTerms || password !== confirmPassword) return;
    setSubmitting(true);
    try {
      await authService.beginRegistration({ displayName, email, password });
      navigate("/register/2fa");
    } catch {
      setServerError("Unable to create the account right now. Try again in a moment.");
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
  const [codes, setCodes] = useState<string[]>([]);
  const [confirmed, setConfirmed] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    let mounted = true;
    void authService.getRegistrationBackupCodes().then((next) => {
      if (mounted) setCodes(next);
    }).catch(() => {
      if (mounted) setError("Complete two-factor setup before viewing backup codes.");
    });
    return () => {
      mounted = false;
      authService.clearRegistrationBackupCodes();
    };
  }, []);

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

  async function continueToComplete() {
    if (!confirmed) return;
    await authService.completeRegistration();
    navigate("/register/complete");
  }

  return (
    <AuthLayout title="Create Account" backTo="/register/2fa">
      <RegistrationProgress currentStep={3} />
      <h1>Save your backup codes</h1>
      <p className="muted">These one-time codes will not be displayed again. Store them somewhere safe before continuing.</p>
      <p className="submit-notice warning"><ShieldAlert size={16} /> Each code can be used once if your authenticator is unavailable.</p>
      {error ? <p className="alert" role="alert">{error}</p> : <div className="code-grid">{codes.map((code) => <code key={code}>{code}</code>)}</div>}
      <div className="risk-actions">
        <button className="secondary-button inline-button" type="button" onClick={() => void copyAll()} disabled={codes.length === 0}>Copy All</button>
        <button className="secondary-button inline-button" type="button" onClick={downloadCodes} disabled={codes.length === 0}><Download size={16} /> Download Codes</button>
      </div>
      {copied && <p className="status-note" role="status">Backup codes copied.</p>}
      <label className="checkbox-row"><input type="checkbox" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} /> I have stored these codes safely</label>
      <button className="primary-button" type="button" disabled={!confirmed || codes.length === 0} onClick={() => void continueToComplete()}>Continue</button>
    </AuthLayout>
  );
}

export function RecoveryRequestPage() {
  const [sent, setSent] = useState(false);
  return (
    <AuthLayout title="Account Recovery" backTo="/login">
      <h1>Recover account</h1>
      <p className="muted">Enter your email address. If an account exists, recovery instructions will be sent.</p>
      <form className="stack-form" onSubmit={(event) => { event.preventDefault(); setSent(true); }} noValidate>
        <label className="field" htmlFor="recover-email">Email address<input id="recover-email" className="text-input" type="email" autoComplete="email" placeholder="you@example.com" /></label>
        {sent && <p className="status-note" role="status">If this address is registered, a recovery code has been sent.</p>}
        <Link className="primary-button" to="/recover/verify">Continue</Link>
        <Link to="/recover/backup-code">Use backup code instead</Link>
      </form>
    </AuthLayout>
  );
}

export function RecoveryVerifyPage() {
  return <AuthLayout title="Account Recovery" backTo="/recover"><h1>Verify email OTP</h1><p className="muted">Enter the six-digit recovery code. Codes expire after 10 minutes.</p><form className="stack-form"><label className="field">Email recovery code<input className="text-input" aria-label="Email recovery code" inputMode="numeric" autoComplete="one-time-code" placeholder="000000" /></label><Link className="primary-button" to="/recover/reset-password">Verify Code</Link><button className="secondary-button" type="button">Resend code</button><Link to="/recover/backup-code">Use backup code instead</Link></form></AuthLayout>;
}

export function BackupCodeRecoveryPage() {
  return <AuthLayout title="Account Recovery" backTo="/login/2fa"><h1>Use backup code</h1><p className="muted">Backup codes are single-use recovery factors.</p><form className="stack-form"><label className="field">Backup code<input className="text-input" aria-label="Backup code" placeholder="AV-XXXX-XXXX" /></label><Link className="primary-button" to="/recover/reset-password">Verify Backup Code</Link></form></AuthLayout>;
}

export function ResetPasswordPage() {
  const [showPassword, setShowPassword] = useState(false);
  return <AuthLayout title="Account Recovery" backTo="/recover/verify"><h1>Set new password</h1><p className="muted">All existing sessions will be signed out after recovery.</p><form className="stack-form"><label className="field">New password<span className="password-field"><input className="text-input" aria-label="New password" type={showPassword ? "text" : "password"} autoComplete="new-password" /><button className="icon-button" type="button" aria-label="Show or hide password" onClick={() => setShowPassword((value) => !value)}>{showPassword ? <EyeOff size={18} /> : <Eye size={18} />}</button></span></label><label className="field">Confirm new password<input className="text-input" aria-label="Confirm new password" type={showPassword ? "text" : "password"} autoComplete="new-password" /></label><Link className="primary-button" to="/recover/complete">Reset Password</Link></form></AuthLayout>;
}

export function RecoveryCompletePage() {
  return <AuthLayout title="Account Recovery" backTo="/login"><div className="center"><div className="success-icon compact"><Check size={28} /></div><h1>Recovery completed</h1><p className="muted">Your password was reset and existing sessions were signed out.</p><Link className="primary-button" to="/login">Return to Sign In</Link></div></AuthLayout>;
}
