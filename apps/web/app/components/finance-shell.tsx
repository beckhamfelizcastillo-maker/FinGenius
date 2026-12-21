"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ArrowLeftRight, ChartNoAxesCombined, Tags, Wallet } from "lucide-react";
import { Brand } from "@/app/components/brand";
import { FormMessage } from "@/app/components/form-controls";
import { CLAVE_RESPALDOS, enviarIdentidad, mensajeIdentidad, retornoInterno } from "@/app/lib/identidad-api";
import type { RespaldosMfa } from "@/app/lib/identidad-api";

export type SeccionFinanzas = "inicio" | "movimientos" | "cuentas" | "categorias";

const enlaces = [
  { href: "/inicio", nombre: "Inicio", clave: "inicio" as const, Icono: ChartNoAxesCombined },
  { href: "/movimientos", nombre: "Movimientos", clave: "movimientos" as const, Icono: ArrowLeftRight },
  { href: "/cuentas", nombre: "Cuentas", clave: "cuentas" as const, Icono: Wallet },
  { href: "/categorias", nombre: "Categorías", clave: "categorias" as const, Icono: Tags },
];

function fechaDeHoy() {
  return new Intl.DateTimeFormat("es-DO", {
    weekday: "long",
    day: "numeric",
    month: "long",
    year: "numeric",
    timeZone: "America/Santo_Domingo",
  }).format(new Date());
}

export function FinanceShell({
  activa,
  children,
}: Readonly<{ activa: SeccionFinanzas; children: React.ReactNode }>) {
  const router = useRouter();
  const [respaldos, guardarRespaldos] = useState<RespaldosMfa>();
  const [cerrando, guardarCerrando] = useState(false);
  const [error, guardarError] = useState("");
  const contenido = useRef<HTMLElement>(null);
  const dialogo = useRef<HTMLDialogElement>(null);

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
      <aside className="finance-sidebar">
        <Brand href="/inicio" />
        <p className="finance-sidebar-label">TU ESPACIO</p>
        <nav aria-label="Navegación principal" className="finance-nav">
          {enlaces.map(({ href, nombre, clave, Icono }) => (
            <Link
              aria-current={activa === clave ? "page" : undefined}
              className={activa === clave ? "finance-nav-link active" : "finance-nav-link"}
              href={href}
              key={href}
            >
              <Icono aria-hidden="true" size={19} strokeWidth={1.9} />
              <span>{nombre}</span>
            </Link>
          ))}
        </nav>
        <div className="finance-sidebar-foot">
          <span aria-hidden="true" className="finance-avatar">FG</span>
          <span><strong>FinGenius</strong><small>Finanzas personales</small></span>
        </div>
      </aside>

      <div className="finance-main">
        <header className="finance-topbar">
          <div className="finance-mobile-brand"><Brand compact href="/inicio" /></div>
          <p className="finance-breadcrumb"><Link href="/inicio">FinGenius</Link><span aria-hidden="true">/</span><span>Mi espacio</span></p>
          <div className="finance-session">
            <time>{fechaDeHoy()}</time>
            <button className="text-action" disabled={cerrando} onClick={cerrarSesion} type="button">Cerrar sesión</button>
          </div>
        </header>
        <main className="finance-content" ref={contenido} tabIndex={-1}>
          {error && <FormMessage tone="error">{error}</FormMessage>}
          {children}
        </main>
        <footer className="finance-footer">
          <span>FinGenius <span aria-hidden="true">·</span> República Dominicana</span>
          <span>Tu información permanece privada y segura</span>
        </footer>
      </div>
      {respaldos && (
        <dialog aria-labelledby="titulo-respaldos" aria-describedby="instrucciones-respaldos" className="form-card backup-dialog"
          ref={dialogo} onCancel={(evento) => evento.preventDefault()}>
          <div className="form-card-heading"><h2 id="titulo-respaldos">Códigos de respaldo</h2></div>
          <p id="instrucciones-respaldos">Guárdalos en un lugar seguro. Cada código funciona una sola vez.</p>
          <ul className="backup-code-list">{respaldos.codigosRespaldo.map((codigo) => <li key={codigo}><code>{codigo}</code></li>)}</ul>
          <button className="button button-primary form-submit" onClick={confirmarGuardado} type="button">Ya los guardé</button>
        </dialog>
      )}
    </div>
  );
}
