import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { MovementsPage } from "@/app/components/movements-page";

export const metadata: Metadata = { title: "Movimientos" };

export default async function MovimientosRoute({
  searchParams,
}: {
  searchParams: Promise<{ nuevo?: string }>;
}) {
  const parametros = await searchParams;
  return <FinanceShell activa="movimientos"><MovementsPage abrirFormularioInicial={parametros.nuevo === "1"} /></FinanceShell>;
}
