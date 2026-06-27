import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { AuthLayout } from "../../../layouts/AuthLayout";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";
import { authSkeletonService } from "../../../services/appServices";

export function RegisterAccountPage() {
  const navigate = useNavigate();
  return (
    <AuthLayout><RegistrationProgress currentStep={1} /><h1>Create your account</h1><p className="muted">Set up account details before enabling two-factor authentication.</p>
      <form className="stack-form" onSubmit={(e) => { e.preventDefault(); navigate("/register/2fa"); }}>
        <input className="text-input" aria-label="Display name" placeholder="Display name" />
        <input className="text-input" aria-label="Email" placeholder="Email" type="email" />
        <input className="text-input" aria-label="Password" placeholder="Password" type="password" />
        <input className="text-input" aria-label="Confirm password" placeholder="Confirm password" type="password" />
        <ul className="muted"><li>At least 12 characters</li><li>Use letters, numbers and symbols</li><li>Do not reuse compromised passwords</li></ul>
        <label className="checkbox-row"><input type="checkbox" required /> I acknowledge the security terms</label>
        <button className="primary-button" type="submit">Continue</button>
      </form>
    </AuthLayout>
  );
}

export function BackupCodesPageComplete() {
  const [codes, setCodes] = useState<string[]>([]);
  const [confirmed, setConfirmed] = useState(false);
  useEffect(() => { void authSkeletonService.getBackupCodes().then(setCodes); }, []);
  return (
    <AuthLayout><RegistrationProgress currentStep={3} /><h1>Save your backup codes</h1><p className="muted">These single-use codes will not be shown again.</p>
      <div className="code-grid">{codes.map((code) => <code key={code}>{code}</code>)}</div>
      <div className="risk-actions"><button className="secondary-button inline-button" type="button">Copy all</button><button className="secondary-button inline-button" type="button">Download</button></div>
      <label className="checkbox-row"><input type="checkbox" checked={confirmed} onChange={(e) => setConfirmed(e.target.checked)} /> I have saved these codes securely</label>
      <Link className={`primary-button ${!confirmed ? "disabled-link" : ""}`} to={confirmed ? "/register/complete" : "#"}>Continue</Link>
    </AuthLayout>
  );
}

export function RecoveryRequestPage() {
  return <AuthLayout><h1>Recover account</h1><p className="muted">Enter your email. The response is generic for account privacy.</p><form className="stack-form"><input className="text-input" aria-label="Email" type="email" placeholder="Email" /><Link className="primary-button" to="/recover/verify">Continue</Link><Link to="/recover/backup-code">Use backup code instead</Link></form></AuthLayout>;
}

export function RecoveryVerifyPage() {
  return <AuthLayout><h1>Verify email OTP</h1><p className="muted">Enter the six-digit code. Codes expire after 10 minutes.</p><form className="stack-form"><input className="text-input" aria-label="Email recovery code" inputMode="numeric" placeholder="000000" /><Link className="primary-button" to="/recover/reset-password">Verify Code</Link><button className="secondary-button" type="button">Resend code</button><Link to="/recover/backup-code">Use backup code instead</Link></form></AuthLayout>;
}

export function BackupCodeRecoveryPage() {
  return <AuthLayout><h1>Use backup code</h1><p className="muted">Backup codes are single-use recovery factors.</p><form className="stack-form"><input className="text-input" aria-label="Backup code" placeholder="AV-XXXX-XXXX" /><Link className="primary-button" to="/recover/reset-password">Verify Backup Code</Link></form></AuthLayout>;
}

export function ResetPasswordPage() {
  return <AuthLayout><h1>Set new password</h1><p className="muted">All existing sessions will be signed out after recovery.</p><form className="stack-form"><input className="text-input" aria-label="New password" type="password" placeholder="New password" /><input className="text-input" aria-label="Confirm new password" type="password" placeholder="Confirm new password" /><Link className="primary-button" to="/recover/complete">Reset Password</Link></form></AuthLayout>;
}

export function RecoveryCompletePage() {
  return <AuthLayout><div className="center"><h1>Recovery completed</h1><p className="muted">Your password was reset and existing sessions were signed out.</p><Link className="primary-button" to="/login">Return to Sign In</Link></div></AuthLayout>;
}
