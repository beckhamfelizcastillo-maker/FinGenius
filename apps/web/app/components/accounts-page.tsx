"use client";

import { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Archive, CircleAlert, CircleCheck, Pencil, Plus, WalletCards, X } from "lucide-react";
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
} from "@/app/lib/finanzas-api";
import type { Cuenta, DatosCuenta, Moneda, TipoCuenta } from "@/app/lib/finanzas-api";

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

function AccountForm({
  cuenta,
  onClose,
  onSaved,
  onRefresh,
}: {
  cuenta?: Cuenta;
  onClose: () => void;
  onSaved: (cuenta: Cuenta, esEdicion: boolean) => void;
  onRefresh: () => Promise<void>;
}) {
  const router = useRouter();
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
      const resultado = cuenta ? await editarCuenta(cuenta.id, datos) : await crearCuenta(datos);
      onSaved(resultado, Boolean(cuenta));
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/cuentas");
        return;
      }
      if (fallo instanceof ErrorApi && fallo.errors) setErroresCampo(fallo.errors);
      setError(mensajeErrorApi(fallo, "No se pudo guardar la cuenta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        await onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  const errorSaldo = erroresCampo.saldoInicial?.join(" ");

  return (
    <section aria-labelledby="account-form-title" className="movement-form-panel">
      <div className="movement-form-heading">
        <div>
          <p className="eyebrow">{cuenta ? "ACTUALIZAR CUENTA" : "NUEVA CUENTA"}</p>
          <h2 id="account-form-title">{cuenta ? "Editar cuenta" : "Crear cuenta"}</h2>
          <p>{esDeuda ? "En tarjetas y préstamos, el importe positivo representa lo que debes." : "Registra el saldo inicial en la moneda de la cuenta."}</p>
        </div>
        <button aria-label="Cerrar formulario de cuenta" className="icon-button" onClick={onClose} type="button">
          <X aria-hidden="true" size={19} />
        </button>
      </div>

      <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <div className="form-message error" role="alert"><CircleAlert aria-hidden="true" size={18} />{error}</div> : null}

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

          <div className="form-field">
            <label htmlFor="cuenta-institucion">Institución</label>
            <input autoComplete="off" className="text-input" id="cuenta-institucion" maxLength={100} onChange={(e) => cambiar("institucion", e.target.value)} placeholder="Opcional" value={valores.institucion} />
          </div>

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
            <button className="button button-quiet" onClick={onClose} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : cuenta ? "Guardar cambios" : "Crear cuenta"}
            </button>
          </div>
        </div>
      </form>
    </section>
  );
}

export function AccountsPage() {
  const router = useRouter();
  const [cuentas, setCuentas] = useState<Cuenta[]>([]);
  const [verArchivadas, setVerArchivadas] = useState(false);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState("");
  const [aviso, setAviso] = useState("");
  const [avisoExito, setAvisoExito] = useState(false);
  const [modoFormulario, setModoFormulario] = useState<"nuevo" | Cuenta | null>(null);
  const [archivarId, setArchivarId] = useState("");
  const [archivando, setArchivando] = useState(false);

  const recargar = useCallback(async (incluirArchivadas = verArchivadas) => {
    setCargando(true);
    try {
      const lista = await listarCuentas(incluirArchivadas);
      setCuentas(lista);
      setError("");
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/cuentas");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudieron cargar las cuentas."));
    } finally {
      setCargando(false);
    }
  }, [router, verArchivadas]);

  useEffect(() => {
    const control = new AbortController();
    listarCuentas(verArchivadas, control.signal)
      .then((lista) => {
        setCuentas(lista);
        setError("");
      })
      .catch((fallo: unknown) => {
        if (fallo instanceof Error && fallo.name === "AbortError") return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/cuentas");
          return;
        }
        setError(mensajeErrorApi(fallo, "No se pudieron cargar las cuentas."));
      })
      .finally(() => {
        if (!control.signal.aborted) setCargando(false);
      });
    return () => control.abort();
  }, [router, verArchivadas]);

  async function cuentaGuardada(_cuenta: Cuenta, esEdicion: boolean) {
    setModoFormulario(null);
    setAvisoExito(true);
    setAviso(esEdicion ? "La cuenta se actualizó." : "La cuenta se creó correctamente.");
    await recargar();
  }

  async function confirmarArchivo(id: string) {
    setArchivando(true);
    try {
      await archivarCuenta(id);
      setAvisoExito(true);
      setAviso("La cuenta fue archivada. Sus movimientos se conservan en el historial.");
      setArchivarId("");
      await recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/cuentas");
        return;
      }
      setAvisoExito(false);
      setAviso(mensajeErrorApi(fallo, "No se pudo archivar la cuenta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setArchivarId("");
        await recargar();
      }
    } finally {
      setArchivando(false);
    }
  }

  return (
    <div className="movements-page">
      <header className="finance-page-heading movements-heading">
        <div>
          <p className="eyebrow">CUENTAS FINANCIERAS</p>
          <h1>Tus cuentas.</h1>
          <p className="page-lead">Administra tus cuentas bancarias, efectivo, tarjetas y préstamos.</p>
        </div>
        <button className="button button-primary" onClick={() => { setModoFormulario("nuevo"); setAviso(""); }} type="button">
          <Plus aria-hidden="true" size={18} />Nueva cuenta
        </button>
      </header>

      {aviso ? (
        <div className={`inline-notice${avisoExito ? " notice-success" : " notice-error"}`} role={avisoExito ? "status" : "alert"}>
          {avisoExito ? <CircleCheck aria-hidden="true" size={18} /> : <CircleAlert aria-hidden="true" size={18} />}{aviso}
        </div>
      ) : null}

      {modoFormulario ? (
        <AccountForm
          cuenta={modoFormulario === "nuevo" ? undefined : modoFormulario}
          key={modoFormulario === "nuevo" ? "nuevo" : modoFormulario.id}
          onClose={() => setModoFormulario(null)}
          onRefresh={() => recargar()}
          onSaved={cuentaGuardada}
        />
      ) : null}

      <section aria-labelledby="accounts-list-title" className="list-section">
        <div className="list-toolbar">
          <div>
            <p className="eyebrow">LISTADO</p>
            <h2 id="accounts-list-title">{verArchivadas ? "Cuentas activas y archivadas" : "Cuentas activas"}</h2>
          </div>
          <label className="checkbox-row">
            <input
              checked={verArchivadas}
              onChange={(e) => {
                setCargando(true);
                setVerArchivadas(e.target.checked);
              }}
              type="checkbox"
            />
            <span>Ver archivadas</span>
          </label>
        </div>

        {error ? (
          <div className="page-error" role="alert">
            <CircleAlert aria-hidden="true" size={20} />
            <div><strong>No pudimos cargar las cuentas.</strong><p>{error}</p></div>
            <button className="button button-secondary" onClick={() => void recargar()} type="button">Volver a intentar</button>
          </div>
        ) : null}

        {cargando ? (
          <div aria-busy="true" className="table-loading"><span aria-hidden="true" className="loading-mark" /><span>Cargando cuentas…</span></div>
        ) : null}

        {!cargando && !error && cuentas.length === 0 ? (
          <div className="empty-state list-empty">
            <span aria-hidden="true" className="empty-icon"><WalletCards size={23} /></span>
            <h3>Aún no tienes cuentas</h3>
            <p>Crea tu primera cuenta para empezar a registrar ingresos y gastos.</p>
            <button className="button button-secondary" onClick={() => setModoFormulario("nuevo")} type="button">Crear cuenta</button>
          </div>
        ) : null}

        {!cargando && !error && cuentas.length > 0 ? (
          <div className="table-scroll">
            <table className="movement-table catalog-table">
              <caption className="visually-hidden">Cuentas financieras, tipo, estado y saldo o deuda</caption>
              <thead>
                <tr>
                  <th scope="col">Cuenta</th>
                  <th scope="col">Tipo</th>
                  <th scope="col">Apertura</th>
                  <th scope="col">Estado</th>
                  <th scope="col">Saldo / Deuda</th>
                  <th scope="col"><span className="visually-hidden">Acciones</span></th>
                </tr>
              </thead>
              <tbody>
                {cuentas.map((cuenta) => {
                  const deuda = esCuentaDeuda(cuenta.datos.tipo);
                  const activa = cuenta.estado === "activa";
                  return (
                    <tr key={cuenta.id}>
                      <td>
                        <span>
                          <strong>{cuenta.datos.nombre}</strong>
                          <small>
                            {[
                              cuenta.datos.institucion,
                              cuenta.datos.ultimosCuatro ? `•••• ${cuenta.datos.ultimosCuatro}` : null,
                            ].filter(Boolean).join(" · ") || cuenta.datos.moneda}
                          </small>
                        </span>
                      </td>
                      <td>{nombresTipoCuenta[cuenta.datos.tipo]}<small>{cuenta.datos.moneda}</small></td>
                      <td>{formatearFecha(cuenta.datos.fechaApertura)}</td>
                      <td>
                        <span className={`state-badge${activa ? "" : " anulada"}`}>
                          <span aria-hidden="true" />{activa ? "Activa" : "Archivada"}
                        </span>
                      </td>
                      <td className={`amount-cell${deuda ? " gasto" : " ingreso"}`}>
                        <small>{deuda ? "Deuda" : "Saldo"}</small>
                        {formatearDinero(cuenta.saldoActual, cuenta.datos.moneda)}
                      </td>
                      <td>
                        {activa ? (
                          <div className="row-actions">
                            <button aria-label={`Editar ${cuenta.datos.nombre}`} className="icon-button" onClick={() => setModoFormulario(cuenta)} type="button">
                              <Pencil aria-hidden="true" size={17} />
                            </button>
                            <button aria-label={`Archivar ${cuenta.datos.nombre}`} className="icon-button" onClick={() => setArchivarId(cuenta.id)} type="button">
                              <Archive aria-hidden="true" size={17} />
                            </button>
                          </div>
                        ) : null}
                        {archivarId === cuenta.id ? (
                          <div className="cancel-confirmation" role="region" aria-label={`Confirmar archivo de ${cuenta.datos.nombre}`}>
                            <p><strong>¿Archivar «{cuenta.datos.nombre}»?</strong></p>
                            <p>Liberará un cupo de tu plan. Sus movimientos previos permanecerán en el historial.</p>
                            <div>
                              <button className="button button-quiet" onClick={() => setArchivarId("")} type="button">Cancelar</button>
                              <button autoFocus className="button button-danger" disabled={archivando} onClick={() => void confirmarArchivo(cuenta.id)} type="button">
                                {archivando ? "Archivando…" : "Archivar cuenta"}
                              </button>
                            </div>
                          </div>
                        ) : null}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        ) : null}
      </section>
    </div>
  );
}
