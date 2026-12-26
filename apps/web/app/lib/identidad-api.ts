import { ErrorApi } from "@/app/lib/finanzas-api";

export const VERSION_TERMINOS = "1";
export const CLAVE_DESAFIO_CORREO = "fingenius-desafio-correo";
export const CLAVE_RETORNO_GOOGLE = "fingenius-retorno-google";
export const CLAVE_RESPALDOS = "fingenius-codigos-respaldo";

export type DesafioCorreo = { desafioId: string; correo: string };
export type ConfiguracionMfa = { secreto: string; uri: string };
export type RespaldosMfa = { codigosRespaldo: string[]; retorno: string };
export type PasoMfa = "configurar_mfa" | "resolver_mfa" | "sesion_abierta";
export type RespuestaLogin = { siguientePaso: PasoMfa }
  | { siguientePaso: "verificar_correo"; desafioId: string };

const base = "/api/identidad";

export async function enviarIdentidad<T = void>(ruta: string, datos: object = {}): Promise<T> {
  const respuesta = await fetch(base + ruta, {
    method: "POST",
    credentials: "same-origin",
    cache: "no-store",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(datos),
  });
  if (!respuesta.ok) {
    const problema: { title?: string; errors?: Record<string, string[]>; intentosRestantes?: number } =
      await respuesta.json().catch(() => ({}));
    const restantes = typeof problema.intentosRestantes === "number"
      ? ` Intentos restantes: ${problema.intentosRestantes}.` : "";
    const mensaje = Object.values(problema.errors ?? {}).flat().join(" ") || problema.title;
    throw new ErrorApi((mensaje ?? "No se pudo completar la solicitud.") + restantes, respuesta.status, problema.errors);
  }
  const texto = await respuesta.text();
  return (texto ? JSON.parse(texto) : undefined) as T;
}

export async function consultarNombre(signal?: AbortSignal): Promise<string> {
  const respuesta = await fetch("/api/identidad/sesion", { cache: "no-store", credentials: "include", signal });
  return respuesta.ok ? (await respuesta.json() as { nombre: string }).nombre : "";
}

export function mensajeIdentidad(error: unknown, esLogin = false): string {
  if (error instanceof ErrorApi) {
    if (error.status === 401) return esLogin
      ? "El correo o la contraseña no son correctos."
      : "El paso venció. Inicia sesión otra vez.";
    if (error.status === 423) return "Bloqueado hasta verificar tu identidad. Contacta a soporte para desbloquear la cuenta.";
    if (error.status === 429) return "Demasiadas solicitudes. Espera un minuto y vuelve a intentarlo.";
    return error.message;
  }
  return "No se pudo completar la solicitud. Intenta de nuevo.";
}

export function retornoInterno(valor: unknown): string {
  if (typeof valor !== "string" || !/^\/(?![/\\])/.test(valor)) return "/inicio";
  const origen = "https://fingenius.invalid";
  try {
    const url = new URL(valor, origen);
    if (url.origin === origen && !url.pathname.startsWith("//")) return url.pathname + url.search + url.hash;
  } catch {
    return "/inicio";
  }
  return "/inicio";
}

export function conRetorno(ruta: string, retorno: string): string {
  if (retorno === "/inicio") return ruta;
  return `${ruta}${ruta.includes("?") ? "&" : "?"}retorno=${encodeURIComponent(retorno)}`;
}

export function rutaDelAcceso(paso: PasoMfa, retorno: string): string {
  if (paso === "configurar_mfa") return conRetorno("/configurar-segundo-factor", retorno);
  if (paso === "resolver_mfa") return conRetorno("/verificar-codigo", retorno);
  return retorno;
}

export async function iniciarGoogle(retorno: string, aceptaTerminos: boolean): Promise<void> {
  const ruta = `${base}/google/iniciar${aceptaTerminos ? `?aceptaTerminos=true&versionTerminos=${VERSION_TERMINOS}` : ""}`;
  const respuesta = await fetch(ruta, { redirect: "manual", credentials: "omit", cache: "no-store" });
  if (respuesta.type === "opaqueredirect") {
    sessionStorage.setItem(CLAVE_RETORNO_GOOGLE, retorno);
    window.location.assign(new URL(ruta, window.location.origin));
    return;
  }
  throw new ErrorApi(respuesta.status === 503
    ? "El acceso con Google no está disponible. Puedes usar tu correo y contraseña."
    : "No se pudo iniciar el acceso con Google. Intenta de nuevo.", respuesta.status);
}
