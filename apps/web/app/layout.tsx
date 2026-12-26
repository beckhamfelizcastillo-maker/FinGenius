import type { Metadata } from "next";
import "@fontsource-variable/bricolage-grotesque";
import "@fontsource-variable/figtree";
import "./globals.css";
import "./finance.css";

export const metadata: Metadata = {
  title: {
    default: "FinGenius | Tus finanzas, con claridad",
    template: "%s | FinGenius",
  },
  description:
    "Organiza tus ingresos, gastos y metas en un solo lugar. Finanzas personales pensadas para República Dominicana.",
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="es">
      <body>{children}</body>
    </html>
  );
}
