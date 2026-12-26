import type { Metadata } from "next";
import { Mail, Shield } from "lucide-react";
import { AccessShell } from "@/app/components/access-shell";
import { OtpForm } from "@/app/components/access-forms";
import { conRetorno, retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Verificación de seguridad" };

export default async function VerificationPage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const params = await searchParams;
  const verificarCorreo = params.origen === "registro";
  const retorno = retornoInterno(params.retorno);
  const enlace = { pregunta: "¿No eres tú?", texto: "Volver a iniciar sesión", href: conRetorno("/iniciar-sesion", retorno) };
  return (
    <AccessShell enlace={enlace} {...(verificarCorreo ? {
      paso: 2 as const,
      icono: <Mail size={24} />,
      title: "Verifica tu correo",
      description: "Escribe el código de 6 dígitos que enviamos a tu correo. Vence en 10 minutos.",
    } : {
      icono: <Shield size={24} />,
      title: "Verifica que eres tú",
      description: "Escribe el código de 6 dígitos de tu app de autenticación. Lo pedimos al registrarte y en cada dispositivo nuevo.",
    })}>
      <OtpForm verificarCorreo={verificarCorreo} retorno={retorno} />
    </AccessShell>
  );
}
