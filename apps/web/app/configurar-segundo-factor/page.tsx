import type { Metadata } from "next";
import { AccessShell, DarkInfoCard } from "@/app/components/access-shell";
import { SetupFactorForm } from "@/app/components/access-forms";
import { retornoInterno } from "@/app/lib/identidad-api";

export const metadata: Metadata = { title: "Activa el segundo factor" };

export default async function SetupFactorPage({ searchParams }: { searchParams: Promise<{ retorno?: string | string[] }> }) {
  const { retorno } = await searchParams;
  return (
    <AccessShell active="seguridad" breadcrumb="Seguridad" title="Configura tu segundo factor"
      description="Vincula tu cuenta con una app autenticadora."
      aside={<DarkInfoCard eyebrow="Seguridad" title="Códigos de respaldo" description="Al terminar, guarda los códigos para recuperar el acceso si pierdes tu app autenticadora." />}>
      <SetupFactorForm retorno={retornoInterno(retorno)} />
    </AccessShell>
  );
}
