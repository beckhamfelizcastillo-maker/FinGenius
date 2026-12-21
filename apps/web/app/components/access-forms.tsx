"use client";

import { useState } from "react";
import type { ReactNode } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Eye, EyeOff, ShieldCheck } from "lucide-react";
import { zodResolver } from "@hookform/resolvers/zod";
import { useForm, useWatch } from "react-hook-form";
import type { UseFormRegisterReturn } from "react-hook-form";
import { z } from "zod";
import { GoogleMark } from "@/app/components/brand";
import { Field, FormMessage, PasswordChecklist, TextInput } from "@/app/components/form-controls";

const passwordSchema = z.string()
  .min(12, "Usa 12 o más caracteres.")
  .regex(/\d/, "Incluye al menos un número.")
  .regex(/[^A-Za-z0-9]/, "Incluye al menos un símbolo.");

const registerSchema = z.object({
  name: z.string().trim().min(2, "Escribe tu nombre completo."),
  email: z.string().trim().email("Escribe un correo válido."),
  password: passwordSchema,
  confirmPassword: z.string(),
  terms: z.boolean().refine(Boolean, "Debes aceptar los términos para continuar."),
}).superRefine((value, context) => {
  if (value.password !== value.confirmPassword) {
    context.addIssue({ code: "custom", message: "Las contraseñas no coinciden.", path: ["confirmPassword"] });
  }
});

const loginSchema = z.object({
  email: z.string().trim().email("Escribe un correo válido."),
  password: z.string().min(1, "Escribe tu contraseña."),
  remember: z.boolean(),
});

const recoverySchema = z.object({ email: z.string().trim().email("Escribe un correo válido.") });
const otpSchema = z.object({ code: z.string().min(1, "Escribe el código de verificación.").max(9, "El código no tiene el formato esperado.") });

type RegisterValues = z.infer<typeof registerSchema>;
type LoginValues = z.infer<typeof loginSchema>;
type RecoveryValues = z.infer<typeof recoverySchema>;
type OtpValues = z.infer<typeof otpSchema>;

function PreviewNote({ children }: { children: ReactNode }) {
  return <FormMessage tone="info">{children}</FormMessage>;
}

function PasswordField({ id, label, registration, error, autoComplete }: { id: string; label: string; registration: UseFormRegisterReturn; error?: string; autoComplete?: string }) {
  const [visible, setVisible] = useState(false);
  return (
    <Field id={id} label={label} error={error}>
      <div className="password-input-wrap">
        <TextInput autoComplete={autoComplete ?? "new-password"} id={id} type={visible ? "text" : "password"} {...registration} aria-invalid={Boolean(error)} aria-describedby={error ? `${id}-error` : undefined} />
        <button aria-label={visible ? "Ocultar contraseña" : "Mostrar contraseña"} className="password-toggle" onClick={() => setVisible(!visible)} type="button">
          {visible ? <EyeOff size={19} /> : <Eye size={19} />}
        </button>
      </div>
    </Field>
  );
}

export function RegisterForm() {
  const router = useRouter();
  const [showPreview, setShowPreview] = useState(false);
  const [googleDemo, setGoogleDemo] = useState(false);
  const { control, register, handleSubmit, formState: { errors, isSubmitting } } = useForm<RegisterValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: { name: "", email: "", password: "", confirmPassword: "", terms: false },
  });
  const password = useWatch({ control, name: "password" }) || "";

  function onSubmit() {
    setShowPreview(true);
    window.sessionStorage.setItem("fingenius-flow", "registro");
    window.setTimeout(() => router.push("/verificar-codigo?origen=registro"), 450);
  }

  return (
    <section className="form-card">
      <div className="form-card-heading">
        <h2>Datos de registro</h2>
        <p>Completa tus datos para empezar.</p>
      </div>
      {showPreview ? <PreviewNote>Validación completa. Continuarás con la verificación de tu cuenta.</PreviewNote> : null}
      {googleDemo ? <PreviewNote>El registro con Google se conectará con el servicio de identidad.</PreviewNote> : null}
      <button className="google-button register-google" onClick={() => setGoogleDemo(true)} type="button"><GoogleMark />Registrarme con Google</button>
      <div className="form-divider"><span>o con tu correo</span></div>
      <form noValidate onSubmit={handleSubmit(onSubmit)}>
        <Field id="name" label="Nombre" error={errors.name?.message}>
          <TextInput autoComplete="name" id="name" placeholder="Tu nombre completo" {...register("name")} aria-invalid={Boolean(errors.name)} aria-describedby={errors.name ? "name-error" : undefined} />
        </Field>
        <Field id="register-email" label="Correo electrónico" error={errors.email?.message}>
          <TextInput autoComplete="email" id="register-email" placeholder="nombre@correo.com" type="email" {...register("email")} aria-invalid={Boolean(errors.email)} aria-describedby={errors.email ? "register-email-error" : undefined} />
        </Field>
        <PasswordField id="password" label="Contraseña" registration={register("password")} error={errors.password?.message} />
        <PasswordChecklist minLength={12} value={password} />
        <PasswordField id="confirmPassword" label="Confirmar contraseña" registration={register("confirmPassword")} error={errors.confirmPassword?.message} />
        <label className="checkbox-row terms-row">
          <input type="checkbox" {...register("terms")} aria-invalid={Boolean(errors.terms)} aria-describedby={errors.terms ? "terms-error" : undefined} />
          <span>Acepto los <strong>Términos de uso</strong> y el <strong>Aviso de privacidad</strong>.</span>
        </label>
        {errors.terms ? <span className="field-error" id="terms-error">{errors.terms.message}</span> : null}
        <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">Crear cuenta</button>
      </form>
      <p className="form-switch">¿Ya tienes cuenta? <Link href="/iniciar-sesion">Inicia sesión</Link></p>
    </section>
  );
}

export function LoginForm() {
  const router = useRouter();
  const [errorDemo, setErrorDemo] = useState(false);
  const [googleDemo, setGoogleDemo] = useState(false);
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: "", password: "", remember: false },
  });

  function onSubmit() {
    setErrorDemo(false);
    window.sessionStorage.setItem("fingenius-flow", "login");
    router.push("/verificar-codigo?origen=login");
  }

  return (
    <section className="form-card">
      <div className="form-card-heading">
        <h2>Datos de acceso</h2>
        <p>Usa el método que elegiste al registrarte.</p>
      </div>
      {errorDemo ? <FormMessage tone="error"><strong>El correo o la contraseña no son correctos.</strong><br />Te quedan 2 intentos antes de que se bloquee la cuenta.</FormMessage> : null}
      {googleDemo ? <PreviewNote>El acceso con Google se conectará con el servicio de identidad.</PreviewNote> : null}
      <form noValidate onSubmit={handleSubmit(onSubmit)}>
        <Field id="login-email" label="Correo electrónico" error={errors.email?.message}>
          <TextInput autoComplete="email" id="login-email" placeholder="nombre@correo.com" type="email" {...register("email")} aria-invalid={Boolean(errors.email)} aria-describedby={errors.email ? "login-email-error" : undefined} />
        </Field>
        <PasswordField id="login-password" label="Contraseña" registration={register("password")} error={errors.password?.message} autoComplete="current-password" />
        <button className="google-button" onClick={() => setGoogleDemo(true)} type="button"><GoogleMark />Continuar con Google</button>
        <div className="login-options">
          <label className="checkbox-row"><input type="checkbox" {...register("remember")} /><span>Recordar este dispositivo</span></label>
          <Link href="/recuperacion">¿Olvidaste tu contraseña?</Link>
        </div>
        <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">Iniciar sesión</button>
        <button className="button button-secondary demo-error-button" onClick={() => { setErrorDemo(true); setGoogleDemo(false); }} type="button">Probar error de acceso</button>
      </form>
      <p className="form-switch">¿Aún no tienes cuenta? <Link href="/registro">Crea tu cuenta</Link></p>
    </section>
  );
}

export function RecoveryForm() {
  const [submitted, setSubmitted] = useState(false);
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm<RecoveryValues>({
    resolver: zodResolver(recoverySchema),
    defaultValues: { email: "" },
  });

  function onSubmit() {
    setSubmitted(true);
  }

  return (
    <section className="form-card">
      <div className="form-card-heading">
        <h2>Correo de recuperación</h2>
        <p>Te enviaremos un enlace de un solo uso.</p>
      </div>
      {submitted ? <FormMessage>Si el correo está registrado, recibirás un enlace para recuperar tu acceso.</FormMessage> : null}
      <form noValidate onSubmit={handleSubmit(onSubmit)}>
        <Field id="recovery-email" label="Correo electrónico" error={errors.email?.message}>
          <TextInput autoComplete="email" id="recovery-email" placeholder="nombre@correo.com" type="email" {...register("email")} aria-invalid={Boolean(errors.email)} aria-describedby={errors.email ? "recovery-email-error" : undefined} />
        </Field>
        <button className="button button-primary form-submit recovery-submit" disabled={isSubmitting} type="submit">{submitted ? "Reenviar enlace" : "Enviar enlace"}</button>
      </form>
      <p className="form-switch">¿Recordaste tu contraseña? <Link href="/iniciar-sesion">Volver al acceso</Link></p>
    </section>
  );
}

export function OtpForm({ fromRegistration }: { fromRegistration: boolean }) {
  const router = useRouter();
  const [backupMode, setBackupMode] = useState(false);
  const [showSuccess, setShowSuccess] = useState(false);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<OtpValues>({ resolver: zodResolver(otpSchema), defaultValues: { code: "" } });

  function onSubmit(values: OtpValues) {
    const validCode = backupMode ? /^[A-Z0-9]{4}-[A-Z0-9]{4}$/i.test(values.code) : /^\d{6}$/.test(values.code);
    if (!validCode) {
      setError("code", { type: "manual", message: backupMode ? "Usa el formato XXXX-XXXX de tu código de respaldo." : "Escribe los 6 dígitos del código." });
      return;
    }
    setShowSuccess(true);
    if (fromRegistration) window.setTimeout(() => router.push("/configurar-segundo-factor"), 700);
  }

  return (
    <section className="form-card otp-card">
      <div className="otp-icon"><ShieldCheck aria-hidden="true" size={24} /></div>
      <div className="form-card-heading">
        <h2>{fromRegistration ? "Verifica tu correo" : "Escribe tu código"}</h2>
        <p>{fromRegistration ? "Ingresa el código de 6 dígitos que enviamos a tu correo." : "Abre tu app autenticadora y escribe el código de 6 dígitos."}</p>
      </div>
      {showSuccess ? <PreviewNote>{fromRegistration ? "Código validado. Continuando con la configuración de seguridad…" : "Código validado."}</PreviewNote> : null}
      <form noValidate onSubmit={handleSubmit(onSubmit)}>
        <Field id="otp-code" label={backupMode ? "Código de respaldo" : "Código de verificación"} error={errors.code?.message}>
          <TextInput autoComplete="one-time-code" autoFocus className={backupMode ? "text-input backup-input" : "text-input otp-input"} id="otp-code" inputMode={backupMode ? "text" : "numeric"} maxLength={backupMode ? 9 : 6} placeholder={backupMode ? "K7Q2-9WX4" : "000000"} {...register("code", { onChange: () => setShowSuccess(false) })} aria-invalid={Boolean(errors.code)} aria-describedby={errors.code ? "otp-code-error" : undefined} />
        </Field>
        <div className="security-notice"><ShieldCheck aria-hidden="true" size={20} /><span>Detectamos un dispositivo nuevo. Te enviaremos un aviso cuando entres.</span></div>
        <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">{fromRegistration ? "Verificar correo" : "Verificar y entrar"}</button>
      </form>
      <p className="form-switch">¿Perdiste tu segundo factor? <button className="text-action" onClick={() => { setBackupMode(!backupMode); setShowSuccess(false); }} type="button">{backupMode ? "Usa la app autenticadora" : "Usa un código de respaldo"}</button></p>
    </section>
  );
}

export function SetupFactorForm() {
  const router = useRouter();
  const [method, setMethod] = useState<"app" | "email">("app");
  const [copied, setCopied] = useState(false);
  const [activated, setActivated] = useState(false);
  const [setupCode, setSetupCode] = useState("");
  const [setupError, setSetupError] = useState("");

  return (
    <section className="form-card factor-card">
      <div className="factor-progress" aria-label="Paso 2 de 3">
        <span className="complete">1. Correo verificado</span><span className="current">2. Segundo factor</span><span>3. Códigos de respaldo</span>
      </div>
      <div className="form-card-heading"><h2>Activa el segundo factor</h2><p>Elige cómo quieres confirmar que eres tú.</p></div>
      <div className="factor-options" role="group" aria-label="Método de verificación">
        <button aria-pressed={method === "app"} className={method === "app" ? "factor-option selected" : "factor-option"} onClick={() => setMethod("app")} type="button"><ShieldCheck size={20} /><strong>App autenticadora</strong><span>Recomendado</span></button>
        <button aria-pressed={method === "email"} className={method === "email" ? "factor-option selected" : "factor-option"} onClick={() => setMethod("email")} type="button"><span className="factor-option-icon">@</span><strong>Código por correo</strong></button>
      </div>
      <div className="setup-instructions">
        <div aria-label="Código QR de ejemplo" className="qr-placeholder" role="img"><span /></div>
        <div><strong>{method === "app" ? "1. Escanea el código QR" : "1. Revisa tu correo"}</strong><p>{method === "app" ? "2. Escribe el código de 6 dígitos que aparece en tu app." : "Te enviaremos un código de 6 dígitos para confirmar tu dirección."}</p></div>
      </div>
      <Field id="setup-code" label="Código de verificación" error={setupError}>
        <TextInput className="otp-input" id="setup-code" inputMode="numeric" maxLength={6} onChange={(event) => { setSetupCode(event.target.value.replace(/\D/g, "").slice(0, 6)); setSetupError(""); }} placeholder="000000" value={setupCode} aria-invalid={Boolean(setupError)} aria-describedby={setupError ? "setup-code-error" : undefined} />
      </Field>
      <div className="backup-codes">
        <div><strong>Códigos de respaldo</strong><button className="text-action" onClick={() => { void navigator.clipboard?.writeText("K7Q2-9WX4 M3P8-L1ZD R6T4-H2NB"); setCopied(true); }} type="button">{copied ? "Copiados" : "Copiar"}</button></div>
        <div className="backup-code-list"><code>K7Q2-9WX4</code><code>M3P8-L1ZD</code><code>R6T4-H2NB</code></div>
        <p>Cada código funciona una sola vez. Guárdalos en un lugar seguro.</p>
      </div>
      {activated ? <PreviewNote>Segundo factor configurado. Volviendo al acceso…</PreviewNote> : null}
      <button className="button button-primary form-submit" onClick={() => { if (setupCode.length !== 6) { setSetupError("Escribe los 6 dígitos del código para continuar."); return; } setActivated(true); window.setTimeout(() => router.push("/iniciar-sesion"), 800); }} type="button">Activar y continuar</button>
    </section>
  );
}
