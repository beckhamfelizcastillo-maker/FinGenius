import type { Metadata } from "next";
import { FinanceShell } from "@/app/components/finance-shell";
import { CatalogPage } from "@/app/components/catalog-page";

export const metadata: Metadata = { title: "Categorías y etiquetas" };

export default function CategoriasPage() {
  return <FinanceShell activa="categorias"><CatalogPage /></FinanceShell>;
}
