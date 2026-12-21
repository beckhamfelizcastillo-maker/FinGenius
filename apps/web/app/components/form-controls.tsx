import { Check, Info } from "lucide-react";
import type { InputHTMLAttributes, ReactNode } from "react";

export function Field({
  id,
  label,
  error,
  hint,
  enlace,
  children,
}: {
  id: string;
  label: string;
  error?: string;
  hint?: string;
  enlace?: ReactNode;
  children: ReactNode;
}) {
  return (
    <div className="form-field">
      {enlace ? <div className="form-field-head"><label htmlFor={id}>{label}</label>{enlace}</div> : <label htmlFor={id}>{label}</label>}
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
  { etiqueta: "12 caracteres o más", mensaje: "Usa entre 12 y 128 caracteres.", cumple: (valor: string) => {
    const longitud = [...valor].length;
    return longitud >= 12 && longitud <= 128;
  } },
  { etiqueta: "Un número", mensaje: "Incluye al menos un número.", cumple: (valor: string) => /\p{Nd}/u.test(valor) },
  { etiqueta: "Un carácter especial", mensaje: "Incluye al menos un carácter especial.", cumple: (valor: string) => /[\p{P}\p{S}]/u.test(valor) },
];

const fuerzas = ["débil", "media", "buena", "fuerte"];

export function PasswordChecklist({ value }: { value: string }) {
  const cumplidos = requisitosContrasena.filter(({ cumple }) => cumple(value)).length;
  const fuerza = value ? Math.max(1, cumplidos + (cumplidos === 3 && [...value].length >= 16 ? 1 : 0)) : 0;
  return (
    <div className="password-strength">
      <span>Fuerza: {fuerza ? fuerzas[fuerza - 1] : "sin evaluar"}</span>
      <div aria-hidden="true" className={`password-meter nivel-${fuerza}`}><i /><i /><i /><i /></div>
      <ul aria-label="Requisitos de contraseña">
        {requisitosContrasena.map(({ etiqueta, cumple }) => {
          const valido = cumple(value);
          return <li className={valido ? "valid" : ""} key={etiqueta}>
            {valido ? <Check aria-hidden="true" size={15} /> : <Info aria-hidden="true" size={15} />}{etiqueta}
          </li>;
        })}
      </ul>
    </div>
  );
}
