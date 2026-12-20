import type { Metadata } from "next";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { RegisterForm } from "@/app/components/access-forms";

export const metadata: Metadata = { title: "Crea tu cuenta" };

export default function RegisterPage() {
  return (
    <AccessShell active="registro" breadcrumb="Registro" title="Crea tu cuenta" description="Empieza a organizar tus finanzas con tu correo o con Google." aside={
      <>
        <DarkInfoCard eyebrow="Tu cuenta" title="Primer paso" description="Elige cómo quieres registrarte." />
        <InfoList title="Antes de continuar" items={[
          { title: "Contraseña segura", description: "Usa 12 o más caracteres, números y símbolos." },
          { title: "Términos y privacidad", description: "Lee y acepta los términos y el aviso de privacidad." },
          { title: "Continuar con Google", description: "Usa tu cuenta de Google para registrarte." },
        ]} />
      </>
    }>
      <RegisterForm />
    </AccessShell>
  );
}
