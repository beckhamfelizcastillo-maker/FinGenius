import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { MovementsPage } from "@/app/components/movements-page";

export const metadata: Metadata = { title: "Movimientos" };

export default async function MovimientosRoute({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const { buscar, estado, nuevo } = await searchParams;
  const busqueda = typeof buscar === "string" ? buscar.replace(/\0/g, "").trim().slice(0, 255) : "";
  const estadoInicial = estado === "confirmada" || estado === "por_revisar" || estado === "anulada" ? estado : undefined;
  return (
    <FinanceShell activa="movimientos">
      <MovementsPage key={JSON.stringify([busqueda, estadoInicial, nuevo === "1"])} abrirFormularioInicial={nuevo === "1"} filtrosIniciales={{ buscar: busqueda, estado: estadoInicial }} />
    </FinanceShell>
  );
}
