import type { Metadata } from "next";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { SetupFactorForm } from "@/app/components/access-forms";

export const metadata: Metadata = { title: "Activa el segundo factor" };

export default function SetupFactorPage() {
  return (
    <AccessShell active="seguridad" breadcrumb="Seguridad" title="Tu cuenta, blindada desde el día uno" description="Activa la verificación en dos pasos y guarda tus códigos de respaldo." aside={
      <>
        <DarkInfoCard eyebrow="Seguridad" title="Elige tu método" description="Una capa extra ayuda a cuidar tu espacio financiero." />
        <InfoList title="Tu acceso" items={[
          { title: "App autenticadora", description: "Recomendada para proteger la cuenta." },
          { title: "Código por correo", description: "Recibe un código de verificación en tu correo." },
          { title: "Códigos de respaldo", description: "Guárdalos en un lugar seguro." },
        ]} />
      </>
    }>
      <SetupFactorForm />
    </AccessShell>
  );
}
