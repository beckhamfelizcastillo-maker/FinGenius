import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { AccountsPage } from "@/app/components/accounts-page";

export const metadata: Metadata = { title: "Cuentas" };

export default function CuentasPage() {
  return <FinanceShell activa="cuentas"><AccountsPage /></FinanceShell>;
}
