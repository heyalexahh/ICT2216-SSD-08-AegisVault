import { useEffect, useRef, useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { authService, type TotpSetup } from "../../../services/authService";
import { AuthLayout } from "../../../layouts/AuthLayout";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";

const emptyCode = ["", "", "", "", "", ""];

export function TotpSetupPage() {
  const [setup, setSetup] = useState<TotpSetup | null>(null);
  const [code, setCode] = useState(emptyCode);
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setSubmitting] = useState(false);
  const inputsRef = useRef<Array<HTMLInputElement | null>>([]);
  const navigate = useNavigate();

  useEffect(() => {
    void authService.getTotpSetup().then(setSetup);
  }, []);

  const codeValue = code.join("");

  function setDigit(index: number, value: string) {
    const digit = value.replace(/\D/g, "").slice(-1);
    setCode((current) => current.map((item, itemIndex) => (itemIndex === index ? digit : item)));
    setError(null);
    if (digit && index < 5) {
      inputsRef.current[index + 1]?.focus();
    }
  }

  function handlePaste(value: string) {
    const digits = value.replace(/\D/g, "").slice(0, 6).split("");
    if (digits.length === 0) return;
    // eslint-disable-next-line security/detect-object-injection -- index is bounded by the six rendered TOTP fields.
    setCode(emptyCode.map((_, index) => digits[index] ?? ""));
    inputsRef.current[Math.min(digits.length, 6) - 1]?.focus();
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (codeValue.length !== 6) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await authService.verifyRegistrationTotp(codeValue);
      setCode(emptyCode);
      navigate("/register/backup-codes");
    } catch {
      setError("Unable to verify this code. Check your authenticator app and try again.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthLayout>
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
        </div>

        <label className="field">
          Verification code from your authenticator app
          <div className="totp-inputs" onPaste={(event) => handlePaste(event.clipboardData.getData("text"))}>
            {code.map((digit, index) => (
              <input
                key={index}
                ref={(node) => {
                  // eslint-disable-next-line security/detect-object-injection -- ref index comes from rendering the fixed six TOTP inputs.
                  inputsRef.current[index] = node;
                }}
                inputMode="numeric"
                autoComplete="one-time-code"
                aria-label={`Digit ${index + 1}`}
                value={digit}
                maxLength={1}
                onChange={(event) => setDigit(index, event.target.value)}
                onKeyDown={(event) => {
                  // eslint-disable-next-line security/detect-object-injection -- index comes from rendering the fixed six TOTP inputs.
                  if (event.key === "Backspace" && !code[index] && index > 0) {
                    inputsRef.current[index - 1]?.focus();
                  }
                }}
              />
            ))}
          </div>
        </label>

        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}

        <button className="primary-button" type="submit" disabled={isSubmitting}>
          {isSubmitting ? "Verifying..." : "Verify & Continue"}
        </button>
      </form>
    </AuthLayout>
  );
}
