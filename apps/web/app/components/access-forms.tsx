"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Eye, EyeOff, ShieldCheck } from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import { zodResolver } from "@hookform/resolvers/zod";
import { useForm, useWatch } from "react-hook-form";
import type { UseFormRegisterReturn } from "react-hook-form";
import { z } from "zod";
import { GoogleMark } from "@/app/components/brand";
import { Field, FormMessage, PasswordChecklist, TextInput, requisitosContrasena } from "@/app/components/form-controls";
import { ErrorApi } from "@/app/lib/finanzas-api";
import {
  CLAVE_DESAFIO_CORREO, CLAVE_RESPALDOS, CLAVE_RETORNO_GOOGLE, VERSION_TERMINOS,
  conRetorno, enviarIdentidad, iniciarGoogle, mensajeIdentidad, retornoInterno, rutaDelAcceso,
} from "@/app/lib/identidad-api";
import type { ConfiguracionMfa, DesafioCorreo, RespaldosMfa, RespuestaLogin } from "@/app/lib/identidad-api";

const correoValido = z.string().trim().email("Escribe un correo válido.");
const contrasenaValida = z.string().superRefine((valor, contexto) => {
  for (const requisito of requisitosContrasena) {
    if (!requisito.cumple(valor)) contexto.addIssue({ code: "custom", message: requisito.mensaje });
  }
});
const nuevaContrasena = z.object({ contrasena: contrasenaValida, confirmacion: z.string() })
  .refine(({ contrasena, confirmacion }) => contrasena === confirmacion, {
    message: "Las contraseñas deben coincidir.", path: ["confirmacion"],
  });
const registro = nuevaContrasena.safeExtend({
  nombre: z.string().trim().min(1, "Escribe tu nombre."),
  correo: correoValido,
  aceptaTerminos: z.boolean().refine(Boolean, "Debes aceptar los términos para continuar."),
});
const acceso = z.object({ correo: correoValido, contrasena: z.string().min(1, "Escribe tu contraseña.") });
const recuperacion = z.object({ correo: correoValido });
const codigoValido = z.string().regex(/^\d{6}$/, "Escribe el código de seis dígitos.");
const verificacion = z.object({ codigo: z.string().trim().min(1, "Escribe el código."), confiarDispositivo: z.boolean() });

function CampoContrasena({ id, etiqueta, registro, error, actual }: {
  id: string; etiqueta: string; registro: UseFormRegisterReturn; error?: string; actual?: boolean;
}) {
  const [visible, mostrar] = useState(false);
  return (
    <Field id={id} label={etiqueta} error={error}>
      <div className="password-input-wrap">
        <TextInput id={id} autoComplete={actual ? "current-password" : "new-password"} type={visible ? "text" : "password"}
          {...registro} aria-invalid={Boolean(error)} aria-describedby={error ? id + "-error" : undefined} />
        <button aria-label={visible ? "Ocultar " + etiqueta.toLowerCase() : "Mostrar " + etiqueta.toLowerCase()}
          className="password-toggle" onClick={() => mostrar(!visible)} type="button">
          {visible ? <EyeOff aria-hidden="true" size={19} /> : <Eye aria-hidden="true" size={19} />}
        </button>
      </div>
    </Field>
  );
}

function BotonGoogle({ alta = false, retorno = "/inicio", validarTerminos, deshabilitado }: {
  alta?: boolean; retorno?: string; validarTerminos?: () => Promise<boolean>; deshabilitado: boolean;
}) {
  const [error, guardarError] = useState("");
  const [enCurso, guardarEnCurso] = useState(false);

  async function continuar() {
    guardarError("");
    guardarEnCurso(true);
    try {
      if (!validarTerminos || await validarTerminos()) await iniciarGoogle(retorno, alta);
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
    } finally {
      guardarEnCurso(false);
    }
  }

  return (
    <>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      <button className={alta ? "google-button register-google" : "google-button"} disabled={deshabilitado || enCurso}
        onClick={continuar} type="button">
        <GoogleMark />{alta ? "Registrarme con Google" : "Continuar con Google"}
      </button>
    </>
  );
}

export function RegisterForm({ retorno = "/inicio" }: { retorno?: string }) {
  const router = useRouter();
  const [error, guardarError] = useState("");
  const { control, register, handleSubmit, trigger, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(registro),
    defaultValues: { nombre: "", correo: "", contrasena: "", confirmacion: "", aceptaTerminos: false },
  });
  const contrasena = useWatch({ control, name: "contrasena" });

  async function registrar(datos: z.infer<typeof registro>) {
    guardarError("");
    try {
      const { desafioId } = await enviarIdentidad<{ desafioId: string }>("/registro", { ...datos, versionTerminos: VERSION_TERMINOS });
      sessionStorage.setItem(CLAVE_DESAFIO_CORREO, JSON.stringify({ desafioId, correo: datos.correo }));
      router.replace(conRetorno("/verificar-codigo?origen=registro", retorno));
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
    }
  }

  return (
    <section className="form-card">
      <div className="form-card-heading"><h2>Datos de registro</h2></div>
      <BotonGoogle alta retorno={retorno} deshabilitado={isSubmitting}
        validarTerminos={() => trigger("aceptaTerminos", { shouldFocus: true })} />
      <div className="form-divider"><span>o con tu correo</span></div>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      <form noValidate onSubmit={handleSubmit(registrar)}>
        <Field id="nombre" label="Nombre" error={errors.nombre?.message}>
          <TextInput autoComplete="name" id="nombre" {...register("nombre")}
            aria-invalid={Boolean(errors.nombre)} aria-describedby={errors.nombre ? "nombre-error" : undefined} />
        </Field>
        <Field id="registro-correo" label="Correo electrónico" error={errors.correo?.message}>
          <TextInput autoComplete="email" id="registro-correo" type="email" {...register("correo")}
            aria-invalid={Boolean(errors.correo)} aria-describedby={errors.correo ? "registro-correo-error" : undefined} />
        </Field>
        <CampoContrasena id="registro-contrasena" etiqueta="Contraseña" registro={register("contrasena")} error={errors.contrasena?.message} />
        <PasswordChecklist value={contrasena} />
        <CampoContrasena id="registro-confirmacion" etiqueta="Confirmar contraseña" registro={register("confirmacion")} error={errors.confirmacion?.message} />
        <label className="checkbox-row terms-row">
          <input type="checkbox" {...register("aceptaTerminos")} aria-invalid={Boolean(errors.aceptaTerminos)}
            aria-describedby={errors.aceptaTerminos ? "terminos-error" : undefined} />
          <span>Acepto los <strong>Términos de uso</strong> y el <strong>Aviso de privacidad</strong>.</span>
        </label>
        {errors.aceptaTerminos && <span className="field-error" id="terminos-error" role="alert">{errors.aceptaTerminos.message}</span>}
        <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">Crear cuenta</button>
      </form>
      <p className="form-switch">¿Ya tienes cuenta? <Link href={conRetorno("/iniciar-sesion", retorno)}>Inicia sesión</Link></p>
    </section>
  );
}

export function LoginForm({ retorno }: { retorno: string }) {
  const router = useRouter();
  const [error, guardarError] = useState("");
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(acceso), defaultValues: { correo: "", contrasena: "" },
  });

  async function ingresar(datos: z.infer<typeof acceso>) {
    guardarError("");
    try {
      const resultado = await enviarIdentidad<RespuestaLogin>("/login", datos);
      sessionStorage.removeItem(CLAVE_RESPALDOS);
      if (resultado.siguientePaso === "verificar_correo") {
        sessionStorage.setItem(CLAVE_DESAFIO_CORREO, JSON.stringify({ desafioId: resultado.desafioId, correo: datos.correo }));
        router.replace(conRetorno("/verificar-codigo?origen=registro", retorno));
        return;
      }
      sessionStorage.removeItem(CLAVE_DESAFIO_CORREO);
      router.replace(rutaDelAcceso(resultado.siguientePaso, retorno));
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo, true));
    }
  }

  return (
    <section className="form-card">
      <div className="form-card-heading"><h2>Datos de acceso</h2><p>Usa el método que elegiste al registrarte.</p></div>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      <form noValidate onSubmit={handleSubmit(ingresar)}>
        <Field id="acceso-correo" label="Correo electrónico" error={errors.correo?.message}>
          <TextInput autoComplete="email" id="acceso-correo" type="email" {...register("correo")}
            aria-invalid={Boolean(errors.correo)} aria-describedby={errors.correo ? "acceso-correo-error" : undefined} />
        </Field>
        <CampoContrasena id="acceso-contrasena" etiqueta="Contraseña" registro={register("contrasena")} error={errors.contrasena?.message} actual />
        <div className="login-options"><Link href="/recuperacion">¿Olvidaste tu contraseña?</Link></div>
        <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">Iniciar sesión</button>
        <BotonGoogle retorno={retorno} deshabilitado={isSubmitting} />
      </form>
      <p className="form-switch">¿Aún no tienes cuenta? <Link href={conRetorno("/registro", retorno)}>Crea tu cuenta</Link></p>
    </section>
  );
}

export function RecoveryForm() {
  const [enviado, guardarEnviado] = useState(false);
  const [error, guardarError] = useState("");
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(recuperacion), defaultValues: { correo: "" },
  });

  async function solicitarEnlace(datos: z.infer<typeof recuperacion>) {
    guardarError("");
    guardarEnviado(false);
    try {
      await enviarIdentidad("/recuperacion", datos);
      guardarEnviado(true);
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
    }
  }

  return (
    <section className="form-card">
      <div className="form-card-heading"><h2>Correo de recuperación</h2></div>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      {enviado && <FormMessage>Si el correo está registrado, recibirás un enlace para recuperar tu acceso.</FormMessage>}
      <form noValidate onSubmit={handleSubmit(solicitarEnlace)}>
        <Field id="recuperacion-correo" label="Correo electrónico" error={errors.correo?.message}>
          <TextInput autoComplete="email" id="recuperacion-correo" type="email" {...register("correo")}
            aria-invalid={Boolean(errors.correo)} aria-describedby={errors.correo ? "recuperacion-correo-error" : undefined} />
        </Field>
        <button className="button button-primary form-submit recovery-submit" disabled={isSubmitting} type="submit">
          {enviado ? "Reenviar enlace" : "Enviar enlace"}
        </button>
      </form>
      <p className="form-switch"><Link href="/iniciar-sesion">Volver al acceso</Link></p>
    </section>
  );
}

export function ConfirmarRecuperacionForm() {
  const [token, guardarToken] = useState<string | null>();
  const [error, guardarError] = useState("");
  const [confirmado, guardarConfirmado] = useState(false);
  const { control, register, handleSubmit, reset, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(nuevaContrasena), defaultValues: { contrasena: "", confirmacion: "" },
  });
  const contrasena = useWatch({ control, name: "contrasena" });

  useEffect(() => {
    let vigente = true;
    queueMicrotask(() => {
      if (!vigente) return;
      const { hash, pathname, search } = window.location;
      if (hash) window.history.replaceState(null, "", pathname + search);
      guardarToken(new URLSearchParams(hash.slice(1)).get("token"));
    });
    return () => { vigente = false; };
  }, []);

  async function confirmar(datos: z.infer<typeof nuevaContrasena>) {
    guardarError("");
    try {
      await enviarIdentidad("/recuperacion/confirmar", { token, ...datos });
      sessionStorage.removeItem(CLAVE_RESPALDOS);
      reset();
      guardarToken(null);
      guardarConfirmado(true);
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.errors?.token) guardarToken(null);
      guardarError(mensajeIdentidad(fallo));
    }
  }

  return (
    <section className="form-card">
      {confirmado ? <FormMessage>Contraseña actualizada. Ya puedes iniciar sesión.</FormMessage> : (
        <>
          {token === undefined && <FormMessage tone="info">Leyendo el enlace…</FormMessage>}
          {token === null && <FormMessage tone="error">{error || "El enlace de recuperación no es válido."}</FormMessage>}
          {token === null && <Link className="text-link" href="/recuperacion">Solicitar otro enlace</Link>}
          {token && (
            <>
              {error && <FormMessage tone="error">{error}</FormMessage>}
              <form noValidate onSubmit={handleSubmit(confirmar)}>
                <CampoContrasena id="nueva-contrasena" etiqueta="Nueva contraseña" registro={register("contrasena")} error={errors.contrasena?.message} />
                <PasswordChecklist value={contrasena} />
                <CampoContrasena id="nueva-confirmacion" etiqueta="Confirmar contraseña" registro={register("confirmacion")} error={errors.confirmacion?.message} />
                <button className="button button-primary form-submit" disabled={isSubmitting} type="submit">Cambiar contraseña</button>
              </form>
            </>
          )}
        </>
      )}
      <p className="form-switch"><Link href="/iniciar-sesion">Volver al acceso</Link></p>
    </section>
  );
}

export function OtpForm({ verificarCorreo, retorno }: { verificarCorreo: boolean; retorno: string }) {
  const router = useRouter();
  const [usarRespaldo, guardarUsarRespaldo] = useState(false);
  const [error, guardarError] = useState("");
  const [aviso, guardarAviso] = useState("");
  const [reenviando, guardarReenviando] = useState(false);
  const [terminado, guardarTerminado] = useState(false);
  const { register, handleSubmit, setError, setFocus, resetField, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(verificacion), defaultValues: { codigo: "", confiarDispositivo: false },
  });

  function leerDesafio(): DesafioCorreo {
    const desafio = sessionStorage.getItem(CLAVE_DESAFIO_CORREO);
    if (!desafio) throw new ErrorApi("No hay un código pendiente. Inicia sesión para solicitarlo.", 400);
    return JSON.parse(desafio) as DesafioCorreo;
  }

  async function verificar({ codigo, confiarDispositivo }: z.infer<typeof verificacion>) {
    guardarError("");
    guardarAviso("");
    if (!usarRespaldo && !codigoValido.safeParse(codigo).success) {
      setError("codigo", { message: "Escribe el código de seis dígitos." }, { shouldFocus: true });
      return;
    }
    try {
      if (verificarCorreo) {
        await enviarIdentidad("/correo/verificar", { desafioId: leerDesafio().desafioId, codigo });
        sessionStorage.removeItem(CLAVE_DESAFIO_CORREO);
        router.replace(conRetorno("/iniciar-sesion", retorno));
      } else {
        await enviarIdentidad("/mfa/verificar", {
          ...(usarRespaldo ? { codigoRespaldo: codigo } : { codigo }), confiarDispositivo,
        });
        router.replace(retorno);
      }
      guardarTerminado(true);
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
      if (fallo instanceof ErrorApi && (fallo.status === 401 || fallo.status === 423)) guardarTerminado(true);
      else setFocus("codigo");
    }
  }

  async function reenviar() {
    guardarError("");
    guardarAviso("");
    guardarReenviando(true);
    try {
      const desafio = leerDesafio();
      const { desafioId } = await enviarIdentidad<{ desafioId: string }>("/correo/reenviar", desafio);
      sessionStorage.setItem(CLAVE_DESAFIO_CORREO, JSON.stringify({ ...desafio, desafioId }));
      resetField("codigo");
      setFocus("codigo");
      guardarAviso("Si corresponde, recibirás un nuevo código en tu correo.");
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
    } finally {
      guardarReenviando(false);
    }
  }

  return (
    <section className="form-card otp-card">
      <div className="otp-icon"><ShieldCheck aria-hidden="true" size={24} /></div>
      <div className="form-card-heading">
        <h2>{verificarCorreo ? "Verifica tu correo" : "Escribe tu código"}</h2>
        <p>{verificarCorreo ? "Ingresa el código de 6 dígitos que enviamos a tu correo." : "Usa tu app autenticadora o un código de respaldo."}</p>
      </div>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      {aviso && <FormMessage>{aviso}</FormMessage>}
      <form noValidate onSubmit={handleSubmit(verificar)}>
        <Field id="otp-code" label={usarRespaldo ? "Código de respaldo" : "Código de verificación"} error={errors.codigo?.message}>
          <TextInput autoComplete="one-time-code" autoFocus className={usarRespaldo ? "text-input backup-input" : "text-input otp-input"}
            id="otp-code" inputMode={usarRespaldo ? "text" : "numeric"} maxLength={usarRespaldo ? 20 : 6}
            {...register("codigo")} aria-invalid={Boolean(errors.codigo)} aria-describedby={errors.codigo ? "otp-code-error" : undefined} />
        </Field>
        {!verificarCorreo && (
          <label className="checkbox-row">
            <input type="checkbox" {...register("confiarDispositivo")} />
            <span>Confiar en este dispositivo por 30 días</span>
          </label>
        )}
        <button className="button button-primary form-submit" disabled={isSubmitting || reenviando || terminado} type="submit">
          {verificarCorreo ? "Verificar correo" : "Verificar y entrar"}
        </button>
      </form>
      <p className="form-switch">
        {verificarCorreo ? (
          <button className="text-action" disabled={reenviando || isSubmitting || terminado} onClick={reenviar} type="button">Reenviar código</button>
        ) : (
          <button className="text-action" disabled={isSubmitting || terminado} type="button" onClick={() => {
            guardarUsarRespaldo(!usarRespaldo);
            guardarError("");
            resetField("codigo");
            setFocus("codigo");
          }}>{usarRespaldo ? "Usar la app autenticadora" : "Usar un código de respaldo"}</button>
        )}
      </p>
    </section>
  );
}

export function SetupFactorForm({ retorno }: { retorno: string }) {
  const router = useRouter();
  const peticion = useRef<Promise<ConfiguracionMfa>>(null);
  const [configuracion, guardarConfiguracion] = useState<ConfiguracionMfa>();
  const [error, guardarError] = useState("");
  const [terminado, guardarTerminado] = useState(false);
  const { register, handleSubmit, setFocus, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(z.object({ codigo: codigoValido })), defaultValues: { codigo: "" },
  });

  useEffect(() => {
    let vigente = true;
    peticion.current ??= enviarIdentidad<ConfiguracionMfa>("/mfa/configurar");
    void peticion.current.then(
      (datos) => { if (vigente) guardarConfiguracion(datos); },
      (fallo: unknown) => { if (vigente) guardarError(mensajeIdentidad(fallo)); },
    );
    return () => { vigente = false; };
  }, []);

  async function confirmar({ codigo }: { codigo: string }) {
    guardarError("");
    try {
      const { codigosRespaldo } = await enviarIdentidad<Pick<RespaldosMfa, "codigosRespaldo">>("/mfa/confirmar", { codigo });
      sessionStorage.setItem(CLAVE_RESPALDOS, JSON.stringify({ codigosRespaldo, retorno }));
      guardarTerminado(true);
      router.replace("/inicio");
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
      if (fallo instanceof ErrorApi && fallo.status === 401) guardarTerminado(true);
      else setFocus("codigo");
    }
  }

  return (
    <section className="form-card">
      <div className="form-card-heading"><h2>Activa el segundo factor</h2></div>
      {error && <FormMessage tone="error">{error}</FormMessage>}
      {!configuracion && !error && <FormMessage tone="info">Preparando la configuración…</FormMessage>}
      {configuracion && (
        <>
          <div className="setup-instructions">
            <QRCodeSVG value={configuracion.uri} size={112} marginSize={4} title="Código QR para la app autenticadora" />
            <div><strong>Escanea el código con tu app autenticadora</strong><p>Clave manual <code>{configuracion.secreto}</code></p></div>
          </div>
          <form noValidate onSubmit={handleSubmit(confirmar)}>
            <Field id="setup-code" label="Código de verificación" error={errors.codigo?.message}>
              <TextInput autoComplete="one-time-code" autoFocus className="text-input otp-input" id="setup-code" inputMode="numeric"
                maxLength={6} {...register("codigo")} aria-invalid={Boolean(errors.codigo)}
                aria-describedby={errors.codigo ? "setup-code-error" : undefined} />
            </Field>
            <button className="button button-primary form-submit" disabled={isSubmitting || terminado} type="submit">Activar y continuar</button>
          </form>
        </>
      )}
      {error && <p className="form-switch"><Link href={conRetorno("/iniciar-sesion", retorno)}>Volver al acceso</Link></p>}
    </section>
  );
}

const avisosGoogle: Record<string, string> = {
  cuenta_existente: "El correo ya pertenece a una cuenta. Inicia sesión con el método que elegiste al registrarte.",
  correo_no_verificado: "Google no pudo confirmar tu correo. Puedes registrarte con correo y contraseña.",
  bloqueado: "Bloqueado hasta verificar tu identidad. Contacta a soporte para desbloquear la cuenta.",
  rechazado: "No se pudo verificar tu acceso con Google.",
  cancelado: "Se canceló el acceso con Google.",
};

export function RetornoGoogle({ resultado }: { resultado?: string }) {
  const router = useRouter();
  const procesado = useRef(false);
  const continuar = resultado === "configurar_mfa" || resultado === "resolver_mfa" || resultado === "sesion_abierta";
  const requiereTerminos = resultado === "terminos_requeridos";

  useEffect(() => {
    if (procesado.current) return;
    procesado.current = true;
    const retorno = retornoInterno(sessionStorage.getItem(CLAVE_RETORNO_GOOGLE));
    sessionStorage.removeItem(CLAVE_RETORNO_GOOGLE);
    if (continuar) {
      sessionStorage.removeItem(CLAVE_RESPALDOS);
      sessionStorage.removeItem(CLAVE_DESAFIO_CORREO);
      router.replace(rutaDelAcceso(resultado, retorno));
    }
    if (requiereTerminos) router.replace(conRetorno("/registro", retorno));
  }, [continuar, requiereTerminos, resultado, router]);

  return (
    <section className="form-card">
      {continuar || requiereTerminos ? <FormMessage tone="info">Continuando con el acceso…</FormMessage> : (
        <>
          <FormMessage tone="error">
            {(resultado && Object.hasOwn(avisosGoogle, resultado) ? avisosGoogle[resultado] : undefined)
              ?? "No se pudo completar el acceso con Google. Intenta de nuevo."}
          </FormMessage>
          <Link className="text-link" href={resultado === "correo_no_verificado" ? "/registro" : "/iniciar-sesion"}>
            {resultado === "correo_no_verificado" ? "Ir al registro" : "Volver al acceso"}
          </Link>
        </>
      )}
    </section>
  );
}
