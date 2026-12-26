import type { ReactNode } from "react";
import Link from "next/link";
import { ChevronLeft, Eye, LockKeyhole, Mail, Shield, Sparkles } from "lucide-react";
import { Brand } from "@/app/components/brand";

type Enlace = { pregunta?: string; texto: string; href: string };

const pasosRegistro = ["Tus datos", "Verifica tu correo", "Verificación en dos pasos"];
const compromisos = [
  { Icono: LockKeyhole, texto: "Solo leemos alertas de los bancos que autorices. Puedes revocar el permiso cuando quieras." },
  { Icono: Shield, texto: "Verificación en dos pasos desde el primer día." },
  { Icono: Eye, texto: "Nunca guardamos tu clave, el vencimiento ni el número completo de tus tarjetas." },
];

function PanelMarca() {
  return (
    <aside aria-label="Sobre FinGenius" className="access-panel">
      <Brand />
      <p className="access-panel-kicker">Finanzas personales · República Dominicana</p>
      <p className="access-panel-title">Tus gastos se anotan solos.</p>
      <p className="access-panel-lead">Autoriza el correo donde te llegan las alertas del banco y FinGenius organiza cada movimiento. Tú solo confirmas.</p>
      <div aria-hidden="true" className="access-demo">
        <div className="access-demo-mail">
          <strong><Mail size={16} /> alertas@bhd.com.do</strong>
          <span>Consumo aprobado TC ··4417</span>
          <span>RD$3,486.00 · SUPERMERCADO NACIONAL</span>
          <span>04/12 10:42</span>
        </div>
        <span className="access-demo-ai"><Sparkles size={20} /></span>
        <div className="access-demo-movement">
          <p><strong>Supermercado Nacional</strong><b>−RD$3,486</b></p>
          <span>BHD Visa Oro ··4417 · 4 dic</span>
          <p><em>Alimentación · sugerida</em><em className="pendiente">Por revisar</em></p>
        </div>
      </div>
      <ol className="access-panel-steps"><li>Llega la alerta</li><li>La IA la lee</li><li>Tú confirmas</li></ol>
      <ul className="access-panel-trust">
        {compromisos.map(({ Icono, texto }) => <li key={texto}><span><Icono aria-hidden="true" size={16} /></span>{texto}</li>)}
      </ul>
      <p className="access-panel-foot">© {new Date().getFullYear()} FinGenius · Proyecto académico INTEC</p>
    </aside>
  );
}

export function AccessShell({ title, description, enlace, volver, paso, icono, children }: {
  title: string;
  description: string;
  enlace: Enlace;
  volver?: Enlace;
  paso?: 1 | 2 | 3;
  icono?: ReactNode;
  children: ReactNode;
}) {
  return (
    <div className="access-layout">
      <PanelMarca />
      <main className="access-main">
        <header className="access-topbar">
          <div className="mobile-access-brand"><Brand /></div>
          <p><span>{enlace.pregunta} </span><Link href={enlace.href}>{enlace.texto}</Link></p>
        </header>
        <div className="access-content">
          {paso && (
            <div className="access-steps">
              <p>Paso {paso} de 3 · {pasosRegistro[paso - 1]}</p>
              <div aria-hidden="true">{pasosRegistro.map((nombre, indice) => <span className={indice < paso ? "hecho" : undefined} key={nombre} />)}</div>
            </div>
          )}
          {volver && <Link className="back-link" href={volver.href}><ChevronLeft aria-hidden="true" size={16} />{volver.texto}</Link>}
          {icono && <div aria-hidden="true" className="access-icon">{icono}</div>}
          <h1>{title}</h1>
          <p className="access-lead">{description}</p>
          {children}
        </div>
      </main>
    </div>
  );
}
