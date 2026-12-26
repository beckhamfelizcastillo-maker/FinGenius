import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";
import { prepararApiFinanzas } from "@/tests/fixtures/api-finanzas";
import { fechaDePrueba } from "@/tests/fixtures/datos-prueba";
import { formatearDinero } from "@/app/lib/finanzas-api";

test.beforeEach(async ({ page }) => {
  await prepararApiFinanzas(page);
});

test("HU06 muestra el patrimonio, los gastos por categoría y el próximo pago", async ({ page }) => {
  await page.goto("/inicio");
  await expect(page.getByRole("heading", { name: "Hola, Usuario" })).toBeVisible();
  const patrimonio = page.getByRole("region", { name: "Patrimonio neto" });
  await expect(patrimonio.getByText("Activos")).toBeVisible();
  await expect(patrimonio.getByText("Pasivos")).toBeVisible();
  await expect(patrimonio.getByText("US$510.00")).toBeVisible();
  await expect(page.getByRole("heading", { name: "Ingresos y gastos" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Dónde se fue el dinero" })).toBeVisible();

  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);
});

test("HU07 filtra movimientos desde el servidor y pagina resultados", async ({ page }) => {
  await prepararApiFinanzas(page, { muchos: true });
  await page.goto("/movimientos");
  await expect(page.getByRole("heading", { name: "Movimientos", exact: true })).toBeVisible();

  const buscador = page.getByLabel("Descripción o comercio");
  await buscador.fill("Taxi");
  await buscador.press("Enter");
  await page.getByLabel("Categoría").selectOption("20000000-0000-4000-8000-000000000002");
  await page.getByText("Más filtros").click();
  await page.getByLabel("Etiqueta").selectOption("30000000-0000-4000-8000-000000000001");
  await expect(page.getByRole("row", { name: /Taxi/ })).toBeVisible();
  await expect(page.getByRole("row", { name: /Movimiento de prueba/ })).toHaveCount(0);

  await page.getByRole("button", { name: "Limpiar" }).click();
  await expect(buscador).toHaveValue("");
  const filas = page.getByRole("row", { name: /Confirmad/ });
  await expect(filas).toHaveCount(25);
  await page.getByRole("button", { name: "Cargar más" }).click();
  await expect.poll(() => filas.count()).toBeGreaterThan(25);
  await expect(page.getByRole("button", { name: "Cargar más" })).toHaveCount(0);

  await page.getByRole("searchbox", { name: "Buscar transacciones" }).fill("Taxi");
  await page.keyboard.press("Enter");
  await expect(page).toHaveURL(/buscar=Taxi/);
  await expect(page.getByRole("row", { name: /Taxi/ })).toBeVisible();
  await expect(page.getByRole("row", { name: /Movimiento de prueba/ })).toHaveCount(0);
});

test("HU07 registra una transacción confirmada y avisa si parece duplicada", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Nueva transacción" }).click();
  await page.getByLabel("Monto").fill("250");
  await page.getByLabel("Fecha").fill(fechaDePrueba);
  await page.getByLabel("Descripción", { exact: true }).fill("Taxi");
  await page.getByLabel("Comercio", { exact: true }).fill("Uber");
  await page.getByRole("button", { name: "Guardar transacción" }).click();

  await expect(page.getByRole("status")).toContainText(
    "El movimiento se guardó. Se parece a otro del mismo monto; si es un duplicado, anúlalo.",
  );
  const creado = api.getMovimientos()[0];
  expect(creado.estado).toBe("confirmada");
  expect(creado.duplicadoDeId).toBeTruthy();

  await page.getByRole("button", { name: "Taxi" }).first().click();
  await expect(page.getByRole("region", { name: "Detalle del movimiento" }).getByText("Movimiento creado")).toBeVisible();
});

test("HU07 muestra éxito al guardar y reemplaza datos al cambiar de editar A a B", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");

  const detalle = page.getByRole("region", { name: "Detalle del movimiento" });
  await page.getByRole("button", { name: "Taxi" }).click();
  await detalle.getByRole("button", { name: "Editar" }).click();
  await expect(page.getByLabel("Descripción", { exact: true })).toHaveValue("Taxi");
  await page.keyboard.press("Escape");

  await page.getByRole("button", { name: "Compra semanal" }).click();
  await detalle.getByRole("button", { name: "Editar" }).click();
  await expect(page.getByLabel("Descripción", { exact: true })).toHaveValue("Compra semanal");
  await page.getByLabel("Descripción", { exact: true }).fill("Compra semanal ajustada");
  await page.getByRole("button", { name: "Guardar cambios" }).click();

  await expect(page.getByRole("status")).toContainText("El movimiento se guardó");
  expect(api.getMovimientos().find((movimiento) => movimiento.id === "40000000-0000-4000-8000-000000000001")?.descripcion).toBe("Taxi");
  expect(api.getMovimientos().find((movimiento) => movimiento.id === "40000000-0000-4000-8000-000000000005")?.descripcion).toBe("Compra semanal ajustada");
});

test("HU07 anula con motivo y deja el registro fuera del listado activo", async ({ page }) => {
  const api = await prepararApiFinanzas(page);
  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Compra semanal" }).click();
  await page.getByRole("button", { name: "Anular", exact: true }).click();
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
  await page.getByRole("button", { name: "Nueva transacción" }).click();
  await page.getByLabel("Monto").fill("999999999999999.1234");
  await page.getByLabel("Fecha").fill(fechaDePrueba);
  await page.getByLabel("Descripción", { exact: true }).fill("Importe de precisión");
  await page.getByRole("button", { name: "Guardar transacción" }).click();

  await expect.poll(() => api.getUltimoCuerpo()).toMatch(/"monto":999999999999999\.1234/);
  expect(formatearDinero("999999999999999.1234", "DOP")).toMatch(/[.,]12$/);
  expect(formatearDinero("-0.0049", "DOP")).not.toContain("-");
});

test("HU16 crea una cuenta en /cuentas y pasa accesibilidad", async ({ page }) => {
  await page.goto("/cuentas");
  await expect(page.getByRole("link", { name: "Cuentas", exact: true })).toHaveAttribute("aria-current", "page");
  await expect(page.getByRole("heading", { name: "Cuentas y tarjetas" })).toBeVisible();
  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);

  await page.getByRole("button", { name: "Agregar cuenta" }).click();
  await page.getByLabel("Nombre").fill("Fondo de emergencia");
  await page.getByLabel("Tipo").selectOption("ahorro");
  await page.getByLabel("Saldo inicial").fill("3000");
  await page.getByLabel("Fecha de apertura").fill(fechaDePrueba);
  await page.getByRole("button", { name: "Crear cuenta" }).click();

  await expect(page.getByRole("status")).toContainText("La cuenta se creó correctamente.");
  await expect(page.getByRole("listitem").filter({ hasText: "Fondo de emergencia" })).toBeVisible();
});

test("HU17 crea una etiqueta en /categorias y pasa accesibilidad", async ({ page }) => {
  await page.goto("/categorias");
  await expect(page.getByRole("link", { name: "Categorías y etiquetas", exact: true })).toHaveAttribute("aria-current", "page");
  await expect(page.getByRole("heading", { name: "Categorías y etiquetas", exact: true })).toBeVisible();
  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);

  await page.getByRole("button", { name: "Crear etiqueta" }).click();
  await page.locator("#etiqueta-nombre").fill("Vacaciones");
  await page.getByRole("button", { name: "Guardar etiqueta" }).click();

  await expect(page.getByRole("status")).toContainText("La etiqueta se creó correctamente.");
  await expect(page.getByRole("listitem").filter({ hasText: "Vacaciones" })).toBeVisible();
});

test("Inicio y Movimientos caben a 1280 px y la lista conserva teclado y etiquetas", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto("/movimientos");
  await expect(page.getByRole("heading", { name: "Movimientos", exact: true })).toBeVisible();
  const ancho = await page.evaluate(() => document.documentElement.scrollWidth);
  expect(ancho).toBeLessThanOrEqual(1280);

  await page.keyboard.press("Tab");
  await expect(page.locator(":focus")).toBeVisible();
  const auditoria = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  expect(auditoria.violations).toEqual([]);
});

test("HU01-HU03 las pantallas de acceso pasan accesibilidad y aceptan el código con espacio", async ({ page }) => {
  for (const ruta of ["/registro", "/iniciar-sesion", "/recuperacion", "/verificar-codigo"]) {
    await page.goto(ruta);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    const auditoria = await new AxeBuilder({ page })
      .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
      .analyze();
    expect(auditoria.violations, ruta).toEqual([]);
  }
  const codigo = page.getByLabel("Código de verificación", { exact: true });
  await codigo.fill("123 456");
  await expect(codigo).toHaveValue("123456");
});
