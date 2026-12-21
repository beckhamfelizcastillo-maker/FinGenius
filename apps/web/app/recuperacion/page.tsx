import type { Metadata } from "next";
import { AccessShell } from "@/app/components/access-shell";
import { RecoveryForm } from "@/app/components/access-forms";

export const metadata: Metadata = { title: "Recupera tu acceso" };

const pasos = [
  { titulo: "Recibes un enlace de un solo uso", detalle: "Vence a los 30 minutos." },
  { titulo: "Creas una contraseña nueva", detalle: "12 o más caracteres, con número y símbolo." },
  { titulo: "Cerramos todas tus sesiones", detalle: "Te avisamos por correo del cambio." },
];

export default function RecoveryPage() {
  return (
    <AccessShell title="Recupera tu acceso"
      description="Escribe el correo con el que te registraste y te enviamos un enlace para crear una contraseña nueva."
      enlace={{ pregunta: "¿La recordaste?", texto: "Inicia sesión", href: "/iniciar-sesion" }}
      volver={{ texto: "Volver a iniciar sesión", href: "/iniciar-sesion" }}>
      <RecoveryForm />
      <section aria-labelledby="que-pasa" className="recovery-steps">
        <h2 id="que-pasa">Qué pasa después</h2>
        <ol>{pasos.map(({ titulo, detalle }) => <li key={titulo}><strong>{titulo}</strong><span>{detalle}</span></li>)}</ol>
      </section>
    </AccessShell>
  );
}
