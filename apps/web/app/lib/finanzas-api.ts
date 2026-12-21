export type Moneda = "DOP" | "USD";
export type TipoMovimiento = "ingreso" | "gasto";
export type EstadoMovimiento = "confirmada" | "por_revisar" | "anulada";

export type Cuenta = {
  id: string;
  estado: "activa" | "archivada";
  datos: {
    nombre: string;
    moneda: Moneda;
    saldoInicial: string;
  };
  saldoActual: string;
};

export type Categoria = {
  id: string;
  nombre: string;
  tipo: TipoMovimiento;
  categoriaPadreId: string | null;
  esSistema: boolean;
  activa: boolean;
  reasignarAId: string | null;
};

export type Etiqueta = { id: string; nombre: string; activa: boolean };

export type Transaccion = {
  id: string;
  cuentaId: string;
  cuenta: string;
  moneda: Moneda;
  tipo: TipoMovimiento;
  monto: string;
  fecha: string;
  descripcion: string | null;
  comercio: string | null;
  categoriaId: string | null;
  etiquetaIds: string[];
  partes: { categoriaId: string; monto: string }[];
  estado: EstadoMovimiento;
  origen: string;
  duplicadoDeId: string | null;
  confirmadaEn: string | null;
  motivoAnulacion: string | null;
};

export type PaginaTransacciones = {
  elementos: Transaccion[];
  total: number;
  pagina: number;
  tamano: number;
};

export type CambioTransaccion = {
  autorId: string;
  fecha: string;
  accion: string;
  cambio: unknown;
};

export type FiltrosTransaccion = {
  desde?: string;
  hasta?: string;
  cuentaId?: string;
  categoriaId?: string;
  etiquetaId?: string;
  tipo?: TipoMovimiento;
  estado?: EstadoMovimiento | "todos";
  buscar?: string;
  pagina?: number;
  tamano?: number;
};

export type DatosTransaccion = {
  cuentaId: string;
  tipo: TipoMovimiento;
  monto: string;
  fecha: string;
  descripcion: string;
  comercio: string;
  categoriaId: string | null;
  etiquetaIds: string[];
  partes: { categoriaId: string; monto: string }[];
};

export class ErrorApi extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly errors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = "ErrorApi";
  }
}

type Problema = { title?: string; detail?: string; errors?: Record<string, string[]> };

async function decodificarJson<T>(respuesta: Response): Promise<T> {
  const texto = await respuesta.text();
  if (!texto) return undefined as T;

  // System.Text.Json emits decimal values as JSON numbers. Preserve those exact
  // digits as strings before JSON.parse so the UI never performs money math in
  // binary floating point.
  const decimalesComoTexto = texto.replace(
    /("(?:monto|saldoActual|saldoInicial|pagoMinimo|limiteCredito)"\s*:\s*)(-?\d+(?:\.\d+)?)/g,
    '$1"$2"',
  );
  return JSON.parse(decimalesComoTexto) as T;
}

async function solicitar<T>(ruta: string, opciones: RequestInit = {}): Promise<T> {
  const respuesta = await fetch(ruta, {
    ...opciones,
    cache: "no-store",
    credentials: "include",
    headers: {
      Accept: "application/json",
      ...(opciones.body ? { "Content-Type": "application/json" } : {}),
      ...opciones.headers,
    },
  });

  if (!respuesta.ok) {
    let problema: Problema = {};
    try {
      problema = await respuesta.json() as Problema;
    } catch {
      // A response without a ProblemDetails body still has a useful status.
    }
    throw new ErrorApi(
      problema.detail ?? problema.title ?? "No se pudo completar la solicitud.",
      respuesta.status,
      problema.errors,
    );
  }

  if (respuesta.status === 204) return undefined as T;
  return decodificarJson<T>(respuesta);
}

function cuerpoTransaccion(datos: DatosTransaccion): string {
  if (!/^(?:0|[1-9]\d*)(?:\.\d{1,4})?$/.test(datos.monto)) {
    throw new Error("El monto debe tener hasta cuatro decimales.");
  }
  const marca = "__MONTO_DECIMAL_EXACTO__";
  const json = JSON.stringify({ ...datos, monto: marca });
  return json.replace(`"monto":"${marca}"`, `"monto":${datos.monto}`);
}

export function listarTransacciones(
  filtros: FiltrosTransaccion = {},
  signal?: AbortSignal,
): Promise<PaginaTransacciones> {
  const parametros = new URLSearchParams();
  for (const [clave, valor] of Object.entries(filtros)) {
    if (valor !== undefined && valor !== "") parametros.set(clave, String(valor));
  }
  return solicitar(`/api/transacciones?${parametros.toString()}`, { signal });
}

export function cargarCatalogos(signal?: AbortSignal) {
  return Promise.all([
    solicitar<Cuenta[]>("/api/cuentas", { signal }),
    solicitar<Categoria[]>("/api/categorias?incluirInactivas=true", { signal }),
    solicitar<Etiqueta[]>("/api/etiquetas?incluirArchivadas=true", { signal }),
  ]);
}

export function crearTransaccion(datos: DatosTransaccion): Promise<Transaccion> {
  return solicitar("/api/transacciones", { method: "POST", body: cuerpoTransaccion(datos) });
}

export function editarTransaccion(id: string, datos: DatosTransaccion): Promise<Transaccion> {
  return solicitar(`/api/transacciones/${id}`, { method: "PUT", body: cuerpoTransaccion(datos) });
}

export function confirmarTransaccion(id: string): Promise<Transaccion> {
  return solicitar(`/api/transacciones/${id}/confirmar`, { method: "POST", body: "{}" });
}

export function anularTransaccion(id: string, motivo: string): Promise<void> {
  return solicitar(`/api/transacciones/${id}/anular`, {
    method: "POST",
    body: JSON.stringify({ motivo }),
  });
}

export function consultarDetalle(id: string, signal?: AbortSignal): Promise<Transaccion> {
  return solicitar(`/api/transacciones/${id}`, { signal });
}

export function consultarHistorial(id: string, signal?: AbortSignal): Promise<CambioTransaccion[]> {
  return solicitar(`/api/transacciones/${id}/historial`, { signal });
}

export type Resumen = {
  cuentas: Cuenta[];
  recientes: Transaccion[];
  periodo: { desde: string; hasta: string };
  totales: Record<Moneda, { ingresos: string; gastos: string }>;
};

function hoyEnSantoDomingo(): string {
  const partes = new Intl.DateTimeFormat("en-CA", {
    timeZone: "America/Santo_Domingo",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(new Date());
  const parte = (tipo: Intl.DateTimeFormatPartTypes) => partes.find((p) => p.type === tipo)?.value ?? "";
  return `${parte("year")}-${parte("month")}-${parte("day")}`;
}

function aDiezMiles(monto: string): bigint {
  const coincidencia = /^(-?)(\d+)(?:\.(\d{1,4}))?$/.exec(monto);
  if (!coincidencia) return 0n;
  const signo = coincidencia[1] === "-" ? -1n : 1n;
  const enteros = BigInt(coincidencia[2]);
  const fraccion = BigInt((coincidencia[3] ?? "").padEnd(4, "0"));
  return signo * (enteros * 10000n + fraccion);
}

function desdeDiezMiles(monto: bigint): string {
  const signo = monto < 0n ? "-" : "";
  const absoluto = monto < 0n ? -monto : monto;
  return `${signo}${absoluto / 10000n}.${String(absoluto % 10000n).padStart(4, "0")}`;
}

export function sumarDinero(...montos: string[]): string {
  return desdeDiezMiles(montos.reduce((total, monto) => total + aDiezMiles(monto), 0n));
}

export async function cargarResumen(signal?: AbortSignal): Promise<Resumen> {
  const hasta = hoyEnSantoDomingo();
  const desde = `${hasta.slice(0, 7)}-01`;
  const [cuentas, recientes, primeraPagina] = await Promise.all([
    solicitar<Cuenta[]>("/api/cuentas", { signal }),
    listarTransacciones({ estado: "confirmada", pagina: 1, tamano: 5 }, signal),
    listarTransacciones({ estado: "confirmada", desde, hasta, pagina: 1, tamano: 100 }, signal),
  ]);

  const cantidadPaginas = Math.ceil(primeraPagina.total / primeraPagina.tamano);
  const paginasRestantes: PaginaTransacciones[] = [];
  for (let numeroPagina = 2; numeroPagina <= cantidadPaginas; numeroPagina += 1) {
    paginasRestantes.push(await listarTransacciones({
      estado: "confirmada",
      desde,
      hasta,
      pagina: numeroPagina,
      tamano: primeraPagina.tamano,
    }, signal));
  }
  const movimientos = [primeraPagina, ...paginasRestantes].flatMap((pagina) => pagina.elementos);
  const totalesEscalados: Resumen["totales"] = {
    DOP: { ingresos: "0.0000", gastos: "0.0000" },
    USD: { ingresos: "0.0000", gastos: "0.0000" },
  };
  const acumulados: Record<Moneda, { ingresos: bigint; gastos: bigint }> = {
    DOP: { ingresos: 0n, gastos: 0n },
    USD: { ingresos: 0n, gastos: 0n },
  };

  for (const movimiento of movimientos) {
    acumulados[movimiento.moneda][movimiento.tipo === "ingreso" ? "ingresos" : "gastos"] += aDiezMiles(movimiento.monto);
  }
  for (const moneda of ["DOP", "USD"] as const) {
    totalesEscalados[moneda] = {
      ingresos: desdeDiezMiles(acumulados[moneda].ingresos),
      gastos: desdeDiezMiles(acumulados[moneda].gastos),
    };
  }

  return {
    cuentas: cuentas.filter((cuenta) => cuenta.estado === "activa"),
    recientes: recientes.elementos,
    periodo: { desde, hasta },
    totales: totalesEscalados,
  };
}

export function formatearDinero(monto: string, moneda: Moneda): string {
  const escalado = aDiezMiles(monto);
  const negativo = escalado < 0n;
  const absoluto = negativo ? -escalado : escalado;
  const centavos = (absoluto + 50n) / 100n;
  const entero = centavos / 100n;
  const fraccion = String(centavos % 100n).padStart(2, "0");
  const enteroLocalizado = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 0 }).format(entero);
  const partes = new Intl.NumberFormat("es-DO", {
    style: "currency",
    currency: moneda,
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).formatToParts(negativo ? -0.01 : 0.01);
  let yaInsertoEntero = false;
  return partes.map((parte) => {
    if (parte.type === "integer") {
      if (yaInsertoEntero) return "";
      yaInsertoEntero = true;
      return enteroLocalizado;
    }
    if (parte.type === "fraction") return fraccion;
    return parte.value;
  }).join("");
}

export function formatearFecha(fecha: string): string {
  const [anio, mes, dia] = fecha.split("-").map(Number);
  const valor = new Date(Date.UTC(anio, mes - 1, dia, 16));
  return new Intl.DateTimeFormat("es-DO", {
    day: "numeric",
    month: "short",
    year: "numeric",
    timeZone: "America/Santo_Domingo",
  }).format(valor);
}

export function nombreMovimiento(movimiento: Transaccion): string {
  return movimiento.descripcion?.trim() || movimiento.comercio?.trim() || "Movimiento sin descripción";
}
