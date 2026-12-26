"use client";

import { createContext, useContext, useEffect, useRef, useState, useSyncExternalStore } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { CalendarDays, House, List, Search } from "lucide-react";
import { Brand } from "@/app/components/brand";
import { FormMessage } from "@/app/components/form-controls";
import { CLAVE_RESPALDOS, consultarNombre, enviarIdentidad, mensajeIdentidad, retornoInterno } from "@/app/lib/identidad-api";
import type { RespaldosMfa } from "@/app/lib/identidad-api";

export type SeccionFinanzas = "inicio" | "movimientos" | "cuentas" | "categorias";

const enlaces = [
  { href: "/inicio", nombre: "Inicio", Icono: House, secciones: ["inicio"] },
  { href: "/movimientos", nombre: "Movimientos", Icono: List, secciones: ["movimientos", "cuentas", "categorias"] },
];

const pestanas: { href: string; nombre: string; clave: SeccionFinanzas }[] = [
  { href: "/movimientos", nombre: "Transacciones", clave: "movimientos" },
  { href: "/cuentas", nombre: "Cuentas", clave: "cuentas" },
  { href: "/categorias", nombre: "Categorías y etiquetas", clave: "categorias" },
];

const migas: Record<SeccionFinanzas, string> = {
  inicio: "Inicio / Resumen",
  movimientos: "Movimientos / Transacciones",
  cuentas: "Movimientos / Cuentas",
  categorias: "Movimientos / Categorías y etiquetas",
};

function fechaDeHoy() {
  const texto = new Intl.DateTimeFormat("es-DO", {
    weekday: "short", day: "numeric", month: "short", year: "numeric", timeZone: "America/Santo_Domingo",
  }).format(new Date()).replace(/,|\.| de/g, "");
  return texto.charAt(0).toUpperCase() + texto.slice(1);
}

const sinCambios = () => () => undefined;

function iniciales(nombre: string) {
  const palabras = nombre.trim().split(/\s+/);
  return (palabras[0].charAt(0) + (palabras.length > 1 ? palabras[palabras.length - 1].charAt(0) : "")).toUpperCase();
}

const NombreUsuario = createContext("");
export const useNombreUsuario = () => useContext(NombreUsuario);

export function PestanasMovimientos({ activa }: { activa: SeccionFinanzas }) {
  return (
    <nav aria-label="Secciones de movimientos" className="finance-tabs">
      {pestanas.map(({ href, nombre, clave }) => (
        <Link aria-current={activa === clave ? "page" : undefined} className={activa === clave ? "finance-tab active" : "finance-tab"} href={href} key={href}>{nombre}</Link>
      ))}
    </nav>
  );
}

export function FinanceShell({
  activa,
  children,
}: Readonly<{ activa: SeccionFinanzas; children: React.ReactNode }>) {
  const router = useRouter();
  const [respaldos, guardarRespaldos] = useState<RespaldosMfa>();
  const [cerrando, guardarCerrando] = useState(false);
  const [error, guardarError] = useState("");
  const [nombre, guardarNombre] = useState("");
  // Las páginas se generan al compilar: la fecha solo es válida en el navegador.
  const fecha = useSyncExternalStore(sinCambios, fechaDeHoy, () => "");
  const contenido = useRef<HTMLElement>(null);
  const buscador = useRef<HTMLInputElement>(null);
  const dialogo = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const control = new AbortController();
    // Sin nombre la pantalla sigue siendo útil; cada página ya resuelve la sesión vencida.
    consultarNombre(control.signal).then(guardarNombre, () => undefined);
    return () => control.abort();
  }, []);

  useEffect(() => {
    function alPulsar(evento: KeyboardEvent) {
      if (!(evento.ctrlKey || evento.metaKey) || evento.key.toLowerCase() !== "k") return;
      evento.preventDefault();
      buscador.current?.focus();
    }
    window.addEventListener("keydown", alPulsar);
    return () => window.removeEventListener("keydown", alPulsar);
  }, []);

  useEffect(() => {
    if (activa !== "inicio") return;
    let vigente = true;
    queueMicrotask(() => {
      if (!vigente) return;
      const guardados = sessionStorage.getItem(CLAVE_RESPALDOS);
      if (guardados) guardarRespaldos(JSON.parse(guardados) as RespaldosMfa);
    });
    return () => { vigente = false; };
  }, [activa]);

  useEffect(() => {
    if (respaldos && dialogo.current && !dialogo.current.open) dialogo.current.showModal();
  }, [respaldos]);

  function confirmarGuardado() {
    const retorno = retornoInterno(respaldos?.retorno);
    sessionStorage.removeItem(CLAVE_RESPALDOS);
    dialogo.current?.close();
    guardarRespaldos(undefined);
    if (retorno === "/inicio") contenido.current?.focus();
    else router.replace(retorno);
  }

  async function cerrarSesion() {
    guardarError("");
    guardarCerrando(true);
    try {
      await enviarIdentidad("/logout");
      sessionStorage.removeItem(CLAVE_RESPALDOS);
      window.location.replace("/iniciar-sesion");
    } catch (fallo) {
      guardarError(mensajeIdentidad(fallo));
      guardarCerrando(false);
    }
  }

  return (
    <div className="finance-layout">
      <aside className="finance-rail">
        <Brand href="/inicio" simbolo />
        <nav aria-label="Navegación principal" className="finance-nav">
          {enlaces.map(({ href, nombre: texto, Icono, secciones }) => {
            const actual = secciones.includes(activa);
            return (
              <Link aria-current={actual ? "page" : undefined} className={actual ? "finance-nav-link active" : "finance-nav-link"} href={href} key={href}>
                <Icono aria-hidden="true" size={22} strokeWidth={1.7} />
                <span>{texto}</span>
              </Link>
            );
          })}
        </nav>
        <div className="finance-account">
          <button className="finance-logout" disabled={cerrando} onClick={cerrarSesion} type="button">Cerrar sesión</button>
          {nombre && <span aria-label={nombre} className="finance-avatar" role="img" title={nombre}>{iniciales(nombre)}</span>}
        </div>
      </aside>

      <div className="finance-main">
        <header className="finance-topbar">
          <p className="finance-breadcrumb">{migas[activa]}</p>
          <form action="/movimientos" className="finance-search" role="search">
            <Search aria-hidden="true" size={18} />
            <input aria-label="Buscar transacciones" name="buscar" placeholder="Buscar transacciones…" ref={buscador} type="search" />
            <kbd aria-hidden="true">Ctrl K</kbd>
          </form>
          <span className="finance-date"><CalendarDays aria-hidden="true" size={17} />{fecha}</span>
        </header>
        <main className="finance-content" ref={contenido} tabIndex={-1}>
          {error && <FormMessage tone="error">{error}</FormMessage>}
          <NombreUsuario value={nombre}>{children}</NombreUsuario>
        </main>
      </div>
      {respaldos && (
        <dialog aria-labelledby="titulo-respaldos" aria-describedby="instrucciones-respaldos" className="backup-dialog"
          ref={dialogo} onCancel={(evento) => evento.preventDefault()}>
          <h2 id="titulo-respaldos">Códigos de respaldo</h2>
          <p id="instrucciones-respaldos">Guárdalos en un lugar seguro. Cada código funciona una sola vez.</p>
          <ul className="backup-code-list">{respaldos.codigosRespaldo.map((codigo) => <li key={codigo}><code>{codigo}</code></li>)}</ul>
          <button className="button button-primary form-submit" onClick={confirmarGuardado} type="button">Ya los guardé</button>
        </dialog>
      )}
    </div>
  );
}
