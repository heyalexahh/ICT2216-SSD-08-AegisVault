import { useEffect, useState } from "react";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { useAuth } from "../../../state/useAuth";
import { settingsService, type ActiveSession, type PrivacySettings } from "../../../services/settingsService";

export function AdminSecuritySettingsPage() {
  const { user } = useAuth();
  const [sessions, setSessions] = useState<ActiveSession[]>([]);
  const [privacy, setPrivacy] = useState<PrivacySettings>({
    privacyMode: true,
    maskWalletAddresses: true,
    maskTransactionAmounts: true,
    maskDashboardValues: true,
  });

  useEffect(() => {
    void settingsService.getSessions().then(setSessions);
  }, []);

  return (
    <div className="admin-page settings-page">
      <section className="panel admin-card">
        <h2>Profile</h2>
        <dl className="detail-list wide">
          <dt>Display name</dt><dd>{user?.displayName}</dd>
          <dt>Email</dt><dd>{user?.email}</dd>
          <dt>Account status</dt><dd>{user && <StatusBadge status={user.status} />}</dd>
          <dt>Role</dt><dd>{user?.role}</dd>
        </dl>
      </section>
      <section className="panel admin-card">
        <h2>Password</h2>
        <p className="muted">Password changes use the settings service abstraction. Server validation remains authoritative.</p>
        <button className="primary-button inline-button" type="button">Change Password</button>
      </section>
      <section className="panel admin-card">
        <h2>Two-Factor Authentication</h2>
        <p className="muted">TOTP replacement and backup-code regeneration require re-authentication.</p>
        <button className="secondary-button inline-button" type="button">Replace Authenticator App</button>
      </section>
      <section className="panel admin-card">
        <h2>Privacy</h2>
        {Object.entries(privacy).map(([key, value]) => (
          <label className="checkbox-row" key={key}>
            <input
              type="checkbox"
              checked={value}
              onChange={(event) => setPrivacy((current) => ({ ...current, [key]: event.target.checked }))}
            />
            {key.replace(/([A-Z])/g, " $1")}
          </label>
        ))}
        <button className="primary-button inline-button" type="button" onClick={() => void settingsService.savePrivacySettings(privacy)}>Save Privacy Settings</button>
      </section>
      <section className="panel admin-card">
        <h2>Active Sessions</h2>
        <table><thead><tr><th>Browser</th><th>OS</th><th>Location</th><th>Last active</th><th>Status</th></tr></thead>
          <tbody>{sessions.map((session) => <tr key={session.id}><td>{session.browser}</td><td>{session.operatingSystem}</td><td>{session.approximateLocation}</td><td>{session.lastActive}</td><td>{session.current ? "Current session" : "Active"}</td></tr>)}</tbody>
        </table>
      </section>
    </div>
  );
}
