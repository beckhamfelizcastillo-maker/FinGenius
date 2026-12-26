import type { Metadata } from "next";
import { AccessShell } from "@/app/components/access-shell";
import { LoginForm } from "@/app/components/access-forms";
import { conRetorno, retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Iniciar sesión" };

export default async function LoginPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const retorno = retornoInterno((await searchParams).retorno);
  return (
    <AccessShell title="Qué bueno verte" description="Entra con el método que usaste al registrarte: tu correo o Google."
      enlace={{ pregunta: "¿No tienes cuenta?", texto: "Crea una", href: conRetorno("/registro", retorno) }}>
      <LoginForm retorno={retorno} />
    </AccessShell>
  );
}
