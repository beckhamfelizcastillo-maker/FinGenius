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
      {error ? <span className="field-error" id={`${id}-error`} role="alert">{error}</span> : null}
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

export const requisitosContrasena = [
  { etiqueta: "De 12 a 128 caracteres", mensaje: "Usa entre 12 y 128 caracteres.", cumple: (valor: string) => {
    const longitud = [...valor].length;
    return longitud >= 12 && longitud <= 128;
  } },
  { etiqueta: "Un número", mensaje: "Incluye al menos un número.", cumple: (valor: string) => /\p{Nd}/u.test(valor) },
  { etiqueta: "Un símbolo", mensaje: "Incluye al menos un carácter especial.", cumple: (valor: string) => /[\p{P}\p{S}]/u.test(valor) },
];

export function PasswordChecklist({ value }: { value: string }) {
  return (
    <ul aria-label="Requisitos de contraseña" className="password-checklist">
      {requisitosContrasena.map(({ etiqueta, cumple }) => {
        const valido = cumple(value);
        return <li className={valido ? "valid" : ""} key={etiqueta}>
          <span aria-hidden="true">{valido ? "✓" : "○"}</span>{etiqueta}
        </li>;
      })}
    </ul>
  );
}
