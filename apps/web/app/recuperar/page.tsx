import type { Metadata } from "next";
import { ConfirmarRecuperacionForm } from "@/app/components/access-forms";
import { AccessShell } from "@/app/components/access-shell";

export const metadata: Metadata = { title: "Cambiar contraseña" };

export default function RecuperarPagina() {
  return (
    <AccessShell active="recuperacion" breadcrumb="Recuperación" title="Cambia tu contraseña"
      description="Al elegir una contraseña nueva se cerrarán tus sesiones abiertas.">
      <ConfirmarRecuperacionForm />
    </AccessShell>
  );
}
