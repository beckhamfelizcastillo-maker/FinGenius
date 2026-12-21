import type { Metadata } from "next";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { RegisterForm } from "@/app/components/access-forms";
import { retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Crea tu cuenta" };

export default async function RegisterPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const { retorno } = await searchParams;
  return (
    <AccessShell active="registro" breadcrumb="Registro" title="Crea tu cuenta" description="Empieza a organizar tus finanzas con tu correo o con Google." aside={
      <>
        <DarkInfoCard eyebrow="Tu cuenta" title="Primer paso" description="Elige cómo quieres registrarte." />
        <InfoList title="Antes de continuar" items={[
          { title: "Continuar con Google", description: "Usa tu cuenta de Google para registrarte." },
        ]} />
      </>
    }>
      <RegisterForm retorno={retornoInterno(retorno)} />
    </AccessShell>
  );
}
