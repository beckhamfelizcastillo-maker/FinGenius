export type DatoMovimientoPrueba = {
  id: string;
  cuentaId: string;
  cuenta: string;
  moneda: "DOP" | "USD";
  tipo: "ingreso" | "gasto";
  monto: number;
  fecha: string;
  descripcion: string;
  comercio: string;
  categoriaId: string | null;
  etiquetaIds: string[];
  partes: { categoriaId: string; monto: number }[];
  estado: "confirmada" | "por_revisar" | "anulada";
  origen: "manual";
  duplicadoDeId: string | null;
  confirmadaEn: string | null;
  motivoAnulacion: string | null;
};

const fechaHoy = () => {
  const partes = new Intl.DateTimeFormat("en-CA", {
    timeZone: "America/Santo_Domingo",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(new Date());
  const parte = (tipo: Intl.DateTimeFormatPartTypes) => partes.find((p) => p.type === tipo)?.value ?? "";
  return `${parte("year")}-${parte("month")}-${parte("day")}`;
};

function desplazarDia(fecha: string, dias: number) {
  const [anio, mes, dia] = fecha.split("-").map(Number);
  const valor = new Date(Date.UTC(anio, mes - 1, dia + dias));
  return `${valor.getUTCFullYear()}-${String(valor.getUTCMonth() + 1).padStart(2, "0")}-${String(valor.getUTCDate()).padStart(2, "0")}`;
}

export type DatoCuentaPrueba = {
  id: string;
  estado: "activa" | "archivada";
  datos: {
    nombre: string;
    tipo: "ahorro" | "corriente" | "efectivo" | "billetera_digital" | "tarjeta_credito" | "prestamo";
    moneda: "DOP" | "USD";
    saldoInicial: number;
    fechaApertura: string;
    institucion: string | null;
    ultimosCuatro: string | null;
    diaCorte: number | null;
    diaPago: number | null;
    pagoMinimo: number | null;
    limiteCredito: number | null;
    cuotasPactadas: number | null;
  };
  saldoActual: number;
};

export type DatoCategoriaPrueba = {
  id: string;
  nombre: string;
  tipo: "ingreso" | "gasto";
  categoriaPadreId: string | null;
  esSistema: boolean;
  activa: boolean;
  reasignarAId: string | null;
};

export type DatoEtiquetaPrueba = {
  id: string;
  nombre: string;
  activa: boolean;
};

const ahora = new Date().toISOString();
const hoy = fechaHoy();
const aperturaBase = desplazarDia(hoy, -30);

export const datosPrueba = {
  cuentas: [
    {
      id: "10000000-0000-4000-8000-000000000001",
      estado: "activa",
      datos: {
        nombre: "Nómina",
        tipo: "corriente",
        moneda: "DOP",
        saldoInicial: 8000,
        fechaApertura: aperturaBase,
        institucion: "Banco Ejemplo",
        ultimosCuatro: "0123",
        diaCorte: null,
        diaPago: null,
        pagoMinimo: null,
        limiteCredito: null,
        cuotasPactadas: null,
      },
      saldoActual: 8400.25,
    },
    {
      id: "10000000-0000-4000-8000-000000000002",
      estado: "activa",
      datos: {
        nombre: "Ahorros",
        tipo: "ahorro",
        moneda: "USD",
        saldoInicial: 500,
        fechaApertura: aperturaBase,
        institucion: null,
        ultimosCuatro: null,
        diaCorte: null,
        diaPago: null,
        pagoMinimo: null,
        limiteCredito: null,
        cuotasPactadas: null,
      },
      saldoActual: 510,
    },
    {
      id: "10000000-0000-4000-8000-000000000003",
      estado: "activa",
      datos: {
        nombre: "Tarjeta Visa",
        tipo: "tarjeta_credito",
        moneda: "DOP",
        saldoInicial: 1500,
        fechaApertura: aperturaBase,
        institucion: "Banco Ejemplo",
        ultimosCuatro: "4242",
        diaCorte: 15,
        diaPago: 5,
        pagoMinimo: 500,
        limiteCredito: 50000,
        cuotasPactadas: null,
      },
      saldoActual: 1500,
    },
  ] satisfies DatoCuentaPrueba[],
  categorias: [
    { id: "20000000-0000-4000-8000-000000000001", nombre: "Alimentación", tipo: "gasto", categoriaPadreId: null, esSistema: true, activa: true, reasignarAId: null },
    { id: "20000000-0000-4000-8000-000000000002", nombre: "Transporte", tipo: "gasto", categoriaPadreId: null, esSistema: true, activa: true, reasignarAId: null },
    { id: "20000000-0000-4000-8000-000000000003", nombre: "Salario", tipo: "ingreso", categoriaPadreId: null, esSistema: true, activa: true, reasignarAId: null },
  ] satisfies DatoCategoriaPrueba[],
  etiquetas: [
    { id: "30000000-0000-4000-8000-000000000001", nombre: "Personal", activa: true },
    { id: "30000000-0000-4000-8000-000000000002", nombre: "Trabajo", activa: true },
  ] satisfies DatoEtiquetaPrueba[],
  movimientos: [
    {
      id: "40000000-0000-4000-8000-000000000001", cuentaId: "10000000-0000-4000-8000-000000000001", cuenta: "Nómina", moneda: "DOP", tipo: "gasto", monto: 250, fecha: hoy,
      descripcion: "Taxi", comercio: "Uber", categoriaId: "20000000-0000-4000-8000-000000000002", etiquetaIds: ["30000000-0000-4000-8000-000000000001"], partes: [], estado: "confirmada", origen: "manual", duplicadoDeId: null, confirmadaEn: ahora, motivoAnulacion: null,
    },
    {
      id: "40000000-0000-4000-8000-000000000002", cuentaId: "10000000-0000-4000-8000-000000000001", cuenta: "Nómina", moneda: "DOP", tipo: "ingreso", monto: 20000, fecha: desplazarDia(hoy, -1),
      descripcion: "Pago de nómina", comercio: "", categoriaId: "20000000-0000-4000-8000-000000000003", etiquetaIds: ["30000000-0000-4000-8000-000000000002"], partes: [], estado: "confirmada", origen: "manual", duplicadoDeId: null, confirmadaEn: ahora, motivoAnulacion: null,
    },
    {
      id: "40000000-0000-4000-8000-000000000003", cuentaId: "10000000-0000-4000-8000-000000000002", cuenta: "Ahorros", moneda: "USD", tipo: "gasto", monto: 12.49, fecha: desplazarDia(hoy, -2),
      descripcion: "Suscripción de diseño", comercio: "Estudio", categoriaId: "20000000-0000-4000-8000-000000000001", etiquetaIds: [], partes: [], estado: "confirmada", origen: "manual", duplicadoDeId: null, confirmadaEn: ahora, motivoAnulacion: null,
    },
    {
      id: "40000000-0000-4000-8000-000000000004", cuentaId: "10000000-0000-4000-8000-000000000002", cuenta: "Ahorros", moneda: "USD", tipo: "ingreso", monto: 400, fecha: desplazarDia(hoy, -3),
      descripcion: "Proyecto freelance", comercio: "Cliente", categoriaId: "20000000-0000-4000-8000-000000000003", etiquetaIds: [], partes: [], estado: "confirmada", origen: "manual", duplicadoDeId: null, confirmadaEn: ahora, motivoAnulacion: null,
    },
    {
      id: "40000000-0000-4000-8000-000000000005", cuentaId: "10000000-0000-4000-8000-000000000001", cuenta: "Nómina", moneda: "DOP", tipo: "gasto", monto: 305.75, fecha: desplazarDia(hoy, -4),
      descripcion: "Compra semanal", comercio: "Supermercado", categoriaId: "20000000-0000-4000-8000-000000000001", etiquetaIds: [], partes: [], estado: "confirmada", origen: "manual", duplicadoDeId: null, confirmadaEn: ahora, motivoAnulacion: null,
    },
  ] satisfies DatoMovimientoPrueba[],
};

export const fechaDePrueba = hoy;
