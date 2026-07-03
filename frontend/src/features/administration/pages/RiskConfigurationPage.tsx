import { RotateCcw, Save, Shield, TriangleAlert } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { ErrorState, LoadingSkeleton, Toast } from "../../../components/common/Feedback";
import { NumberField } from "../../../components/common/FormFields";
import { StatusBadge } from "../../../components/common/StatusBadge";
import { adminService, type RiskPreview } from "../../../services/adminService";
import type { RiskConfiguration } from "../../../types/domain";

type RiskErrors = Partial<Record<keyof RiskConfiguration, string>>;

function validate(config: RiskConfiguration): RiskErrors {
  const errors: RiskErrors = {};
  if (!Number.isFinite(config.highValueThreshold) || config.highValueThreshold <= 0) errors.highValueThreshold = "Enter a positive value.";
  if (!Number.isFinite(config.repeatedTransactionCount) || config.repeatedTransactionCount <= 0) errors.repeatedTransactionCount = "Enter a positive value.";
  if (!Number.isFinite(config.repeatedActivityWindowHours) || config.repeatedActivityWindowHours <= 0) errors.repeatedActivityWindowHours = "Enter a positive value.";
  if (!Number.isFinite(config.mediumRiskThreshold) || config.mediumRiskThreshold <= 0) errors.mediumRiskThreshold = "Enter a positive value.";
  if (!Number.isFinite(config.highRiskThreshold) || config.highRiskThreshold <= 0) errors.highRiskThreshold = "Enter a positive value.";
  if (!Number.isFinite(config.minimumUserThreshold) || config.minimumUserThreshold <= 0) errors.minimumUserThreshold = "Enter a positive value.";
  if (!Number.isFinite(config.maximumUserThreshold) || config.maximumUserThreshold <= 0) errors.maximumUserThreshold = "Enter a positive value.";
  if (!Number.isFinite(config.minimumRepeatedTransactionCount) || config.minimumRepeatedTransactionCount <= 0) errors.minimumRepeatedTransactionCount = "Enter a positive value.";
  if (!Number.isFinite(config.maximumRepeatedTransactionCount) || config.maximumRepeatedTransactionCount <= 0) errors.maximumRepeatedTransactionCount = "Enter a positive value.";
  if (!Number.isFinite(config.minimumTimeWindowHours) || config.minimumTimeWindowHours <= 0) errors.minimumTimeWindowHours = "Enter a positive value.";
  if (!Number.isFinite(config.maximumTimeWindowHours) || config.maximumTimeWindowHours <= 0) errors.maximumTimeWindowHours = "Enter a positive value.";
  if (config.minimumUserThreshold > config.maximumUserThreshold) errors.minimumUserThreshold = "Minimum cannot exceed maximum.";
  if (config.minimumRepeatedTransactionCount > config.maximumRepeatedTransactionCount) errors.minimumRepeatedTransactionCount = "Minimum cannot exceed maximum.";
  if (config.minimumTimeWindowHours > config.maximumTimeWindowHours) errors.minimumTimeWindowHours = "Minimum cannot exceed maximum.";
  if (config.mediumRiskThreshold >= config.highRiskThreshold) errors.mediumRiskThreshold = "Medium threshold must be below high threshold.";
  if (config.highRiskThreshold <= 0 || config.repeatedTransactionCount <= 0) errors.highRiskThreshold = "Risk evaluation cannot be disabled.";
  return errors;
}

export function RiskConfigurationPage() {
  const [loaded, setLoaded] = useState<RiskConfiguration | null>(null);
  const [form, setForm] = useState<RiskConfiguration | null>(null);
  const [error, setError] = useState(false);
  const [preview, setPreview] = useState<RiskPreview | null>(null);
  const [reason, setReason] = useState("");
  const [toast, setToast] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const errors = useMemo(() => (form ? validate(form) : {}), [form]);
  const hasErrors = Object.keys(errors).length > 0;

  useEffect(() => {
    adminService.getRiskConfiguration().then((config) => {
      setLoaded(config);
      setForm(config);
    }).catch(() => setError(true));
  }, []);

  function update(key: keyof RiskConfiguration, value: number) {
    setForm((current) => current ? { ...current, [key]: value } : current);
  }

  async function review() {
    if (!form || hasErrors) return;
    setSaveError(null);
    setPreview(await adminService.previewRiskConfiguration(form));
  }

  async function save() {
    if (!form || !reason.trim() || saving) return;
    setSaving(true);
    setSaveError(null);

    try {
      const saved = await adminService.updateRiskConfiguration(form, { reason });
      setLoaded(saved);
      setForm(saved);
      setPreview(null);
      setReason("");
      setToast("Risk configuration saved.");
    } catch (error) {
      const message = error instanceof Error ? error.message : "Check that the backend is running, then try again.";
      setSaveError(`Risk configuration could not be saved. ${message}`);
    } finally {
      setSaving(false);
    }
  }

  if (error) return <ErrorState title="Unable to load risk configuration" />;
  if (!form || !loaded) return <LoadingSkeleton rows={8} />;

  return (
    <div className="admin-page risk-page">
      <h2><Shield size={20} /> Default Transaction Risk Parameters</h2>
      <section className="panel risk-section">
        <NumberField label="High-Value Transaction Threshold" hint="Range: 100-1,000,000 USD" value={form.highValueThreshold} suffix="USD" error={errors.highValueThreshold} onChange={(value) => update("highValueThreshold", value)} />
        <NumberField label="Repeated Transaction Count" hint="Range: 1-20 tx" value={form.repeatedTransactionCount} suffix="tx" error={errors.repeatedTransactionCount} onChange={(value) => update("repeatedTransactionCount", value)} />
        <NumberField label="Repeated Activity Time Window" hint="Range: 1-720 hrs" value={form.repeatedActivityWindowHours} suffix="hrs" error={errors.repeatedActivityWindowHours} onChange={(value) => update("repeatedActivityWindowHours", value)} />
        <NumberField label="Medium-Risk Threshold" hint="Must stay below high risk" value={form.mediumRiskThreshold} suffix="USD" error={errors.mediumRiskThreshold} onChange={(value) => update("mediumRiskThreshold", value)} />
        <NumberField label="High-Risk Threshold" hint="Requires re-authentication" value={form.highRiskThreshold} suffix="USD" error={errors.highRiskThreshold} onChange={(value) => update("highRiskThreshold", value)} />
      </section>

      <h2><TriangleAlert size={20} /> User Threshold Boundaries</h2>
      <section className="panel risk-section">
        <NumberField label="Minimum User Threshold" value={form.minimumUserThreshold} suffix="USD" error={errors.minimumUserThreshold} onChange={(value) => update("minimumUserThreshold", value)} />
        <NumberField label="Maximum User Threshold" value={form.maximumUserThreshold} suffix="USD" error={errors.maximumUserThreshold} onChange={(value) => update("maximumUserThreshold", value)} />
        <NumberField label="Minimum Repeated Transaction Count" value={form.minimumRepeatedTransactionCount} suffix="tx" error={errors.minimumRepeatedTransactionCount} onChange={(value) => update("minimumRepeatedTransactionCount", value)} />
        <NumberField label="Maximum Repeated Transaction Count" value={form.maximumRepeatedTransactionCount} suffix="tx" error={errors.maximumRepeatedTransactionCount} onChange={(value) => update("maximumRepeatedTransactionCount", value)} />
        <NumberField label="Minimum Time Window" value={form.minimumTimeWindowHours} suffix="hrs" error={errors.minimumTimeWindowHours} onChange={(value) => update("minimumTimeWindowHours", value)} />
        <NumberField label="Maximum Time Window" value={form.maximumTimeWindowHours} suffix="hrs" error={errors.maximumTimeWindowHours} onChange={(value) => update("maximumTimeWindowHours", value)} />
      </section>

      <h2>Risk Rule Status</h2>
      <section className="panel admin-card">
        {[
          ["Untrusted Recipient Detection", "Active"],
          ["High-Value Transaction Detection", "Active"],
          ["Repeated High-Value Activity", "Active"],
          ["User Threshold Enforcement", "Configuration Managed"],
          ["High-Risk Re-Authentication", "Required"],
        ].map(([label, status]) => (
          <div className="rule-row" key={label}><div><strong>{label}</strong><p className="muted">Critical security control cannot be disabled.</p></div><StatusBadge status={status} /></div>
        ))}
      </section>

      <div className="risk-actions">
        <button className="secondary-button inline-button" type="button" onClick={() => setForm(loaded)}><RotateCcw size={16} /> Reset Changes</button>
        <button className="secondary-button inline-button" type="button" onClick={() => void adminService.restoreSecureDefaults().then(setForm)}><Shield size={16} /> Restore Secure Defaults</button>
        <button className="primary-button inline-button" type="button" disabled={hasErrors} onClick={() => void review()}><Save size={16} /> Review & Save</button>
      </div>

      {preview && (
        <div className="modal-backdrop">
          <section className="modal panel" role="dialog" aria-modal="true" aria-labelledby="risk-review-title">
            <h2 id="risk-review-title">Review Risk Configuration</h2>
            <p className="muted">Administrator password and TOTP re-authentication will be requested by the backend before production save.</p>
            <table>
              <thead><tr><th>Field</th><th>Previous</th><th>New</th><th>Expected Impact</th></tr></thead>
              <tbody>{preview.changes.map((change) => <tr key={change.field}><td>{change.field}</td><td>{change.previousValue}</td><td>{change.newValue}</td><td>{change.impact}</td></tr>)}</tbody>
            </table>
            <p className="muted">{preview.affectedUserConfigurations} user configurations potentially affected.</p>
            <label className="form-field"><span>Administrative reason</span><textarea value={reason} disabled={saving} onChange={(event) => { setReason(event.target.value); setSaveError(null); }} />{!reason.trim() && <em>Reason is required before saving.</em>}</label>
            {saveError && <p className="risk-error">{saveError}</p>}
            <div className="modal-actions">
              <button className="secondary-button inline-button" type="button" disabled={saving} onClick={() => setPreview(null)}>Cancel</button>
              <button className="primary-button inline-button" type="button" disabled={!reason.trim() || saving} onClick={() => void save()}>{saving ? "Saving..." : "Save Configuration"}</button>
            </div>
          </section>
        </div>
      )}
      {toast && <Toast message={toast} onDismiss={() => setToast(null)} />}
    </div>
  );
}
