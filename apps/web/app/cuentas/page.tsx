import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { AccountsPage } from "@/app/components/accounts-page";

export const metadata: Metadata = { title: "Cuentas" };

export default async function CuentasPage({ searchParams }: {
  searchParams: Promise<{ nueva?: string | string[] }>;
}) {
  const { nueva } = await searchParams;
  const abrirNueva = nueva === "1";
  return <FinanceShell activa="cuentas"><AccountsPage abrirNueva={abrirNueva} key={String(abrirNueva)} /></FinanceShell>;
}
