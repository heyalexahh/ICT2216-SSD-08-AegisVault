import type { ChangeEventHandler, ReactNode } from "react";

interface FormFieldProps {
  label: string;
  hint?: string;
  error?: string;
  children: ReactNode;
}

export function FormField({ label, hint, error, children }: FormFieldProps) {
  return (
    <label className="form-field">
      <span>
        {label}
        {hint && <small>{hint}</small>}
      </span>
      {children}
      {error && <em role="alert">{error}</em>}
    </label>
  );
}

interface NumberFieldProps {
  label: string;
  value: number;
  suffix?: string;
  hint?: string;
  error?: string;
  onChange: (value: number) => void;
}

export function NumberField({ label, value, suffix, hint, error, onChange }: NumberFieldProps) {
  const handleChange: ChangeEventHandler<HTMLInputElement> = (event) => {
    onChange(Number(event.target.value));
  };
  return (
    <FormField label={label} hint={hint} error={error}>
      <span className="number-input-wrap">
        <input className="text-input" type="number" value={value} onChange={handleChange} />
        {suffix && <b>{suffix}</b>}
      </span>
    </FormField>
  );
}
