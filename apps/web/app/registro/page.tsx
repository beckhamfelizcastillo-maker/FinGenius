import type { Metadata } from "next";
import { AccessShell } from "@/app/components/access-shell";
import { RegisterForm } from "@/app/components/access-forms";
import { conRetorno, retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Crea tu cuenta" };

export default async function RegisterPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const retorno = retornoInterno((await searchParams).retorno);
  return (
    <AccessShell paso={1} title="Crea tu cuenta"
      description="Empieza con el plan gratuito. Luego verificas tu correo y activas la verificación en dos pasos."
      enlace={{ pregunta: "¿Ya tienes cuenta?", texto: "Inicia sesión", href: conRetorno("/iniciar-sesion", retorno) }}>
      <RegisterForm retorno={retorno} />
    </AccessShell>
  );
}
