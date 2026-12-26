"use client";

import { useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Archive, Banknote, CircleAlert, Info, Landmark, LockKeyhole, Pencil, Plus, Wallet, X } from "lucide-react";
import {
  archivarCuenta,
  crearCuenta,
  decimalValido,
  editarCuenta,
  ErrorApi,
  esCuentaDeuda,
  formatearDinero,
  formatearFecha,
  hoyEnSantoDomingo,
  listarCuentas,
  mensajeErrorApi,
  nombresTipoCuenta,
  negarDinero,
  sumarDinero,
} from "@/app/lib/finanzas-api";
import type { Cuenta, DatosCuenta, Moneda, TipoCuenta } from "@/app/lib/finanzas-api";

import { PestanasMovimientos } from "@/app/components/finance-shell";
import { Field, FormMessage } from "@/app/components/form-controls";
import "@/app/cuentas.css";

const tiposCuenta: TipoCuenta[] = [
  "corriente",
  "ahorro",
  "efectivo",
  "billetera_digital",
  "tarjeta_credito",
  "prestamo",
];

type EstadoCuentaForm = {
  nombre: string;
  tipo: TipoCuenta;
  moneda: Moneda;
  saldoInicial: string;
  fechaApertura: string;
  institucion: string;
  ultimosCuatro: string;
  diaCorte: string;
  diaPago: string;
  pagoMinimo: string;
  limiteCredito: string;
  cuotasPactadas: string;
};

function estadoInicial(cuenta?: Cuenta): EstadoCuentaForm {
  const d = cuenta?.datos;
  return {
    nombre: d?.nombre ?? "",
    tipo: d?.tipo ?? "corriente",
    moneda: d?.moneda ?? "DOP",
    saldoInicial: d?.saldoInicial ?? "0",
    fechaApertura: d?.fechaApertura ?? hoyEnSantoDomingo(),
    institucion: d?.institucion ?? "",
    ultimosCuatro: d?.ultimosCuatro ?? "",
    diaCorte: d?.diaCorte ? String(d.diaCorte) : "",
    diaPago: d?.diaPago ? String(d.diaPago) : "",
    pagoMinimo: d?.pagoMinimo ?? "",
    limiteCredito: d?.limiteCredito ?? "",
    cuotasPactadas: d?.cuotasPactadas ? String(d.cuotasPactadas) : "",
  };
}

function enteroOpcional(valor: string): number | null {
  const limpio = valor.trim();
  return limpio === "" ? null : Number(limpio);
}

function FormularioCuenta({
  cuenta,
  onClose,
  onSaved,
  onRefresh,
}: {
  cuenta?: Cuenta;
  onClose: () => void;
  onSaved: (esEdicion: boolean) => void;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const dialogo = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    if (!dialogo.current?.open) dialogo.current?.showModal();
  }, []);
  const [valores, setValores] = useState<EstadoCuentaForm>(() => estadoInicial(cuenta));
  const [error, setError] = useState("");
  const [erroresCampo, setErroresCampo] = useState<Record<string, string[]>>({});
  const [enviando, setEnviando] = useState(false);

  const esDeuda = esCuentaDeuda(valores.tipo);
  const esTarjeta = valores.tipo === "tarjeta_credito";
  const esPrestamo = valores.tipo === "prestamo";

  function cambiar<K extends keyof EstadoCuentaForm>(clave: K, valor: EstadoCuentaForm[K]) {
    setValores((actual) => ({ ...actual, [clave]: valor }));
  }

  async function guardar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    setError("");
    setErroresCampo({});

    const nombre = valores.nombre.trim();
    if (!nombre || nombre.length > 100) {
      return setError("El nombre debe tener entre 1 y 100 caracteres.");
    }
    if (!decimalValido(valores.saldoInicial.trim(), true)) {
      return setError(`Indica ${esDeuda ? "la deuda" : "el saldo inicial"} con hasta 15 enteros y 4 decimales.`);
    }
    if (!valores.fechaApertura) {
      return setError("Indica la fecha de apertura.");
    }
    const ultimos = valores.ultimosCuatro.trim();
    if (ultimos && !/^\d{4}$/.test(ultimos)) {
      return setError("Indica únicamente los últimos cuatro dígitos.");
    }
    if (esDeuda && valores.pagoMinimo.trim() && !decimalValido(valores.pagoMinimo.trim(), false)) {
      return setError("El pago mínimo debe ser un importe no negativo de hasta 4 decimales.");
    }
    if (esTarjeta && valores.limiteCredito.trim() && !decimalValido(valores.limiteCredito.trim(), false)) {
      return setError("El límite de crédito debe ser un importe no negativo de hasta 4 decimales.");
    }

    const datos: DatosCuenta = {
      nombre,
      tipo: valores.tipo,
      moneda: valores.moneda,
      saldoInicial: valores.saldoInicial.trim(),
      fechaApertura: valores.fechaApertura,
      institucion: valores.institucion.trim() || null,
      ultimosCuatro: ultimos || null,
      diaCorte: esTarjeta ? enteroOpcional(valores.diaCorte) : null,
      diaPago: esDeuda ? enteroOpcional(valores.diaPago) : null,
      pagoMinimo: esDeuda ? (valores.pagoMinimo.trim() || null) : null,
      limiteCredito: esTarjeta ? (valores.limiteCredito.trim() || null) : null,
      cuotasPactadas: esPrestamo ? enteroOpcional(valores.cuotasPactadas) : null,
    };

    setEnviando(true);
    try {
      if (cuenta) await editarCuenta(cuenta.id, datos);
      else await crearCuenta(datos);
      dialogo.current?.close();
      onSaved(Boolean(cuenta));
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/cuentas");
        return;
      }
      if (fallo instanceof ErrorApi && fallo.errors) setErroresCampo(fallo.errors);
      setError(mensajeErrorApi(fallo, "No se pudo guardar la cuenta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  const errorSaldo = erroresCampo.saldoInicial?.join(" ");

  return (
    <dialog aria-labelledby="account-form-title" className="finance-drawer cuentas-cajon" onClose={onClose} ref={dialogo}>
      <div className="movement-form-heading">
        <div>
          <h2 id="account-form-title">{cuenta ? "Editar cuenta" : "Agregar cuenta"}</h2>
          <p>{esDeuda ? "En tarjetas y préstamos, el importe positivo representa lo que debes." : "Registra el saldo inicial en la moneda de la cuenta."}</p>
        </div>
        <button aria-label="Cerrar" className="icon-button" onClick={() => dialogo.current?.close()} type="button">
          <X aria-hidden="true" size={19} />
        </button>
      </div>

      <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <FormMessage tone="error">{error}</FormMessage> : null}

        <div className="movement-form-grid">
          <div className="form-field">
            <label htmlFor="cuenta-nombre">Nombre <span aria-hidden="true">*</span></label>
            <input autoComplete="off" className="text-input" id="cuenta-nombre" maxLength={100} onChange={(e) => cambiar("nombre", e.target.value)} placeholder="Ej. Nómina" required value={valores.nombre} />
          </div>

          <div className="form-field">
            <label htmlFor="cuenta-tipo">Tipo <span aria-hidden="true">*</span></label>
            <select className="text-input" id="cuenta-tipo" onChange={(e) => cambiar("tipo", e.target.value as TipoCuenta)} value={valores.tipo}>
              {tiposCuenta.map((tipo) => <option key={tipo} value={tipo}>{nombresTipoCuenta[tipo]}</option>)}
            </select>
          </div>

          <div className="form-field">
            <label htmlFor="cuenta-moneda">Moneda <span aria-hidden="true">*</span></label>
            <select aria-describedby="cuenta-moneda-hint" className="text-input" id="cuenta-moneda" onChange={(e) => cambiar("moneda", e.target.value as Moneda)} value={valores.moneda}>
              <option value="DOP">DOP</option>
              <option value="USD">USD</option>
            </select>
            <span className="field-hint" id="cuenta-moneda-hint">Solo puede cambiarse si la cuenta no tiene movimientos.</span>
          </div>

          <div className="form-field">
            <label htmlFor="cuenta-saldo">{esDeuda ? (cuenta ? "Deuda inicial" : "Deuda actual") : "Saldo inicial"} <span aria-hidden="true">*</span></label>
            <input
              aria-describedby={errorSaldo ? "cuenta-saldo-error" : undefined}
              aria-invalid={Boolean(errorSaldo)}
              autoComplete="off"
              className="text-input"
              id="cuenta-saldo"
              inputMode="decimal"
              onChange={(e) => cambiar("saldoInicial", e.target.value)}
              placeholder="0.00"
              required
              type="text"
              value={valores.saldoInicial}
            />
            {errorSaldo ? <span className="field-error" id="cuenta-saldo-error" role="alert">{errorSaldo}</span> : null}
          </div>

          <div className="form-field">
            <label htmlFor="cuenta-fecha">Fecha de apertura <span aria-hidden="true">*</span></label>
            <input className="text-input" id="cuenta-fecha" onChange={(e) => cambiar("fechaApertura", e.target.value)} required type="date" value={valores.fechaApertura} />
          </div>

          <Field id="cuenta-institucion" label="Institución">
            <input autoComplete="off" className="text-input" id="cuenta-institucion" maxLength={100} onChange={(e) => cambiar("institucion", e.target.value)} placeholder="Opcional" value={valores.institucion} />
          </Field>

          <div className="form-field">
            <label htmlFor="cuenta-ultimos">Últimos 4 dígitos</label>
            <input
              aria-describedby="cuenta-ultimos-hint"
              autoComplete="off"
              className="text-input"
              id="cuenta-ultimos"
              inputMode="numeric"
              maxLength={4}
              onChange={(e) => cambiar("ultimosCuatro", e.target.value.replace(/\D/g, "").slice(0, 4))}
              placeholder="0123"
              value={valores.ultimosCuatro}
            />
            <span className="field-hint" id="cuenta-ultimos-hint">Solo los últimos cuatro dígitos. Nunca ingreses el número completo ni el CVV.</span>
          </div>

          {esTarjeta ? (
            <>
              <div className="form-field">
                <label htmlFor="cuenta-corte">Día de corte</label>
                <input className="text-input" id="cuenta-corte" max={31} min={1} onChange={(e) => cambiar("diaCorte", e.target.value)} placeholder="1–31" type="number" value={valores.diaCorte} />
              </div>
              <div className="form-field">
                <label htmlFor="cuenta-limite">Límite de crédito</label>
                <input autoComplete="off" className="text-input" id="cuenta-limite" inputMode="decimal" onChange={(e) => cambiar("limiteCredito", e.target.value)} placeholder="0.00" type="text" value={valores.limiteCredito} />
              </div>
            </>
          ) : null}

          {esDeuda ? (
            <>
              <div className="form-field">
                <label htmlFor="cuenta-pago">Día de pago</label>
                <input className="text-input" id="cuenta-pago" max={31} min={1} onChange={(e) => cambiar("diaPago", e.target.value)} placeholder="1–31" type="number" value={valores.diaPago} />
              </div>
              <div className="form-field">
                <label htmlFor="cuenta-minimo">Pago mínimo</label>
                <input autoComplete="off" className="text-input" id="cuenta-minimo" inputMode="decimal" onChange={(e) => cambiar("pagoMinimo", e.target.value)} placeholder="0.00" type="text" value={valores.pagoMinimo} />
              </div>
            </>
          ) : null}

          {esPrestamo ? (
            <div className="form-field">
              <label htmlFor="cuenta-cuotas">Cuotas pactadas</label>
              <input className="text-input" id="cuenta-cuotas" min={1} onChange={(e) => cambiar("cuotasPactadas", e.target.value)} placeholder="Ej. 24" type="number" value={valores.cuotasPactadas} />
            </div>
          ) : null}
        </div>

        <div className="movement-form-actions">
          <p><span aria-hidden="true">*</span> Campos necesarios</p>
          <div>
            <button className="button button-secondary" onClick={() => dialogo.current?.close()} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : cuenta ? "Guardar cambios" : "Crear cuenta"}
            </button>
          </div>
        </div>
      </form>
    </dialog>
  );
}


const coloresSaldo = ["#0b3b66", "#2075b7", "#75a6d3", "#ff9326", "#4f8ec5"];

function nombreCuenta({ datos }: Cuenta) {
  return datos.ultimosCuatro ? datos.nombre + " ··" + datos.ultimosCuatro : datos.nombre;
}

function totalCuentas(cuentas: Cuenta[]) {
  return cuentas.reduce((saldo, cuenta) => sumarDinero(saldo, cuenta.saldoActual), "0");
}

function cantidadCuentas(cantidad: number) {
  return cantidad === 1 ? "1 cuenta" : cantidad + " cuentas";
}

function cantidadPasivos(cuentas: Cuenta[]) {
  const tarjetas = cuentas.filter(({ datos }) => datos.tipo === "tarjeta_credito").length;
  const prestamos = cuentas.length - tarjetas;
  return [
    tarjetas > 0 && (tarjetas === 1 ? "1 tarjeta" : tarjetas + " tarjetas"),
    prestamos > 0 && (prestamos === 1 ? "1 préstamo" : prestamos + " préstamos"),
  ].filter(Boolean).join(" y ") || "0 cuentas";
}

function siguientePago(hoy: string, diaPago: number) {
  const [anio, mes, dia] = hoy.split("-").map(Number);
  let mesPago = mes - 1;
  const diasDelMes = () => new Date(Date.UTC(anio, mesPago + 1, 0)).getUTCDate();
  if (Math.min(diaPago, diasDelMes()) < dia) mesPago += 1;
  const fecha = new Date(Date.UTC(anio, mesPago, Math.min(diaPago, diasDelMes()), 16));
  return new Intl.DateTimeFormat("es-DO", {
    weekday: "short", day: "numeric", month: "short", timeZone: "America/Santo_Domingo",
  }).format(fecha).replace(/[,\.]| de/g, "");
}

function ResumenCuentas({ activos, pasivos, moneda }: { activos: Cuenta[]; pasivos: Cuenta[]; moneda: Moneda }) {
  const otra = moneda === "DOP" ? "USD" : "DOP";
  const enMoneda = (cuentas: Cuenta[], seleccion: Moneda) => cuentas.filter((cuenta) => cuenta.datos.moneda === seleccion);
  const activosPrincipal = enMoneda(activos, moneda);
  const pasivosPrincipal = enMoneda(pasivos, moneda);
  const activosOtra = enMoneda(activos, otra);
  const pasivosOtra = enMoneda(pasivos, otra);
  const saldo = totalCuentas(activosPrincipal);
  const deuda = totalCuentas(pasivosPrincipal);
  const saldoOtra = totalCuentas(activosOtra);
  const deudaOtra = totalCuentas(pasivosOtra);
  const detalle = (cuentas: Cuenta[], total: string) => cuentas.length
    ? " · más " + formatearDinero(total, otra) + " en " + cantidadCuentas(cuentas.length)
    : "";

  return (
    <div className="cuentas-resumen">
      <section className="panel">
        <h2 className="panel-label">Activos</h2>
        <p className="panel-amount">{formatearDinero(saldo, moneda)}</p>
        <p className="panel-lead">{cantidadCuentas(activosPrincipal.length)}{detalle(activosOtra, saldoOtra)}</p>
      </section>
      <section className="panel">
        <h2 className="panel-label">Pasivos</h2>
        <p className="panel-amount">{formatearDinero(deuda, moneda)}</p>
        <p className="panel-lead">{cantidadPasivos(pasivosPrincipal)}{detalle(pasivosOtra, deudaOtra)}</p>
      </section>
      <section className="panel panel-dark">
        <h2 className="panel-label">Patrimonio neto</h2>
        <p className="panel-amount">{formatearDinero(sumarDinero(saldo, negarDinero(deuda)), moneda)}</p>
        <p className="panel-lead">Activos menos pasivos{detalle([...activosOtra, ...pasivosOtra], sumarDinero(saldoOtra, negarDinero(deudaOtra)))}</p>
      </section>
    </div>
  );
}

function DistribucionSaldos({ segmentos }: { segmentos: { cuenta: Cuenta; porcentaje: number; inicio: number }[] }) {
  return (
    <svg className="cuentas-distribucion" viewBox="0 0 100 12" preserveAspectRatio="none" role="img"
      aria-label={"Distribución de saldos positivos. " + segmentos.map(({ cuenta, porcentaje }) =>
        nombreCuenta(cuenta) + ": " + formatearDinero(cuenta.saldoActual, cuenta.datos.moneda) + ", " +
        Math.round(porcentaje) + " %").join("; ")}>
      {segmentos.map(({ cuenta, porcentaje, inicio }, indice) => (
        <rect key={cuenta.id} x={inicio} y="0" width={porcentaje} height="12" fill={coloresSaldo[indice % coloresSaldo.length]}
          stroke="white" strokeWidth="2" vectorEffect="non-scaling-stroke" />
      ))}
    </svg>
  );
}

export function AccountsPage({ abrirNueva = false }: { abrirNueva?: boolean }) {
  const router = useRouter();
  const [cuentas, setCuentas] = useState<Cuenta[] | null>(null);
  const [verArchivadas, setVerArchivadas] = useState(false);
  const [version, setVersion] = useState(0);
  const [error, setError] = useState("");
  const [aviso, setAviso] = useState<{ texto: string; error?: boolean }>();
  const [modoFormulario, setModoFormulario] = useState<"nuevo" | Cuenta | null>(abrirNueva ? "nuevo" : null);
  const [archivarId, setArchivarId] = useState("");
  const [archivando, setArchivando] = useState(false);
  const agregar = useRef<HTMLButtonElement>(null);
  const origenFormulario = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    const control = new AbortController();
    listarCuentas(true, control.signal)
      .then((lista) => {
        if (!control.signal.aborted) setCuentas(lista);
      })
      .catch((fallo: unknown) => {
        if (control.signal.aborted) return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/cuentas");
          return;
        }
        setError(mensajeErrorApi(fallo, "No se pudieron cargar las cuentas."));
      });
    return () => control.abort();
  }, [router, version]);

  function recargar() {
    setError("");
    setVersion((actual) => actual + 1);
  }

  function abrirFormulario(modo: "nuevo" | Cuenta, boton: HTMLButtonElement) {
    origenFormulario.current = boton;
    setAviso(undefined);
    setModoFormulario(modo);
  }

  function cerrarFormulario() {
    setModoFormulario(null);
    (origenFormulario.current?.isConnected ? origenFormulario.current : agregar.current)?.focus();
  }

  async function confirmarArchivo(id: string) {
    setArchivando(true);
    try {
      await archivarCuenta(id);
      setAviso({ texto: "La cuenta fue archivada. Sus movimientos se conservan en el historial." });
      setArchivarId("");
      agregar.current?.focus();
      recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/cuentas");
        return;
      }
      setAviso({ texto: mensajeErrorApi(fallo, "No se pudo archivar la cuenta."), error: true });
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setArchivarId("");
        recargar();
      }
    } finally {
      setArchivando(false);
    }
  }

  const hoy = hoyEnSantoDomingo();
  const fechaSaldo = formatearFecha(hoy).replace(/\.| de/g, "");
  const activas = cuentas?.filter((cuenta) => cuenta.estado === "activa") ?? [];
  const archivadas = cuentas?.filter((cuenta) => cuenta.estado === "archivada") ?? [];
  const activos = activas.filter(({ datos }) => !esCuentaDeuda(datos.tipo));
  const pasivos = activas.filter(({ datos }) => esCuentaDeuda(datos.tipo));
  const moneda = activas.some(({ datos }) => datos.moneda === "DOP") || activas.length === 0 ? "DOP" : "USD";
  const positivos = activos.filter(({ datos, saldoActual }) => datos.moneda === moneda && Number(saldoActual) > 0);
  const totalPositivo = Number(totalCuentas(positivos));
  const segmentos: { cuenta: Cuenta; porcentaje: number; inicio: number }[] = [];
  let inicio = 0;
  for (const cuenta of positivos) {
    const porcentaje = 100 * Number(cuenta.saldoActual) / totalPositivo;
    segmentos.push({ cuenta, porcentaje, inicio });
    inicio += porcentaje;
  }
  const porcentajes = new Map(segmentos.map(({ cuenta, porcentaje }) => [cuenta.id, Math.round(porcentaje)]));

  function fila(cuenta: Cuenta) {
    const { datos, estado, id, saldoActual } = cuenta;
    const deuda = esCuentaDeuda(datos.tipo);
    const Icono = datos.tipo === "efectivo" ? Banknote : datos.tipo === "billetera_digital" ? Wallet : Landmark;
    const pago = [
      datos.pagoMinimo !== null && "Pago mínimo " + formatearDinero(datos.pagoMinimo, datos.moneda),
      datos.diaPago && (datos.pagoMinimo === null ? "Vence " : "vence ") + siguientePago(hoy, datos.diaPago),
    ].filter(Boolean).join(" · ");
    const tipo = datos.tipo === "corriente" ? "Corriente" : datos.tipo === "ahorro" ? "Ahorro" : nombresTipoCuenta[datos.tipo];
    const detalle = [tipo, datos.moneda, datos.institucion].filter(Boolean).join(" · ");
    const limite = datos.limiteCredito;
    const uso = limite !== null && Number(limite) > 0 ? Math.max(0, 100 * Number(saldoActual) / Number(limite)) : null;

    return (
      <li className="cuentas-fila" key={id}>
        <div className="cuentas-fila-cabecera">
          {!deuda && <span className="cuentas-icono"><Icono aria-hidden="true" size={18} /></span>}
          <div className="cuentas-identidad">
            <strong>{nombreCuenta(cuenta)}</strong>
            <small className={deuda && datos.pagoMinimo !== null ? "cuentas-pago" : undefined}>{deuda && pago ? pago : detalle}</small>
            {deuda && datos.cuotasPactadas && <small>{datos.cuotasPactadas} cuotas pactadas</small>}
            {estado === "archivada" && <small>Apertura {formatearFecha(datos.fechaApertura)}</small>}
          </div>
          <div className="cuentas-saldo">
            <strong>{formatearDinero(saldoActual, datos.moneda)}</strong>
            {porcentajes.has(id) && <small>{porcentajes.get(id)} %</small>}
          </div>
          {estado === "activa" && (
            <div className="row-actions">
              <button aria-label={"Editar " + datos.nombre} className="icon-button" onClick={(e) => abrirFormulario(cuenta, e.currentTarget)} type="button">
                <Pencil aria-hidden="true" size={15} />
              </button>
              <button aria-label={"Archivar " + datos.nombre} aria-expanded={archivarId === id} className="icon-button" disabled={archivando} onClick={() => setArchivarId(id)} type="button">
                <Archive aria-hidden="true" size={15} />
              </button>
            </div>
          )}
        </div>
        {limite !== null && uso !== null && (
          <svg className="cuentas-uso" viewBox="0 0 100 6" preserveAspectRatio="none" role="img"
            aria-label={Math.round(uso) + " % usado de " + formatearDinero(limite, datos.moneda)}>
            <rect width="100" height="6" fill="#e3ded4" />
            <rect width={Math.min(uso, 100)} height="6" fill={uso > 50 ? "#ff9326" : "#2075b7"} />
          </svg>
        )}
        {(limite !== null || Boolean(datos.diaCorte)) && (
          <div className="cuentas-limite">
            <small>{[limite !== null && "Límite " + formatearDinero(limite, datos.moneda), datos.diaCorte && "corte " + datos.diaCorte].filter(Boolean).join(" · ")}</small>
            {uso !== null && <small>{Math.round(uso)} % usado</small>}
          </div>
        )}
        {archivarId === id && (
          <div className="cancel-confirmation" role="region" aria-label={"Confirmar archivo de " + datos.nombre}>
            <p><strong>¿Archivar «{datos.nombre}»?</strong></p>
            <p>Liberará un cupo de tu plan. Sus movimientos previos permanecerán en el historial.</p>
            <div>
              <button className="button button-secondary" disabled={archivando} onClick={() => setArchivarId("")} type="button">Cancelar</button>
              <button autoFocus className="button button-danger" disabled={archivando} onClick={() => void confirmarArchivo(id)} type="button">
                {archivando ? "Archivando…" : "Archivar cuenta"}
              </button>
            </div>
          </div>
        )}
      </li>
    );
  }

  return (
    <div className="cuentas-pagina">
      <header className="finance-page-heading">
        <div>
          <h1>Cuentas y tarjetas</h1>
          <p className="page-lead">Saldos al {fechaSaldo}. De las tarjetas guardamos solo el nombre y los últimos 4 dígitos.</p>
        </div>
        <div className="finance-actions">
          <button aria-pressed={verArchivadas} className="button button-secondary" onClick={() => setVerArchivadas(!verArchivadas)} type="button">
            {verArchivadas ? "Ocultar archivadas" : "Ver archivadas"}{archivadas.length > 0 && " (" + archivadas.length + ")"}
          </button>
          <button className="button button-primary" onClick={(e) => abrirFormulario("nuevo", e.currentTarget)} ref={agregar} type="button">
            <Plus aria-hidden="true" size={16} />Agregar cuenta
          </button>
        </div>
      </header>
      <PestanasMovimientos activa="cuentas" />

      {aviso && <FormMessage tone={aviso.error ? "error" : "success"}>{aviso.texto}</FormMessage>}
      {error && (
        <div className="page-error" role="alert">
          <CircleAlert aria-hidden="true" size={20} />
          <div><strong>No pudimos cargar las cuentas.</strong><p>{error}</p></div>
          <button className="button button-secondary" onClick={recargar} type="button">Volver a intentar</button>
        </div>
      )}
      {!cuentas && !error && <p className="panel-lead" role="status">Cargando cuentas…</p>}
      {cuentas && (
        <>
          <ResumenCuentas activos={activos} pasivos={pasivos} moneda={moneda} />
          <div className="cuentas-paneles">
            <section aria-labelledby="cuentas-activas" className="panel">
              <header className="panel-head"><div><h2 id="cuentas-activas">Cuentas</h2><p className="panel-lead">Dinero disponible</p></div></header>
              {segmentos.length > 0 && <DistribucionSaldos segmentos={segmentos} />}
              {activos.length ? <ul className="cuentas-lista">{activos.map(fila)}</ul> : <p className="panel-lead">Aún no tienes cuentas de activo.</p>}
              <p className="sand-note"><Info aria-hidden="true" size={15} />Las cuentas no se eliminan. Si ya no usas una, archívala: su historial sigue guardado.</p>
            </section>
            <section aria-labelledby="cuentas-pasivos" className="panel">
              <header className="panel-head"><div><h2 id="cuentas-pasivos">Tarjetas y préstamos</h2><p className="panel-lead">Lo que debes y cuándo vence</p></div></header>
              {pasivos.length ? <ul className="cuentas-lista">{pasivos.map(fila)}</ul> : <p className="panel-lead">Aún no tienes tarjetas ni préstamos.</p>}
              <p className="sand-note cuentas-privacidad"><LockKeyhole aria-hidden="true" size={15} />No guardamos vencimiento, CVV ni dirección de tus tarjetas.</p>
            </section>
            {verArchivadas && (
              <section aria-labelledby="cuentas-archivadas" className="panel cuentas-archivo">
                <header className="panel-head"><h2 id="cuentas-archivadas">Cuentas archivadas</h2></header>
                {archivadas.length ? <ul className="cuentas-lista">{archivadas.map(fila)}</ul> : <p className="panel-lead">No tienes cuentas archivadas.</p>}
              </section>
            )}
          </div>
        </>
      )}

      {modoFormulario && (
        <FormularioCuenta
          cuenta={modoFormulario === "nuevo" ? undefined : modoFormulario}
          key={modoFormulario === "nuevo" ? "nuevo" : modoFormulario.id}
          onClose={cerrarFormulario}
          onRefresh={recargar}
          onSaved={(esEdicion) => {
            setAviso({ texto: esEdicion ? "La cuenta se actualizó." : "La cuenta se creó correctamente." });
            recargar();
          }}
        />
      )}
    </div>
  );
}
