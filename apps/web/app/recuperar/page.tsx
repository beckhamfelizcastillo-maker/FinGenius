import type { Metadata } from "next";
import { ConfirmarRecuperacionForm } from "@/app/components/access-forms";
import { AccessShell } from "@/app/components/access-shell";

export const metadata: Metadata = { title: "Cambiar contraseña" };

export default function RecuperarPagina() {
  return (
    <AccessShell title="Cambia tu contraseña" enlace={{ pregunta: "¿La recordaste?", texto: "Inicia sesión", href: "/iniciar-sesion" }}
      description="Al elegir una contraseña nueva se cerrarán tus sesiones abiertas.">
      <ConfirmarRecuperacionForm />
    </AccessShell>
  );
}
