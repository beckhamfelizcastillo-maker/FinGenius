import type { Metadata } from "next";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { RecoveryForm } from "@/app/components/access-forms";

export const metadata: Metadata = { title: "Recupera tu acceso" };

export default function RecoveryPage() {
  return (
    <AccessShell active="recuperacion" breadcrumb="Recuperación" title="Recupera tu acceso" description="Solicita un enlace de un solo uso para restablecer tu contraseña." aside={
      <>
        <DarkInfoCard eyebrow="Vigencia del enlace" title="30 minutos" description="El mensaje protege la privacidad de tu cuenta." />
        <InfoList title="Al restablecerla" items={[
          { title: "Un solo uso", description: "El enlace vence a los 30 minutos." },
          { title: "Cierre de sesiones", description: "Se cierran tus sesiones y recibirás un aviso por correo." },
          { title: "Volver al acceso", description: "Continúa con tu nueva contraseña." },
        ]} />
      </>
    }>
      <RecoveryForm />
    </AccessShell>
  );
}
