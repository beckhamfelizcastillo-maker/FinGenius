import type { InputHTMLAttributes, ReactNode } from "react";

export function Field({
  id,
  label,
  error,
  hint,
  children,
}: {
  id: string;
  label: string;
  error?: string;
  hint?: string;
  children: ReactNode;
}) {
  return (
    <div className="form-field">
      <label htmlFor={id}>{label}</label>
      {children}
      {error ? <span className="field-error" id={`${id}-error`}>{error}</span> : null}
      {!error && hint ? <span className="field-hint" id={`${id}-hint`}>{hint}</span> : null}
    </div>
  );
}

export function TextInput(props: InputHTMLAttributes<HTMLInputElement>) {
  return <input className="text-input" {...props} />;
}

export function FormMessage({ children, tone = "success" }: { children: ReactNode; tone?: "success" | "error" | "info" }) {
  return <div className={`form-message ${tone}`} role={tone === "error" ? "alert" : "status"}>{children}</div>;
}

export function PasswordChecklist({ value, minLength = 12 }: { value: string; minLength?: number }) {
  const checks = [
    { label: `${minLength} o más caracteres`, valid: value.length >= minLength },
    { label: "Un número", valid: /\d/.test(value) },
    { label: "Un símbolo", valid: /[^A-Za-z0-9]/.test(value) },
  ];

  return (
    <ul aria-label="Requisitos de contraseña" className="password-checklist">
      {checks.map((check) => (
        <li className={check.valid ? "valid" : ""} key={check.label}>
          <span aria-hidden="true">{check.valid ? "✓" : "○"}</span>{check.label}
        </li>
      ))}
    </ul>
  );
}
