import type { Page, Route } from "@playwright/test";
import { datosPrueba } from "@/tests/fixtures/datos-prueba";
import type { DatoMovimientoPrueba } from "@/tests/fixtures/datos-prueba";

type CuerpoMovimiento = {
  cuentaId: string;
  tipo: "ingreso" | "gasto";
  monto: number;
  fecha: string;
  descripcion: string;
  comercio: string;
  categoriaId: string | null;
  etiquetaIds: string[];
  partes: { categoriaId: string; monto: number }[];
};

export async function prepararApiFinanzas(page: Page, { muchos = false }: { muchos?: boolean } = {}) {
  let movimientos = structuredClone(datosPrueba.movimientos) as DatoMovimientoPrueba[];
  const historial: Record<string, { autorId: string; fecha: string; accion: string; cambio: unknown }[]> = {};
  let ultimoCuerpo = "";

  if (muchos) {
    const base = movimientos[4];
    for (let indice = 0; indice < 27; indice += 1) {
      movimientos.push({
        ...base,
        id: `50000000-0000-4000-8000-${String(indice + 1).padStart(12, "0")}`,
        fecha: datosPrueba.movimientos[0].fecha,
        descripcion: `Movimiento de prueba ${String(indice + 1).padStart(2, "0")}`,
        monto: 10 + indice,
      });
    }
  }

  await page.route("**/api/**", async (route: Route) => {
    const request = route.request();
    const url = new URL(request.url());
    const ruta = url.pathname;
    const metodo = request.method();

    if (ruta === "/api/cuentas" && metodo === "GET") {
      await route.fulfill({ json: datosPrueba.cuentas });
      return;
    }
    if (ruta === "/api/categorias" && metodo === "GET") {
      await route.fulfill({ json: datosPrueba.categorias });
      return;
    }
    if (ruta === "/api/etiquetas" && metodo === "GET") {
      await route.fulfill({ json: datosPrueba.etiquetas });
      return;
    }

    if (ruta === "/api/transacciones" && metodo === "GET") {
      const filtros = url.searchParams;
      const estadoFiltro = filtros.get("estado");
      const desde = filtros.get("desde");
      const hasta = filtros.get("hasta");
      const buscar = filtros.get("buscar")?.toLocaleLowerCase("es-DO");
      const tipo = filtros.get("tipo");
      const cuentaId = filtros.get("cuentaId");
      const categoriaId = filtros.get("categoriaId");
      const etiquetaId = filtros.get("etiquetaId");
      let resultado = movimientos.filter((movimiento) => {
        if (!estadoFiltro && movimiento.estado === "anulada") return false;
        if (estadoFiltro && estadoFiltro !== "todos" && movimiento.estado !== estadoFiltro) return false;
        if (desde && movimiento.fecha < desde) return false;
        if (hasta && movimiento.fecha > hasta) return false;
        if (tipo && movimiento.tipo !== tipo) return false;
        if (cuentaId && movimiento.cuentaId !== cuentaId) return false;
        if (categoriaId && movimiento.categoriaId !== categoriaId && !movimiento.partes.some((parte) => parte.categoriaId === categoriaId)) return false;
        if (etiquetaId && !movimiento.etiquetaIds.includes(etiquetaId)) return false;
        if (buscar && !`${movimiento.descripcion} ${movimiento.comercio}`.toLocaleLowerCase("es-DO").includes(buscar)) return false;
        return true;
      });
      resultado = resultado.sort((a, b) => b.fecha.localeCompare(a.fecha) || b.id.localeCompare(a.id));
      const pagina = Number(filtros.get("pagina") ?? 1);
      const tamano = Number(filtros.get("tamano") ?? 25);
      await route.fulfill({ json: { elementos: resultado.slice((pagina - 1) * tamano, pagina * tamano), total: resultado.length, pagina, tamano } });
      return;
    }

    const historialCoincide = /^\/api\/transacciones\/([0-9a-f-]+)\/historial$/i.exec(ruta);
    if (historialCoincide && metodo === "GET") {
      await route.fulfill({ json: historial[historialCoincide[1]] ?? [] });
      return;
    }

    const detalleCoincide = /^\/api\/transacciones\/([0-9a-f-]+)$/i.exec(ruta);
    if (detalleCoincide && metodo === "GET") {
      const movimiento = movimientos.find((elemento) => elemento.id === detalleCoincide[1]);
      await route.fulfill(movimiento ? { json: movimiento } : { status: 404, json: { title: "No se encontró el movimiento." } });
      return;
    }

    if (ruta === "/api/transacciones" && metodo === "POST") {
      ultimoCuerpo = request.postData() ?? "";
      const cuerpo = request.postDataJSON() as CuerpoMovimiento;
      const cuenta = datosPrueba.cuentas.find((elemento) => elemento.id === cuerpo.cuentaId);
      const duplicado = movimientos.find((elemento) => elemento.estado !== "anulada" && elemento.cuentaId === cuerpo.cuentaId && elemento.monto === cuerpo.monto && elemento.fecha === cuerpo.fecha);
      const nuevo: DatoMovimientoPrueba = {
        id: `60000000-0000-4000-8000-${String(movimientos.length + 1).padStart(12, "0")}`,
        cuentaId: cuerpo.cuentaId,
        cuenta: cuenta?.datos.nombre ?? "Cuenta de prueba",
        moneda: cuenta?.datos.moneda as "DOP" | "USD" ?? "DOP",
        tipo: cuerpo.tipo,
        monto: cuerpo.monto,
        fecha: cuerpo.fecha,
        descripcion: cuerpo.descripcion,
        comercio: cuerpo.comercio,
        categoriaId: cuerpo.categoriaId,
        etiquetaIds: cuerpo.etiquetaIds,
        partes: cuerpo.partes,
        estado: duplicado ? "por_revisar" : "confirmada",
        origen: "manual",
        duplicadoDeId: duplicado?.id ?? null,
        confirmadaEn: duplicado ? null : new Date().toISOString(),
        motivoAnulacion: null,
      };
      movimientos = [nuevo, ...movimientos];
      historial[nuevo.id] = [{ autorId: "test-user", fecha: new Date().toISOString(), accion: "crear", cambio: { anterior: null, actual: nuevo } }];
      await route.fulfill({ status: 201, json: nuevo });
      return;
    }

    if (detalleCoincide && metodo === "PUT") {
      const id = detalleCoincide[1];
      const indice = movimientos.findIndex((elemento) => elemento.id === id);
      if (indice < 0) {
        await route.fulfill({ status: 404, json: { title: "No se encontró el movimiento." } });
        return;
      }
      const cuerpo = request.postDataJSON() as CuerpoMovimiento;
      movimientos[indice] = { ...movimientos[indice], ...cuerpo, monto: cuerpo.monto };
      historial[id] = [...(historial[id] ?? []), { autorId: "test-user", fecha: new Date().toISOString(), accion: "editar", cambio: {} }];
      await route.fulfill({ json: movimientos[indice] });
      return;
    }

    const accionCoincide = /^\/api\/transacciones\/([0-9a-f-]+)\/(confirmar|anular)$/i.exec(ruta);
    if (accionCoincide && metodo === "POST") {
      const id = accionCoincide[1];
      const accion = accionCoincide[2];
      const movimiento = movimientos.find((elemento) => elemento.id === id);
      if (!movimiento) {
        await route.fulfill({ status: 404, json: { title: "No se encontró el movimiento." } });
        return;
      }
      if (accion === "confirmar") {
        movimiento.estado = "confirmada";
        movimiento.confirmadaEn = new Date().toISOString();
        historial[id] = [...(historial[id] ?? []), { autorId: "test-user", fecha: new Date().toISOString(), accion: "confirmar", cambio: {} }];
        await route.fulfill({ json: movimiento });
        return;
      }
      const cuerpo = request.postDataJSON() as { motivo: string };
      movimiento.estado = "anulada";
      movimiento.motivoAnulacion = cuerpo.motivo;
      historial[id] = [...(historial[id] ?? []), { autorId: "test-user", fecha: new Date().toISOString(), accion: "anular", cambio: {} }];
      await route.fulfill({ status: 204 });
      return;
    }

    await route.fulfill({ status: 404, json: { title: `Ruta de prueba no configurada: ${metodo} ${ruta}` } });
  });

  return { getMovimientos: () => movimientos, getUltimoCuerpo: () => ultimoCuerpo };
}
