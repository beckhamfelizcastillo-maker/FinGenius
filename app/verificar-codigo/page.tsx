import type { Metadata } from "next";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { OtpForm } from "@/app/components/access-forms";

export const metadata: Metadata = { title: "Verificación de seguridad" };

export default async function VerificationPage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const params = await searchParams;
  const fromRegistration = params.origen === "registro";
  return (
    <AccessShell active="codigo" breadcrumb="Verificación" title="Protejamos tu cuenta" description="Un paso adicional para que solo tú puedas entrar." aside={
      <>
        <DarkInfoCard eyebrow="Una capa más" title="Tu cuenta, protegida" description="La verificación en dos pasos cuida tu información financiera." />
        <InfoList title="Ten presente" items={[
          { title: "Código temporal", description: "El código cambia con frecuencia y funciona una sola vez." },
          { title: "Dispositivo nuevo", description: "Recibirás un aviso cuando se inicie una sesión nueva." },
        ]} />
      </>
    }>
      <div className="back-link"><Link href="/iniciar-sesion"><ArrowLeft aria-hidden="true" size={17} />Volver al acceso</Link></div>
      <OtpForm fromRegistration={fromRegistration} />
    </AccessShell>
  );
}
