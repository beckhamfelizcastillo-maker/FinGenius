import type { Metadata } from "next";
import { RetornoGoogle } from "@/app/components/access-forms";
import { AccessShell } from "@/app/components/access-shell";

export const metadata: Metadata = { title: "Acceso con Google" };

export default async function AccesoGooglePagina({ searchParams }: { searchParams: Promise<{ resultado?: string | string[] }> }) {
  const { resultado } = await searchParams;
  return (
    <AccessShell active="login" breadcrumb="Google" title="Acceso con Google" description="Consulta el resultado de tu acceso.">
      <RetornoGoogle resultado={typeof resultado === "string" ? resultado : undefined} />
    </AccessShell>
  );
}
