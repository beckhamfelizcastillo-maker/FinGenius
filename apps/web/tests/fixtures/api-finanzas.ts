import type { Page, Route } from "@playwright/test";
import { datosPrueba } from "@/tests/fixtures/datos-prueba";
import type {
  DatoCategoriaPrueba,
  DatoCuentaPrueba,
  DatoEtiquetaPrueba,
  DatoMovimientoPrueba,
} from "@/tests/fixtures/datos-prueba";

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

function esDeuda(tipo: DatoCuentaPrueba["datos"]["tipo"]) {
  return tipo === "tarjeta_credito" || tipo === "prestamo";
}

function aplicarSaldo(cuenta: DatoCuentaPrueba, tipo: "ingreso" | "gasto", monto: number, signo: 1 | -1) {
  const delta = esDeuda(cuenta.datos.tipo)
    ? (tipo === "gasto" ? monto : -monto)
    : (tipo === "ingreso" ? monto : -monto);
  cuenta.saldoActual = Number((cuenta.saldoActual + signo * delta).toFixed(4));
}

function aDias(fecha: string) {
  return Math.floor(Date.parse(`${fecha}T00:00:00Z`) / 86_400_000);
}

export async function prepararApiFinanzas(page: Page, { muchos = false }: { muchos?: boolean } = {}) {
  let cuentas = structuredClone(datosPrueba.cuentas) as DatoCuentaPrueba[];
  let categorias = structuredClone(datosPrueba.categorias) as DatoCategoriaPrueba[];
  let etiquetas = structuredClone(datosPrueba.etiquetas) as DatoEtiquetaPrueba[];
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

    if (ruta === "/api/identidad/sesion") {
      await route.fulfill({ json: { nombre: "Usuario Prueba", correo: "usuario@example.test", plan: "gratuito", idioma: "es", tema: "claro" } });
      return;
    }

    if (ruta === "/api/cuentas" && metodo === "GET") {
      const incluirArchivadas = url.searchParams.get("incluirArchivadas") === "true";
      await route.fulfill({ json: incluirArchivadas ? cuentas : cuentas.filter((c) => c.estado === "activa") });
      return;
    }

    if (ruta === "/api/cuentas" && metodo === "POST") {
      const cuerpo = request.postDataJSON() as DatoCuentaPrueba["datos"];
      const nueva: DatoCuentaPrueba = {
        id: `10000000-0000-4000-8000-${String(cuentas.length + 1).padStart(12, "0")}`,
        estado: "activa",
        datos: cuerpo,
        saldoActual: cuerpo.saldoInicial,
      };
      cuentas = [...cuentas, nueva];
      await route.fulfill({ status: 201, json: nueva });
      return;
    }

    const cuentaMatch = /^\/api\/cuentas\/([0-9a-f-]+)$/i.exec(ruta);
    if (cuentaMatch && metodo === "PUT") {
      const indice = cuentas.findIndex((c) => c.id === cuentaMatch[1] && c.estado === "activa");
      if (indice < 0) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuerpo = request.postDataJSON() as DatoCuentaPrueba["datos"];
      const deltaInicial = cuerpo.saldoInicial - cuentas[indice].datos.saldoInicial;
      cuentas[indice] = {
        ...cuentas[indice],
        datos: cuerpo,
        saldoActual: Number((cuentas[indice].saldoActual + deltaInicial).toFixed(4)),
      };
      await route.fulfill({ json: cuentas[indice] });
      return;
    }

    const archivarCuentaMatch = /^\/api\/cuentas\/([0-9a-f-]+)\/archivar$/i.exec(ruta);
    if (archivarCuentaMatch && metodo === "POST") {
      const cuenta = cuentas.find((c) => c.id === archivarCuentaMatch[1]);
      if (!cuenta) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      cuenta.estado = "archivada";
      await route.fulfill({ status: 204 });
      return;
    }

    if (ruta === "/api/categorias" && metodo === "GET") {
      const incluirInactivas = url.searchParams.get("incluirInactivas") === "true";
      await route.fulfill({ json: incluirInactivas ? categorias : categorias.filter((c) => c.activa) });
      return;
    }

    if (ruta === "/api/categorias" && metodo === "POST") {
      const cuerpo = request.postDataJSON() as { nombre: string; tipo: "ingreso" | "gasto"; categoriaPadreId: string | null };
      const nueva: DatoCategoriaPrueba = {
        id: `20000000-0000-4000-8000-${String(categorias.length + 1).padStart(12, "0")}`,
        nombre: cuerpo.nombre,
        tipo: cuerpo.tipo,
        categoriaPadreId: cuerpo.categoriaPadreId,
        esSistema: false,
        activa: true,
        reasignarAId: null,
      };
      categorias = [...categorias, nueva];
      await route.fulfill({ status: 201, json: nueva });
      return;
    }

    const catMatch = /^\/api\/categorias\/([0-9a-f-]+)$/i.exec(ruta);
    if (catMatch && metodo === "PUT") {
      const indice = categorias.findIndex((c) => c.id === catMatch[1] && !c.esSistema && c.activa);
      if (indice < 0) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuerpo = request.postDataJSON() as { nombre: string; tipo: "ingreso" | "gasto"; categoriaPadreId: string | null };
      categorias[indice] = { ...categorias[indice], ...cuerpo };
      await route.fulfill({ json: categorias[indice] });
      return;
    }

    const desactivarCatMatch = /^\/api\/categorias\/([0-9a-f-]+)\/desactivar$/i.exec(ruta);
    if (desactivarCatMatch && metodo === "POST") {
      const categoria = categorias.find((c) => c.id === desactivarCatMatch[1] && !c.esSistema);
      if (!categoria) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuerpo = request.postDataJSON() as { reasignarAId?: string | null };
      categoria.activa = false;
      categoria.reasignarAId = cuerpo.reasignarAId ?? null;
      await route.fulfill({ status: 204 });
      return;
    }

    if (ruta === "/api/etiquetas" && metodo === "GET") {
      const incluirArchivadas = url.searchParams.get("incluirArchivadas") === "true";
      await route.fulfill({ json: incluirArchivadas ? etiquetas : etiquetas.filter((e) => e.activa) });
      return;
    }

    if (ruta === "/api/etiquetas" && metodo === "POST") {
      const cuerpo = request.postDataJSON() as { nombre: string };
      if (etiquetas.some((e) => e.nombre === cuerpo.nombre)) {
        await route.fulfill({ status: 409, json: { title: "Ya existe una etiqueta con ese nombre." } });
        return;
      }
      const nueva: DatoEtiquetaPrueba = {
        id: `30000000-0000-4000-8000-${String(etiquetas.length + 1).padStart(12, "0")}`,
        nombre: cuerpo.nombre,
        activa: true,
      };
      etiquetas = [...etiquetas, nueva];
      await route.fulfill({ status: 201, json: nueva });
      return;
    }

    const etiMatch = /^\/api\/etiquetas\/([0-9a-f-]+)$/i.exec(ruta);
    if (etiMatch && metodo === "PUT") {
      const indice = etiquetas.findIndex((e) => e.id === etiMatch[1] && e.activa);
      if (indice < 0) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuerpo = request.postDataJSON() as { nombre: string };
      etiquetas[indice] = { ...etiquetas[indice], nombre: cuerpo.nombre };
      await route.fulfill({ json: etiquetas[indice] });
      return;
    }

    const archivarEtiMatch = /^\/api\/etiquetas\/([0-9a-f-]+)\/archivar$/i.exec(ruta);
    if (archivarEtiMatch && metodo === "POST") {
      const etiqueta = etiquetas.find((e) => e.id === archivarEtiMatch[1]);
      if (!etiqueta) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      etiqueta.activa = false;
      await route.fulfill({ status: 204 });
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
      await route.fulfill(movimiento ? { json: movimiento } : { status: 404, json: { title: "Not Found" } });
      return;
    }

    if (ruta === "/api/transacciones" && metodo === "POST") {
      ultimoCuerpo = request.postData() ?? "";
      const cuerpo = request.postDataJSON() as CuerpoMovimiento;
      const cuenta = cuentas.find((elemento) => elemento.id === cuerpo.cuentaId && elemento.estado === "activa");
      if (!cuenta) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      if (cuerpo.fecha < cuenta.datos.fechaApertura) {
        await route.fulfill({
          status: 400,
          json: { title: "Revisa los campos indicados.", errors: { fecha: ["La fecha no puede ser anterior a la fecha de apertura de la cuenta."] } },
        });
        return;
      }
      const duplicado = movimientos.find((elemento) =>
        elemento.estado !== "anulada"
        && elemento.cuentaId === cuerpo.cuentaId
        && elemento.monto === cuerpo.monto
        && Math.abs(aDias(elemento.fecha) - aDias(cuerpo.fecha)) <= 2,
      );
      const nuevo: DatoMovimientoPrueba = {
        id: `60000000-0000-4000-8000-${String(movimientos.length + 1).padStart(12, "0")}`,
        cuentaId: cuerpo.cuentaId,
        cuenta: cuenta.datos.nombre,
        moneda: cuenta.datos.moneda,
        tipo: cuerpo.tipo,
        monto: cuerpo.monto,
        fecha: cuerpo.fecha,
        descripcion: cuerpo.descripcion,
        comercio: cuerpo.comercio,
        categoriaId: cuerpo.categoriaId,
        etiquetaIds: cuerpo.etiquetaIds,
        partes: cuerpo.partes,
        estado: "confirmada",
        origen: "manual",
        duplicadoDeId: duplicado?.id ?? null,
        confirmadaEn: new Date().toISOString(),
        motivoAnulacion: null,
      };
      aplicarSaldo(cuenta, nuevo.tipo, nuevo.monto, 1);
      movimientos = [nuevo, ...movimientos];
      historial[nuevo.id] = [{ autorId: "test-user", fecha: new Date().toISOString(), accion: "crear", cambio: { anterior: null, actual: nuevo } }];
      await route.fulfill({ status: 201, json: nuevo });
      return;
    }

    if (detalleCoincide && metodo === "PUT") {
      const id = detalleCoincide[1];
      const indice = movimientos.findIndex((elemento) => elemento.id === id);
      if (indice < 0) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuerpo = request.postDataJSON() as CuerpoMovimiento;
      const cuenta = cuentas.find((elemento) => elemento.id === cuerpo.cuentaId && elemento.estado === "activa");
      if (!cuenta) {
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      if (cuerpo.fecha < cuenta.datos.fechaApertura) {
        await route.fulfill({
          status: 400,
          json: { title: "Revisa los campos indicados.", errors: { fecha: ["La fecha no puede ser anterior a la fecha de apertura de la cuenta."] } },
        });
        return;
      }
      const anterior = movimientos[indice];
      const cuentaAnterior = cuentas.find((c) => c.id === anterior.cuentaId);
      if (cuentaAnterior && anterior.estado === "confirmada") {
        aplicarSaldo(cuentaAnterior, anterior.tipo, anterior.monto, -1);
      }
      movimientos[indice] = { ...anterior, ...cuerpo, cuenta: cuenta.datos.nombre, moneda: cuenta.datos.moneda, monto: cuerpo.monto };
      if (movimientos[indice].estado === "confirmada") {
        aplicarSaldo(cuenta, movimientos[indice].tipo, movimientos[indice].monto, 1);
      }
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
        await route.fulfill({ status: 404, json: { title: "Not Found" } });
        return;
      }
      const cuenta = cuentas.find((c) => c.id === movimiento.cuentaId);
      if (accion === "confirmar") {
        if (movimiento.estado === "anulada" || !cuenta || cuenta.estado !== "activa") {
          await route.fulfill({ status: 409, json: { title: "El movimiento no admite confirmación." } });
          return;
        }
        if (movimiento.estado === "por_revisar") {
          movimiento.estado = "confirmada";
          movimiento.confirmadaEn = new Date().toISOString();
          aplicarSaldo(cuenta, movimiento.tipo, movimiento.monto, 1);
          historial[id] = [...(historial[id] ?? []), { autorId: "test-user", fecha: new Date().toISOString(), accion: "confirmar", cambio: {} }];
        }
        await route.fulfill({ json: movimiento });
        return;
      }
      if (!cuenta || cuenta.estado !== "activa") {
        await route.fulfill({ status: 409, json: { title: "No puedes anular una transacción de una cuenta archivada." } });
        return;
      }
      const cuerpo = request.postDataJSON() as { motivo: string };
      if (movimiento.estado !== "anulada") {
        if (movimiento.estado === "confirmada") {
          aplicarSaldo(cuenta, movimiento.tipo, movimiento.monto, -1);
        }
        movimiento.estado = "anulada";
        movimiento.motivoAnulacion = cuerpo.motivo;
        historial[id] = [...(historial[id] ?? []), { autorId: "test-user", fecha: new Date().toISOString(), accion: "anular", cambio: {} }];
      }
      await route.fulfill({ status: 204 });
      return;
    }

    await route.fulfill({ status: 404, json: { title: `Ruta de prueba no configurada: ${metodo} ${ruta}` } });
  });

  return {
    getMovimientos: () => movimientos,
    getCuentas: () => cuentas,
    getEtiquetas: () => etiquetas,
    getUltimoCuerpo: () => ultimoCuerpo,
  };
}
