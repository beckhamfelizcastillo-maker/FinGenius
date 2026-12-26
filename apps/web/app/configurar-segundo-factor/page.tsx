import type { Metadata } from "next";
import { AccessShell } from "@/app/components/access-shell";
import { SetupFactorForm } from "@/app/components/access-forms";
import { conRetorno, retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Activa el segundo factor" };

export default async function SetupFactorPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const retorno = retornoInterno((await searchParams).retorno);
  return (
    <AccessShell paso={3} title="Activa la verificación en dos pasos"
      description="Escanea el código con tu app de autenticación. Al terminar te damos códigos de respaldo."
      enlace={{ pregunta: "¿No eres tú?", texto: "Volver a iniciar sesión", href: conRetorno("/iniciar-sesion", retorno) }}>
      <SetupFactorForm retorno={retorno} />
    </AccessShell>
  );
}
