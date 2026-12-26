import Link from "next/link";
import { ArrowUpRight } from "lucide-react";
import { Brand } from "@/app/components/brand";

export function LandingHeader() {
  return (
    <header className="landing-header">
      <Brand />
      <nav aria-label="Navegación principal" className="landing-nav">
        <a href="#como-funciona">Cómo funciona</a>
        <a href="#seguridad">Seguridad</a>
      </nav>
      <div className="landing-header-actions">
        <Link className="header-login" href="/iniciar-sesion">Iniciar sesión</Link>
        <Link className="button button-primary header-register" href="/registro">Crea tu cuenta <ArrowUpRight aria-hidden="true" size={16} /></Link>
      </div>
    </header>
  );
}
