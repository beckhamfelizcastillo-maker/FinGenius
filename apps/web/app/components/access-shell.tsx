import type { ReactNode } from "react";
import Link from "next/link";
import { CircleHelp, LockKeyhole, Mail, UserRound } from "lucide-react";
import { Brand } from "@/app/components/brand";
import { MotionToggle } from "@/app/components/motion-toggle";

export type AccessPage = "registro" | "login" | "recuperacion" | "codigo" | "seguridad";

const accessLinks: { href: string; label: string; icon: typeof UserRound; page: AccessPage }[] = [
  { href: "/registro", label: "Registro", icon: UserRound, page: "registro" },
  { href: "/iniciar-sesion", label: "Iniciar sesión", icon: LockKeyhole, page: "login" },
  { href: "/recuperacion", label: "Recuperación", icon: Mail, page: "recuperacion" },
];

export function AccessShell({
  active,
  breadcrumb,
  title,
  description,
  children,
  aside,
}: {
  active: AccessPage;
  breadcrumb: string;
  title: string;
  description: string;
  children: ReactNode;
  aside?: ReactNode;
}) {
  const today = new Intl.DateTimeFormat("es-DO", {
    weekday: "long",
    day: "numeric",
    month: "short",
    year: "numeric",
    timeZone: "America/Santo_Domingo",
  }).format(new Date());

  return (
    <main className="access-layout">
      <aside className="access-sidebar">
        <Brand />
        <div className="sidebar-divider" />
        <p className="sidebar-label">ACCESO</p>
        <nav aria-label="Navegación de acceso" className="access-nav">
          {accessLinks.map(({ href, icon: Icon, label, page }) => (
            <Link aria-current={active === page ? "page" : undefined} className={active === page ? "access-nav-link active" : "access-nav-link"} href={href} key={href}>
              <Icon aria-hidden="true" size={22} strokeWidth={1.8} />
              <span>{label}</span>
            </Link>
          ))}
        </nav>
        <Link className="sidebar-help" href="/recuperacion">
          <CircleHelp aria-hidden="true" size={20} />
          Ayuda sin iniciar sesión
        </Link>
        <div className="sidebar-footer">
          <div className="sidebar-footer-mark">FG</div>
          <div>
            <strong>FinGenius</strong>
            <span>Acceso seguro</span>
          </div>
        </div>
      </aside>

      <section className="access-main">
        <header className="access-topbar">
          <div className="mobile-access-brand"><Brand compact /></div>
          <p className="breadcrumb"><Link href="/">FinGenius</Link><span>/</span><span>Mi cuenta</span><span>/</span><strong>{breadcrumb}</strong></p>
          <time>{today}</time>
        </header>

        <nav aria-label="Navegación de acceso" className="mobile-access-nav">
          {accessLinks.map(({ href, label, page }) => (
            <Link aria-current={active === page ? "page" : undefined} className={active === page ? "mobile-access-link active" : "mobile-access-link"} href={href} key={href}>{label}</Link>
          ))}
        </nav>

        <div className="access-heading">
          <h1>{title}</h1>
          <p>{description}</p>
        </div>

        <div className="access-columns">
          <div className="access-primary">{children}</div>
          {aside && <aside aria-label="Información de seguridad" className="access-aside">{aside}</aside>}
        </div>

        <footer className="access-footer">
          <span>FinGenius <span aria-hidden="true">·</span> República Dominicana</span>
          <MotionToggle />
        </footer>
      </section>
    </main>
  );
}

export function DarkInfoCard({ eyebrow, title, description, footer = "FinGenius  /  Cuenta personal" }: { eyebrow: string; title: string; description: string; footer?: string }) {
  return (
    <section className="dark-info-card">
      <span className="dark-card-watermark" aria-hidden="true">∞</span>
      <p className="dark-card-eyebrow">{eyebrow}</p>
      <h2>{title}</h2>
      <p className="dark-card-description">{description}</p>
      <div className="dark-card-rule" />
      <p className="dark-card-footer">{footer}</p>
    </section>
  );
}

export function InfoList({ title, items }: { title: string; items: { title: string; description: string }[] }) {
  return (
    <section className="info-list-card">
      <h2>{title}</h2>
      <ul>
        {items.map((item) => (
          <li key={item.title}>
            <strong>{item.title}</strong>
            <span>{item.description}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
