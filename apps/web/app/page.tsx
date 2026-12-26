import Link from "next/link";
import { ArrowUpRight } from "lucide-react";
import { Brand } from "@/app/components/brand";
import { LandingHeader } from "@/app/components/landing-header";
import { LandingHero, LandingSections } from "@/app/components/landing-motion";
import { MotionToggle } from "@/app/components/motion-toggle";

export default function LandingPage() {
  return (
    <main className="landing-page">
      <LandingHeader />
      <div className="landing-shell"><LandingHero /></div>
      <LandingSections />
      <section className="security-section" id="seguridad">
        <div className="security-seal"><span>FG</span></div>
        <div><span className="section-kicker">TU INFORMACIÓN ES TUYA</span><h2>La confianza también se construye.</h2><p>Protegemos tus datos y te damos control sobre cómo se usan. FinGenius nunca necesita tus claves bancarias ni el número completo de tu tarjeta.</p></div>
        <Link className="text-link" href="/registro">Conoce FinGenius <ArrowUpRight aria-hidden="true" size={17} /></Link>
      </section>
      <footer className="landing-footer">
        <div className="landing-footer-top">
          <div><Brand /><p>Finanzas personales con más claridad.</p></div>
          <span className="footer-origin">República Dominicana</span>
        </div>
        <div className="landing-footer-bottom"><span>© {new Date().getFullYear()} FinGenius · República Dominicana</span><Link href="/recuperacion">Recuperar acceso</Link><MotionToggle /></div>
      </footer>
    </main>
  );
}
