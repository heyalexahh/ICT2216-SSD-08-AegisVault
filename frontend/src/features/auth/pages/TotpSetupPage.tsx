import { useEffect, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Copy } from "lucide-react";
import QRCode from "qrcode";
import QRCode from "qrcode";
import { OtpInput } from "../../../components/auth/OtpInput";
import { authService, type TotpSetup } from "../../../services/authService";
import { AuthLayout } from "../../../layouts/AuthLayout";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";

const createEmptyOtp = () => ["", "", "", "", "", ""];

export function TotpSetupPage() {
  const [setup, setSetup] = useState<TotpSetup | null>(null);
  const [code, setCode] = useState(createEmptyOtp);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [isSubmitting, setSubmitting] = useState(false);
  const navigate = useNavigate();

  useEffect(() => {
    let cancelled = false;
    void authService.getTotpSetup()
      .then(async (result) => {
        if (cancelled) return;
        // otpauth:// URI to data URL so the <img> can render the QR
        try {
          const qrCodeImageUrl = await QRCode.toDataURL(result.provisioningUri, { width: 160, margin: 1 });
          if (!cancelled) setSetup({ ...result, qrCodeImageUrl });
        } catch {
          if (!cancelled) setSetup(result);
        }
      })
      .catch(() => {
        if (!cancelled) setError("Two-factor setup is unavailable right now. Try again in a moment.");
      });
    return () => { cancelled = true; };
  }, []);

  const codeValue = code.join("");

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (codeValue.length !== 6) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      const outcome = await authService.verifyRegistrationTotp(codeValue);
      const outcome = await authService.verifyRegistrationTotp(codeValue);
      setCode(createEmptyOtp());
      // backup codes only come back once, pass via router state so a refresh drops them (SFR-1.9)
      navigate("/register/backup-codes", { state: { backupCodes: outcome.backupCodes ?? [] } });
    } catch {
      setError("Unable to verify this code. Check your authenticator app and try again.");
    } finally {
      setSubmitting(false);
    }
  }

  async function copySetupKey() {
    if (!setup?.manualKey) return;
    await navigator.clipboard?.writeText(setup.manualKey);
    setCopied(true);
  }

  return (
    <AuthLayout title="Create Account" backTo="/register">
      <RegistrationProgress currentStep={2} />
      <h1>Set up two-factor authentication</h1>
      <p className="muted">Your account won't be activated until 2FA is configured</p>

      <form onSubmit={handleSubmit} noValidate>
        <div className="qr-card">
          {setup?.qrCodeImageUrl ? (
            <img src={setup.qrCodeImageUrl} alt="Authenticator app QR code" width="160" height="160" />
          ) : (
            <div className="qr-placeholder" aria-label="QR code will be provided by the API">
              {Array.from({ length: 25 }, (_, index) => (
                <span key={index} style={{ opacity: index % 3 === 0 || index > 16 ? 1 : 0 }} />
              ))}
            </div>
          )}
          <span className="muted">Or enter this setup key manually:</span>
          <span className="manual-key">{setup?.manualKey ?? "Loading..."}</span>
          <button className="secondary-button inline-button" type="button" onClick={() => void copySetupKey()} disabled={!setup?.manualKey}>
            <Copy size={16} /> Copy setup key
          </button>
          {copied && <span className="status-note" role="status">Setup key copied.</span>}
        </div>

        <label className="field">
          Verification code from your authenticator app
          <OtpInput value={code} onChange={(next) => { setCode(next); setError(null); }} disabled={isSubmitting} />
        </label>

        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}

        <button className="primary-button" type="submit" disabled={isSubmitting}>
          {isSubmitting ? "Verifying..." : "Verify & Continue"}
        </button>
        <p className="auth-switch"><Link to="/register">Back to account details</Link></p>
      </form>
    </AuthLayout>
  );
}
