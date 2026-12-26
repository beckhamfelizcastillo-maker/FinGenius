import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { SummaryDashboard } from "@/app/components/summary-dashboard";

export const metadata: Metadata = { title: "Inicio" };

export default function InicioPage() {
  return <FinanceShell activa="inicio"><SummaryDashboard /></FinanceShell>;
}
