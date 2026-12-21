import type { Metadata } from "next";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { OtpForm } from "@/app/components/access-forms";
import { conRetorno, retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Verificación de seguridad" };

export default async function VerificationPage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const params = await searchParams;
  const verificarCorreo = params.origen === "registro";
  const retorno = retornoInterno(params.retorno);
  return (
    <AccessShell active="codigo" breadcrumb="Verificación" title="Protejamos tu cuenta" description="Un paso adicional para que solo tú puedas entrar." aside={
      <>
        <DarkInfoCard eyebrow="Una capa más" title="Tu cuenta, protegida" description="La verificación en dos pasos cuida tu información financiera." />
        <InfoList title="Ten presente" items={[
          { title: "Código temporal", description: verificarCorreo ? "El código del correo vence en 10 minutos." : "El código de tu app cambia cada 30 segundos." },
        ]} />
      </>
    }>
      <div className="back-link"><Link href={conRetorno("/iniciar-sesion", retorno)}><ArrowLeft aria-hidden="true" size={17} />Volver al acceso</Link></div>
      <OtpForm verificarCorreo={verificarCorreo} retorno={retorno} />
    </AccessShell>
  );
}
