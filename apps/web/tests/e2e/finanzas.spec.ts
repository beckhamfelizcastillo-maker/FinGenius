import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";
import { prepararApiFinanzas } from "@/tests/fixtures/api-finanzas";
import { fechaDePrueba } from "@/tests/fixtures/datos-prueba";
import { formatearDinero } from "@/app/lib/finanzas-api";

test.beforeEach(async ({ page }) => {
  await prepararApiFinanzas(page);
});

test("HU06 muestra saldos y movimientos por moneda", async ({ page }) => {
  await page.goto("/inicio");
  await expect(page.getByRole("heading", { name: "Un resumen claro." })).toBeVisible();
  await expect(page.getByText("Saldo disponible").first()).toBeVisible();
  await expect(page.getByText("DOP", { exact: true }).first()).toBeVisible();
  await expect(page.getByText("USD", { exact: true }).first()).toBeVisible();
  await expect(page.getByRole("heading", { name: "Movimientos recientes" })).toBeVisible();
  await expect(page.getByText("Pago de nómina")).toBeVisible();

  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);
});

test("HU07 filtra movimientos desde el servidor y pagina resultados", async ({ page }) => {
  await prepararApiFinanzas(page, { muchos: true });
  await page.goto("/movimientos");
  await expect(page.getByRole("heading", { name: "Tus movimientos." })).toBeVisible();

  await page.getByLabel("Descripción o comercio").fill("Taxi");
  await page.getByLabel("Categoría").selectOption("20000000-0000-4000-8000-000000000002");
  await page.getByLabel("Etiqueta").selectOption("30000000-0000-4000-8000-000000000001");
  await page.getByRole("button", { name: "Aplicar filtros" }).click();
  await expect(page.getByRole("row", { name: /Taxi/ })).toBeVisible();
  await expect(page.getByRole("row", { name: /Movimiento de prueba/ })).toHaveCount(0);

  await page.getByLabel("Descripción o comercio").fill("");
  await page.getByLabel("Categoría").selectOption("");
  await page.getByLabel("Etiqueta").selectOption("");
  await page.getByRole("button", { name: "Aplicar filtros" }).click();
  await expect(page.getByRole("button", { name: "Página siguiente" })).toBeEnabled();
  await page.getByRole("button", { name: "Página siguiente" }).click();
  await expect(page.getByText("Página 2 de 2")).toBeVisible();
});

test("HU07 registra una transacción y conserva el seguimiento de duplicados", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Nuevo movimiento" }).click();
  await page.getByLabel("Monto").fill("250");
  await page.getByLabel("Fecha").fill(fechaDePrueba);
  await page.getByLabel("Descripción", { exact: true }).fill("Taxi");
  await page.getByLabel("Comercio", { exact: true }).fill("Uber");
  await page.getByRole("button", { name: "Registrar movimiento" }).click();

  await expect(page.getByRole("status")).toContainText("podría estar duplicado");
  await expect(page.getByRole("button", { name: "Confirmar Taxi" })).toBeVisible();
  expect(api.getMovimientos().some((movimiento) => movimiento.estado === "por_revisar")).toBe(true);

  await page.getByRole("button", { name: "Confirmar Taxi" }).click();
  await expect(page.getByRole("status")).toContainText("quedó confirmado");
  await page.getByRole("button", { name: "Ver historial de Taxi" }).first().click();
  await expect(page.getByRole("heading", { name: "Detalle e historial" })).toBeVisible();
  await expect(page.getByText("Movimiento creado")).toBeVisible();
});

test("HU07 anula con motivo y deja el registro fuera del listado activo", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Anular Compra semanal" }).click();
  await expect(page.getByText("¿Está seguro que desea eliminar el registro?")).toBeVisible();
  await page.getByLabel("Motivo de anulación").fill("Registro ingresado por error");
  await page.getByRole("button", { name: "Anular movimiento" }).click();
  await expect(page.getByRole("status")).toContainText("fue anulado");
  expect(api.getMovimientos().find((movimiento) => movimiento.descripcion === "Compra semanal")?.estado).toBe("anulada");
  await expect(page.getByRole("row", { name: /Compra semanal/ })).toHaveCount(0);
});

test("HU07 conserva los decimales exactos al enviar y mostrar montos grandes", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Nuevo movimiento" }).click();
  await page.getByLabel("Monto").fill("999999999999999.1234");
  await page.getByLabel("Fecha").fill(fechaDePrueba);
  await page.getByLabel("Descripción", { exact: true }).fill("Importe de precisión");
  await page.getByRole("button", { name: "Registrar movimiento" }).click();

  expect(api.getUltimoCuerpo()).toMatch(/"monto":999999999999999\.1234/);
  expect(formatearDinero("999999999999999.1234", "DOP")).toMatch(/[.,]12$/);
});

test("Inicio y Movimientos caben a 1280 px y la lista conserva teclado y etiquetas", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto("/movimientos");
  await expect(page.getByRole("heading", { name: "Tus movimientos." })).toBeVisible();
  const ancho = await page.evaluate(() => document.documentElement.scrollWidth);
  expect(ancho).toBeLessThanOrEqual(1280);

  await page.keyboard.press("Tab");
  await expect(page.locator(":focus")).toBeVisible();
  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);
});
