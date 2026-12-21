import type { Metadata } from "next";
import { AccessShell, DarkInfoCard, InfoList } from "@/app/components/access-shell";
import { LoginForm } from "@/app/components/access-forms";
import { retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Iniciar sesión" };

export default async function LoginPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const { retorno } = await searchParams;
  return (
    <AccessShell active="login" breadcrumb="Iniciar sesión" title="Qué bueno verte" description="Inicia sesión para volver a tu espacio financiero." aside={
      <>
        <DarkInfoCard eyebrow="Acceso seguro" title="Bienvenido" description="Usa el método que elegiste al registrarte." />
        <InfoList title="Opciones de acceso" items={[
          { title: "Recuperar contraseña", description: "Recibe un enlace seguro por correo." },
          { title: "Dispositivo nuevo", description: "Te pediremos un segundo factor." },
          { title: "Sesión inactiva", description: "La sesión se cierra tras 15 min sin uso." },
        ]} />
      </>
    }>
      <LoginForm retorno={retornoInterno(retorno)} />
    </AccessShell>
  );
}
