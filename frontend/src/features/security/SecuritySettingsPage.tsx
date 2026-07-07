import { useEffect, useState, type ReactNode } from "react";
import { Copy, Eye, EyeOff, Globe2, LockKeyhole, Shield, Smartphone, UserRound } from "lucide-react";
import { Toast } from "../../components/common/Feedback";
import { settingsService, type AccountProfile, type ActiveSession, type PrivacySettings, type TotpSetupPayload } from "../../services/settingsService";
import { useAuth } from "../../state/useAuth";

export function SecuritySettingsPage() {
  const { user } = useAuth();
  const [profile, setProfile] = useState<AccountProfile | null>(null);
  const [profileError, setProfileError] = useState(false);
  const [sessions, setSessions] = useState<ActiveSession[]>([]);
  const [sessionsError, setSessionsError] = useState(false);
  const [privacy, setPrivacy] = useState<PrivacySettings>(() => settingsService.loadPrivacySettings());
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [passwordTotpCode, setPasswordTotpCode] = useState("");
  const [changingPassword, setChangingPassword] = useState(false);
  const [totpModal, setTotpModal] = useState<"replace" | "backup" | null>(null);
  const [toast, setToast] = useState<string | null>(null);

  useEffect(() => {
    void settingsService.getProfile().then(setProfile).catch(() => setProfileError(true));
    void settingsService.getSessions()
      .then((result) => { setSessions(result); setSessionsError(false); })
      .catch(() => setSessionsError(true));
  }, []);

  function updatePrivacy(next: PrivacySettings) {
    setPrivacy(next);
    void settingsService.savePrivacySettings(next);
  }

  async function handleRevokeSession(id: string) {
    try {
      await settingsService.revokeSession(id);
      setSessions(await settingsService.getSessions());
      setToast("That session was signed out.");
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Couldn't sign that session out.");
    }
  }

  async function handleChangePassword() {
    if (!currentPassword || !newPassword || changingPassword) return;
    if (newPassword !== confirmPassword) {
      setToast("New password and confirmation do not match.");
      return;
    }
    setChangingPassword(true);
    try {
      await settingsService.changePassword(currentPassword, newPassword, passwordTotpCode);
      setCurrentPassword(""); 
      setNewPassword("");
      setConfirmPassword("");
      setPasswordTotpCode("");
      setToast("Password changed successfully.");
    } catch (error) {
      setToast(error instanceof Error ? error.message : "Password change failed.");
    } finally {
      setChangingPassword(false);
    }
  }

  const formatDate = (value: string | null | undefined) => {
    if (!value) return "-";
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleDateString();
  };

  const roleLabel = formatRole(profile?.role ?? user?.role);

  return (
    <div className="security-settings-page">
      <SettingsSection icon={<UserRound size={19} />} title="Profile" subtitle="Your public display name and account information.">
        <div className="security-form-grid">
          <label>Display Name<input value={profile?.displayName ?? user?.displayName ?? ""} readOnly /></label>
          <label>Email Address<input value={profile?.email ?? user?.email ?? ""} disabled /><small>Email changes require identity verification.</small></label>
        </div>
        <dl className="security-inline-meta">
          <div><dt>Account Created</dt><dd>{formatDate(profile?.createdAt)}</dd></div>
          <div><dt>Status</dt><dd className="success-text">{profile?.status ?? (profileError ? "Unavailable" : "Loading...")}</dd></div>
          <div><dt>Role</dt><dd>{roleLabel}</dd></div>
          <div><dt>Last Login</dt><dd>{formatDate(profile?.lastLoginAt)}</dd></div>
        </dl>
      </SettingsSection>

      <SettingsSection icon={<LockKeyhole size={19} />} title="Password" subtitle="Change your account password after confirming your current one.">
        <div className="security-form-grid password">
          <PasswordInput label="Current Password" value={currentPassword} onChange={setCurrentPassword} autoComplete="current-password" />
          <PasswordInput label="New Password" value={newPassword} onChange={setNewPassword} autoComplete="new-password" />
          <PasswordInput label="Confirm New Password" value={confirmPassword} onChange={setConfirmPassword} autoComplete="new-password" />
          <label>Authenticator Code<input inputMode="numeric" maxLength={6} autoComplete="one-time-code" value={passwordTotpCode} onChange={(event) => setPasswordTotpCode(event.target.value.replace(/\D/g, ""))} /></label>
        </div>
        <p className="muted">Last changed: {formatDate(profile?.security.passwordChangedAt)}</p>
        <button className="security-primary" type="button" disabled={!currentPassword || !newPassword || !confirmPassword || passwordTotpCode.length !== 6 || changingPassword} onClick={() => void handleChangePassword()}>
          {changingPassword ? "Changing..." : "Change Password"}
        </button>
      </SettingsSection>

      <SettingsSection icon={<Shield size={19} />} title="Two-Factor Authentication" subtitle="Manage your TOTP authenticator app and backup codes.">
        <div className="authenticator-status">
          <div><strong>Authenticator App</strong><p>{profile?.security.totpEnabled ? "TOTP authentication is active and protecting your account." : "TOTP setup is pending - confirm your authenticator to finish."}</p></div>
          <WalletStatus status={profile?.security.totpEnabled ? "Active" : "Inactive"} />
        </div>
        <div className="security-action-grid">
          <article><strong>Replace authenticator app</strong><p>Set up a new TOTP app - current codes will be invalidated.</p><button type="button" onClick={() => setTotpModal("replace")}>Replace (re-authentication required)</button></article>
          <article><strong>Regenerate backup codes</strong><p>Create a new set of one-time backup codes.</p><button className="danger-text" type="button" onClick={() => setTotpModal("backup")}>Regenerate (re-authentication required)</button></article>
        </div>
        <p className="muted">Authenticator last rotated: {formatDate(profile?.security.totpRotatedAt)}</p>
      </SettingsSection>

      <SettingsSection icon={<Eye size={19} />} title="Privacy" subtitle="Control how sensitive data is displayed across the application.">
        <div className="privacy-card">
          {Object.entries(privacy).map(([key, value]) => (
            <label className="privacy-toggle-row" key={key}>
              <span><strong>{privacyLabels[key as keyof PrivacySettings][0]}</strong><small>{privacyLabels[key as keyof PrivacySettings][1]}</small></span>
              <input type="checkbox" checked={value} onChange={(event) => updatePrivacy({ ...privacy, [key]: event.target.checked })} />
            </label>
          ))}
        </div>
        <p className="muted">Privacy Mode is useful when viewing your dashboard in a public or shared environment. Preferences are stored on this device.</p>
      </SettingsSection>

      <SettingsSection icon={<Globe2 size={19} />} title="Active Sessions" subtitle="Devices currently signed in to your account.">
        {sessionsError ? (
          <p className="danger-text">Couldn't load your active sessions. Refresh the page or try again later.</p>
        ) : sessions.length === 0 ? (
          <p className="muted">No active sessions found.</p>
        ) : (
          <div className="session-card-grid">
            {sessions.map((session) => <SessionCard session={{ browser: session.browser, os: session.operatingSystem, location: session.approximateLocation, time: session.lastActive, current: session.current }} onRevoke={() => void handleRevokeSession(session.id)} key={session.id} />)}
          </div>
        )}
      </SettingsSection>

      {totpModal === "replace" && (
        <ReplaceAuthenticatorModal
          onClose={() => { setTotpModal(null); void settingsService.getProfile().then(setProfile).catch(() => undefined); }}
          onToast={setToast}
        />
      )}
      {totpModal === "backup" && <RegenerateBackupCodesModal onClose={() => setTotpModal(null)} onToast={setToast} />}
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}

function ReplaceAuthenticatorModal({ onClose, onToast }: { onClose: () => void; onToast: (message: string) => void }) {
  const [password, setPassword] = useState("");
  const [reauthCode, setReauthCode] = useState("");
  const [setup, setSetup] = useState<TotpSetupPayload | null>(null);
  const [code, setCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function requestNewSecret() {
    setBusy(true);
    setError(null);
    try {
      setSetup(await settingsService.replaceTotp(password, reauthCode));
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : "Password is incorrect.");
    } finally {
      setBusy(false);
    }
  }

  async function confirmNewAuthenticator() {
    setBusy(true);
    setError(null);
    try {
      await settingsService.confirmTotp(code);
      onToast("Authenticator replaced and confirmed.");
      onClose();
    } catch (confirmError) {
      setError(confirmError instanceof Error ? confirmError.message : "Invalid verification code.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onClick={onClose}>
      <section className="panel modal" role="dialog" aria-modal="true" aria-labelledby="replace-totp-title" onClick={(event) => event.stopPropagation()}>
        <h2 id="replace-totp-title">Replace Authenticator</h2>
        {!setup ? (
          <>
            <p>Confirm your password to generate a new authenticator secret. Your current authenticator codes stop working immediately after.</p>
            <label className="field">Account password
              <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} disabled={busy} />
            </label>
            <label className="field">Current authenticator code
              <input inputMode="numeric" maxLength={6} autoComplete="one-time-code" value={reauthCode} onChange={(event) => setReauthCode(event.target.value.replace(/\D/g, ""))} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Cancel</button>
              <button className="primary-button inline-button" type="button" disabled={!password || reauthCode.length !== 6 || busy} onClick={() => void requestNewSecret()}>{busy ? "Verifying..." : "Continue"}</button>
            </div>
          </>
        ) : (
          <>
            <p>Add this key to your authenticator app, then enter a code from it to confirm.</p>
            <dl className="detail-list">
              <dt>Manual entry key</dt><dd><code>{setup.manualKey}</code></dd>
              <dt>otpauth URI</dt><dd><code className="mono-break">{setup.otpauthUri}</code></dd>
            </dl>
            <label className="field">Verification code
              <input inputMode="numeric" maxLength={6} value={code} onChange={(event) => setCode(event.target.value.replace(/\D/g, ""))} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Finish later</button>
              <button className="primary-button inline-button" type="button" disabled={code.length !== 6 || busy} onClick={() => void confirmNewAuthenticator()}>{busy ? "Confirming..." : "Confirm Authenticator"}</button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}

function RegenerateBackupCodesModal({ onClose, onToast }: { onClose: () => void; onToast: (message: string) => void }) {
  const [password, setPassword] = useState("");
  const [totpCode, setTotpCode] = useState("");
  const [codes, setCodes] = useState<string[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function regenerate() {
    setBusy(true);
    setError(null);
    try {
      setCodes(await settingsService.regenerateBackupCodes(password, totpCode));
      onToast("Backup codes regenerated. Store them securely.");
    } catch (regenerateError) {
      setError(regenerateError instanceof Error ? regenerateError.message : "Password is incorrect.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onClick={onClose}>
      <section className="panel modal" role="dialog" aria-modal="true" aria-labelledby="backup-codes-title" onClick={(event) => event.stopPropagation()}>
        <h2 id="backup-codes-title">Regenerate Backup Codes</h2>
        {!codes ? (
          <>
            <p>Confirm your password and a code from your authenticator to generate a new set of single-use backup codes. Existing unused codes are invalidated.</p>
            <label className="field">Account password
              <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} disabled={busy} />
            </label>
            <label className="field">Authenticator code
              <input inputMode="numeric" maxLength={6} autoComplete="one-time-code" value={totpCode} onChange={(event) => setTotpCode(event.target.value.replace(/\D/g, ""))} disabled={busy} />
            </label>
            {error && <p className="danger-text">{error}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={onClose}>Cancel</button>
              <button className="primary-button inline-button" type="button" disabled={!password || totpCode.length !== 6 || busy} onClick={() => void regenerate()}>{busy ? "Generating..." : "Generate Codes"}</button>
            </div>
          </>
        ) : (
          <>
            <p>Save these codes now - each can be used once and they will not be shown again.</p>
            <ul className="backup-code-grid">
              {codes.map((backupCode) => <li key={backupCode}><code>{backupCode}</code></li>)}
            </ul>
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" onClick={() => { void navigator.clipboard?.writeText(codes.join("\n")); onToast("Backup codes copied."); }}><Copy size={15} /> Copy all</button>
              <button className="primary-button inline-button" type="button" onClick={onClose}>Done</button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}

const privacyLabels: Record<keyof PrivacySettings, [string, string]> = {
  privacyMode: ["Privacy Mode", "Hide all addresses, amounts and identifiers"],
  maskWalletAddresses: ["Mask wallet addresses", "Truncate addresses throughout the app"],
  maskTransactionAmounts: ["Mask transaction amounts", "Replace amounts with hidden values"],
  maskDashboardValues: ["Mask dashboard values", "Hide summary card figures"],
};

function SettingsSection({ icon, title, subtitle, children }: { icon: ReactNode; title: string; subtitle: string; children: ReactNode }) {
  return (
    <section className="settings-section">
      <div className="settings-heading"><span>{icon}</span><div><h2>{title}</h2><p>{subtitle}</p></div></div>
      {children}
    </section>
  );
}

function PasswordInput({ label, value, onChange, autoComplete }: { label: string; value: string; onChange: (value: string) => void; autoComplete?: string }) {
  const [show, setShow] = useState(false);
  return (
    <label>{label}
      <div className="security-password-field">
        <input type={show ? "text" : "password"} autoComplete={autoComplete} value={value} onChange={(event) => onChange(event.target.value)} />
        <button
          type="button"
          className="icon-button"
          aria-label={show ? "Hide password" : "Show password"}
          aria-pressed={show}
          onClick={() => setShow((previous) => !previous)}
        >
          {show ? <EyeOff size={17} /> : <Eye size={17} />}
        </button>
      </div>
    </label>
  );
}

function SessionCard({ session, onRevoke }: { session: { browser: string; os: string; location: string; time: string; current: boolean }; onRevoke: () => void }) {
  return (
    <article className="session-card">
      <div><Smartphone size={16} /><strong>{session.browser}</strong>{session.current && <span>Current</span>}</div>
      <p>{session.os}</p>
      <p>{session.location}</p>
      <footer><span>{session.time}</span>{!session.current && <button type="button" onClick={onRevoke}>Revoke</button>}</footer>
    </article>
  );
}

function WalletStatus({ status }: { status: "Active" | "Inactive" }) {
  return <span className={`wallet-status ${status === "Active" ? "active" : "inactive"}`}>{status}</span>;
}

function formatRole(role: string | null | undefined) {
  switch (role) {
    case "USER":
    case "User":
      return "Standard User";
    case "ADMINISTRATOR":
    case "Administrator":
      return "Administrator";
    case "AUDITOR":
    case "Auditor":
      return "Auditor";
    default:
      return role ?? "-";
  }
}