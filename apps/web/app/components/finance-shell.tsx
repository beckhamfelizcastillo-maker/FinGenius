import Link from "next/link";
import { ArrowLeftRight, ChartNoAxesCombined } from "lucide-react";
import { Brand } from "@/app/components/brand";

export type SeccionFinanzas = "inicio" | "movimientos";

const enlaces = [
  { href: "/inicio", nombre: "Inicio", clave: "inicio" as const, Icono: ChartNoAxesCombined },
  { href: "/movimientos", nombre: "Movimientos", clave: "movimientos" as const, Icono: ArrowLeftRight },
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
          <time dateTime={new Date().toISOString()}>{fechaDeHoy()}</time>
        </header>
        <main className="finance-content">{children}</main>
        <footer className="finance-footer">
          <span>FinGenius <span aria-hidden="true">·</span> República Dominicana</span>
          <span>Tu información permanece privada y segura</span>
        </footer>
      </div>
    </div>
  );
}
