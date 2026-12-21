"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { CircleAlert, CircleCheck, FileClock, Info, Plus, Search } from "lucide-react";
import { PestanasMovimientos } from "@/app/components/finance-shell";
import { Field } from "@/app/components/form-controls";
import { MovementForm } from "@/app/components/movement-form";
import {
  anularTransaccion, cargarCatalogos, confirmarTransaccion, consultarDetalle, consultarHistorial,
  ErrorApi, formatearDinero, formatearFecha, hoyEnSantoDomingo, listarTransacciones, mensajeErrorApi,
  negarDinero, nombreMovimiento, sumarDinero,
} from "@/app/lib/finanzas-api";
import type { CambioTransaccion, EstadoMovimiento, FiltrosTransaccion, PaginaTransacciones, Transaccion } from "@/app/lib/finanzas-api";
import "@/app/movimientos.css";

const tamano = 25;
const zona = "America/Santo_Domingo";
const fechaDia = new Intl.DateTimeFormat("es-DO", { weekday: "long", day: "numeric", month: "long", timeZone: zona });
const fechaHistorial = new Intl.DateTimeFormat("es-DO", { dateStyle: "medium", timeStyle: "short", timeZone: zona });
const nombresEstado = { confirmada: "Confirmada", por_revisar: "Por revisar", anulada: "Anulada" };
const nombresAccion: Record<string, string> = {
  crear: "Movimiento creado", editar: "Movimiento editado", confirmar: "Movimiento confirmado",
  anular: "Movimiento anulado", reasignar: "Categoría reasignada",
};

type Filtros = Omit<FiltrosTransaccion, "pagina" | "tamano">;
type Catalogos = Awaited<ReturnType<typeof cargarCatalogos>>;
type Aviso = { mensaje: string; exito?: boolean };
type Solicitud = { filtros: Filtros; pagina: number; ampliar?: boolean };

function EtiquetaEstado({ estado }: { estado: EstadoMovimiento }) {
  return <span className={`state-badge ${estado}`}>{nombresEstado[estado]}</span>;
}

function MensajeApi({ mensaje, exito }: Aviso) {
  return <div className={`inline-notice ${exito ? "notice-success" : "notice-error"}`} role={exito ? "status" : "alert"}>
    {exito ? <CircleCheck aria-hidden="true" size={18} /> : <CircleAlert aria-hidden="true" size={18} />}{mensaje}
  </div>;
}

const montoMovimiento = ({ tipo, monto, moneda }: Transaccion) =>
  `${tipo === "ingreso" ? "+" : "−"}${formatearDinero(monto, moneda)}`;
const origen = (movimiento: Transaccion) => movimiento.origen === "manual" ? "Manual" : movimiento.origen;
const tituloDia = (fecha: string) => fechaDia.format(new Date(`${fecha}T12:00:00-04:00`)).replace(",", "");
const tieneFiltros = (filtros: Filtros) => Object.values(filtros).some(Boolean);

function nombreCategoria(id: string | null, categorias: Catalogos[1]) {
  if (!id) return "Sin categoría";
  const categoria = categorias.find((elemento) => elemento.id === id);
  if (!categoria) return "Categoría guardada";
  const padre = categorias.find((elemento) => elemento.id === categoria.categoriaPadreId);
  return padre ? `${padre.nombre} / ${categoria.nombre}` : categoria.nombre;
}

function FiltrosMovimientos({ filtros, catalogos, aplicar }: { filtros: Filtros; catalogos: Catalogos; aplicar: (filtros: Filtros) => void }) {
  const [busqueda, setBusqueda] = useState(filtros.buscar ?? "");
  const [cuentas, categorias, etiquetas] = catalogos;
  const hoy = hoyEnSantoDomingo();

  function cambiar<K extends keyof Filtros>(clave: K, valor: Filtros[K]) {
    aplicar({ ...filtros, [clave]: valor || undefined });
  }

  function limpiar() {
    setBusqueda("");
    aplicar({});
  }

  return (
    <form aria-label="Filtros de movimientos" className="mov-filtros" onSubmit={(evento) => {
      evento.preventDefault();
      cambiar("buscar", busqueda.trim());
    }}>
      <label className="mov-buscar">
        <Search aria-hidden="true" size={16} />
        <input aria-label="Descripción o comercio" autoComplete="off" maxLength={255} placeholder="Buscar" type="search" value={busqueda} onChange={(evento) => setBusqueda(evento.target.value)} />
      </label>
      <select aria-label="Cuenta" className="text-input" value={filtros.cuentaId ?? ""} onChange={(evento) => cambiar("cuentaId", evento.target.value)}>
        <option value="">Cuenta: todas</option>{cuentas.map(({ id, datos }) => <option key={id} value={id}>{datos.nombre} · {datos.moneda}</option>)}
      </select>
      <select aria-label="Categoría" className="text-input" value={filtros.categoriaId ?? ""} onChange={(evento) => cambiar("categoriaId", evento.target.value)}>
        <option value="">Categoría: todas</option>{categorias.map(({ id, nombre }) => <option key={id} value={id}>{nombre}</option>)}
      </select>
      <select aria-label="Estado" className="text-input" value={filtros.estado ?? ""} onChange={(evento) => cambiar("estado", evento.target.value as Filtros["estado"])}>
        <option value="">Estado: activos</option><option value="confirmada">Confirmadas</option><option value="por_revisar">Por revisar</option><option value="anulada">Anuladas</option><option value="todos">Todos los estados</option>
      </select>
      <details className="mov-filtros-extra">
        <summary>Más filtros</summary>
        <div className="mov-filtros-campos">
          <Field id="filtro-desde" label="Desde"><input className="text-input" id="filtro-desde" max={filtros.hasta || hoy} type="date" value={filtros.desde ?? ""} onChange={(evento) => {
            if (evento.target.validity.valid) cambiar("desde", evento.target.value);
          }} /></Field>
          <Field id="filtro-hasta" label="Hasta"><input className="text-input" id="filtro-hasta" max={hoy} min={filtros.desde} type="date" value={filtros.hasta ?? ""} onChange={(evento) => {
            if (evento.target.validity.valid) cambiar("hasta", evento.target.value);
          }} /></Field>
          <Field id="filtro-tipo" label="Tipo"><select className="text-input" id="filtro-tipo" value={filtros.tipo ?? ""} onChange={(evento) => cambiar("tipo", evento.target.value as Filtros["tipo"])}>
            <option value="">Ingresos y gastos</option><option value="ingreso">Ingresos</option><option value="gasto">Gastos</option>
          </select></Field>
          <Field id="filtro-etiqueta" label="Etiqueta"><select className="text-input" id="filtro-etiqueta" value={filtros.etiquetaId ?? ""} onChange={(evento) => cambiar("etiquetaId", evento.target.value)}>
            <option value="">Todas las etiquetas</option>{etiquetas.map(({ id, nombre }) => <option key={id} value={id}>{nombre}</option>)}
          </select></Field>
        </div>
      </details>
      {tieneFiltros(filtros) && <button className="mov-enlace" type="button" onClick={limpiar}>Limpiar</button>}
      <button hidden type="submit">Buscar</button>
    </form>
  );
}

function duplicado(movimiento: Transaccion, elementos: Transaccion[]) {
  const original = elementos.find(({ id }) => id === movimiento.duplicadoDeId);
  return `Posible duplicado${original ? ` de ${nombreMovimiento(original)}` : ""}`;
}

function netoDia(movimientos: Transaccion[], completo: boolean) {
  const { moneda } = movimientos[0];
  if (!completo || movimientos.some((movimiento) => movimiento.moneda !== moneda)) return "";
  const neto = movimientos.reduce((total, movimiento) => movimiento.estado === "anulada" ? total :
    sumarDinero(total, movimiento.tipo === "ingreso" ? movimiento.monto : negarDinero(movimiento.monto)), "0");
  return neto.startsWith("-") ? `−${formatearDinero(negarDinero(neto), moneda)}` :
    `${/[1-9]/.test(neto) ? "+" : ""}${formatearDinero(neto, moneda)}`;
}

function TablaMovimientos({ pagina, categorias, seleccionado, seleccionar }: {
  pagina: PaginaTransacciones; categorias: Catalogos[1]; seleccionado?: string; seleccionar: (id: string) => void;
}) {
  const hoy = hoyEnSantoDomingo();
  const dias = new Map<string, Transaccion[]>();
  for (const movimiento of pagina.elementos) {
    const dia = dias.get(movimiento.fecha) ?? [];
    dia.push(movimiento);
    dias.set(movimiento.fecha, dia);
  }
  const ultimo = pagina.elementos.at(-1)?.fecha;
  return (
    <div aria-label="Tabla de movimientos" className="mov-tabla-scroll" role="region" tabIndex={0}>
      <table className="mov-tabla">
        <caption className="visually-hidden">Movimientos, estado, cuenta e importe</caption>
        <thead><tr>{["Descripción", "Categoría", "Cuenta", "Estado", "Monto"].map((titulo) => <th key={titulo} scope="col">{titulo}</th>)}</tr></thead>
        {[...dias].map(([fecha, movimientos]) => (
          <tbody key={fecha}>
            <tr className="mov-dia"><th colSpan={5} scope="rowgroup"><div>
              <span>{fecha === hoy ? "Hoy · " : ""}{tituloDia(fecha)}</span>
              <span>{netoDia(movimientos, fecha !== ultimo || pagina.pagina * pagina.tamano >= pagina.total)}</span>
            </div></th></tr>
            {movimientos.map((movimiento) => (
              <tr className={movimiento.id === seleccionado ? "mov-activo" : undefined} key={movimiento.id}>
                <td><button aria-pressed={movimiento.id === seleccionado} onClick={() => seleccionar(movimiento.id)} type="button">{nombreMovimiento(movimiento)}</button>
                  <small>{movimiento.duplicadoDeId ? duplicado(movimiento, pagina.elementos) : origen(movimiento)}</small></td>
                <td>{nombreCategoria(movimiento.categoriaId, categorias)}</td>
                <td className="mov-cuenta">{movimiento.cuenta}</td>
                <td><EtiquetaEstado estado={movimiento.estado} /></td>
                <td className={`mov-monto ${movimiento.tipo}`}>{montoMovimiento(movimiento)}</td>
              </tr>
            ))}
          </tbody>
        ))}
      </table>
    </div>
  );
}

function Anulacion({ anular, cerrar, guardando }: { anular: (motivo: string) => void; cerrar: () => void; guardando: boolean }) {
  const [motivo, setMotivo] = useState("");
  return (
    <form className="mov-anulacion" onSubmit={(evento) => { evento.preventDefault(); if (motivo.trim()) anular(motivo.trim()); }}>
      <p><strong>¿Está seguro que desea eliminar el registro?</strong></p>
      <p>El movimiento quedará anulado, no afectará el saldo y se conservará en el historial.</p>
      <Field id="motivo-anulacion" label="Motivo de anulación">
        <textarea autoFocus className="text-input" id="motivo-anulacion" maxLength={500} onChange={(evento) => setMotivo(evento.target.value)} required rows={2} value={motivo} />
      </Field>
      <div className="mov-anulacion-acciones">
        <button className="button button-secondary" type="button" disabled={guardando} onClick={cerrar}>Cancelar</button>
        <button className="button button-danger" disabled={!motivo.trim() || guardando} type="submit">{guardando ? "Anulando…" : "Anular movimiento"}</button>
      </div>
    </form>
  );
}

function DetalleMovimiento({ movimiento, catalogos, historial, elementos, ocupado, editar, cambiarEstado }: {
  movimiento: Transaccion; catalogos: Catalogos; historial?: CambioTransaccion[] | null; elementos: Transaccion[];
  ocupado: boolean; editar: (boton: HTMLButtonElement) => void; cambiarEstado: (motivo?: string) => Promise<boolean>;
}) {
  const [anulando, setAnulando] = useState(false);
  const botonAnular = useRef<HTMLButtonElement>(null);
  const [cuentas, categorias, etiquetas] = catalogos;
  const nombresEtiquetas = movimiento.etiquetaIds.flatMap((id) => {
    const etiqueta = etiquetas.find((elemento) => elemento.id === id);
    return etiqueta ? [`#${etiqueta.nombre}`] : [];
  });
  const cuentaActiva = cuentas.some((cuenta) => cuenta.id === movimiento.cuentaId && cuenta.estado === "activa");
  return (
    <>
      <div className="mov-detalle-barra">
        <EtiquetaEstado estado={movimiento.estado} />
        {movimiento.estado !== "anulada" && cuentaActiva && <button className="mov-enlace" disabled={ocupado} type="button" onClick={(evento) => editar(evento.currentTarget)}>Editar</button>}
      </div>
      <h2>{nombreMovimiento(movimiento)}</h2>
      <p className={`panel-amount mov-monto ${movimiento.tipo}`}>{montoMovimiento(movimiento)}</p>
      <time dateTime={movimiento.fecha}>{formatearFecha(movimiento.fecha)}</time>
      <dl className="mov-detalle-datos">
        <div><dt>Cuenta</dt><dd>{movimiento.cuenta}</dd></div>
        <div><dt>Categoría</dt><dd>{nombreCategoria(movimiento.categoriaId, categorias)}</dd></div>
        {movimiento.origen && <div><dt>Origen</dt><dd>{origen(movimiento)}</dd></div>}
        {nombresEtiquetas.length > 0 && <div><dt>Etiquetas</dt><dd>{nombresEtiquetas.join(" ")}</dd></div>}
        {movimiento.partes.length > 0 && <div><dt>Partes</dt><dd><ul>{movimiento.partes.map((parte, indice) => (
          <li key={`${parte.categoriaId}-${indice}`}>{nombreCategoria(parte.categoriaId, categorias)} · {formatearDinero(parte.monto, movimiento.moneda)}</li>
        ))}</ul></dd></div>}
        {movimiento.motivoAnulacion && <div><dt>Motivo de anulación</dt><dd>{movimiento.motivoAnulacion}</dd></div>}
      </dl>
      {movimiento.duplicadoDeId && <p className="sand-note"><CircleAlert aria-hidden="true" size={16} />{duplicado(movimiento, elementos)}</p>}
      <h3 className="panel-label">Historial de cambios</h3>
      {historial === undefined ? <p className="panel-lead" aria-live="polite">Cargando historial…</p> :
        historial === null ? <p className="panel-lead">El historial no está disponible.</p> :
        historial.length ? <ol className="mov-historial">{historial.map((cambio, indice) => (
          <li key={`${cambio.fecha}-${cambio.accion}-${indice}`}>
            <strong>{nombresAccion[cambio.accion] ?? cambio.accion}</strong>
            <time dateTime={cambio.fecha}>{fechaHistorial.format(new Date(cambio.fecha))}</time>
          </li>
        ))}</ol> : <p className="panel-lead">No hay cambios registrados.</p>}
      <div className="mov-detalle-acciones">
        {movimiento.estado === "por_revisar" && <button className="button button-primary" disabled={ocupado || anulando} onClick={() => void cambiarEstado()} type="button">Confirmar movimiento</button>}
        {movimiento.estado !== "anulada" && <>
          <button className="button button-secondary" disabled={ocupado} hidden={anulando} onClick={() => setAnulando(true)} ref={botonAnular} type="button">Anular</button>
          {anulando && <Anulacion guardando={ocupado} cerrar={() => {
            setAnulando(false);
            requestAnimationFrame(() => botonAnular.current?.focus());
          }} anular={(motivo) => { void cambiarEstado(motivo).then((anulado) => { if (anulado) setAnulando(false); }); }} />}
        </>}
      </div>
      <p className="sand-note"><Info aria-hidden="true" size={16} />Los movimientos no se borran: al anularlo queda en el historial y deja de contar.</p>
    </>
  );
}

export function MovementsPage({ abrirFormularioInicial = false, filtrosIniciales = {} }: {
  abrirFormularioInicial?: boolean; filtrosIniciales?: Filtros;
}) {
  const router = useRouter();
  const [catalogos, setCatalogos] = useState<Catalogos>([[], [], []]);
  const [catalogosListos, setCatalogosListos] = useState(false);
  const [catalogoError, setCatalogoError] = useState("");
  const [revisionCatalogos, setRevisionCatalogos] = useState(0);
  const [solicitud, setSolicitud] = useState<Solicitud>({ filtros: filtrosIniciales, pagina: 1 });
  const [pagina, setPagina] = useState<PaginaTransacciones>();
  const [error, setError] = useState("");
  const [cargando, setCargando] = useState(true);
  const [modoFormulario, setModoFormulario] = useState<"nuevo" | Transaccion | null>(abrirFormularioInicial ? "nuevo" : null);
  const [seleccionado, setSeleccionado] = useState("");
  const [detalle, setDetalle] = useState<{ id: string; revision: number; movimiento?: Transaccion; historial: CambioTransaccion[] | null }>();
  const [revisionDetalle, setRevisionDetalle] = useState(0);
  const [aviso, setAviso] = useState<Aviso>();
  const [ocupado, setOcupado] = useState(false);
  const panelDetalle = useRef<HTMLElement>(null);
  const botonNuevo = useRef<HTMLButtonElement>(null);
  const elementos = pagina?.elementos ?? [];
  const fila = elementos.find(({ id }) => id === seleccionado) ?? elementos[0];
  const id = fila?.id;
  const detalleActual = detalle?.id === id && detalle?.revision === revisionDetalle ? detalle : undefined;
  const movimiento = detalleActual?.movimiento ?? fila;

  const sesionVencida = useCallback((fallo: unknown) => {
    if (!(fallo instanceof ErrorApi) || fallo.status !== 401) return false;
    router.replace("/iniciar-sesion?retorno=/movimientos");
    return true;
  }, [router]);

  useEffect(() => {
    const control = new AbortController();
    cargarCatalogos(control.signal).then((datos) => {
      if (control.signal.aborted) return;
      setCatalogos(datos);
      setCatalogoError("");
    }).catch((fallo: unknown) => {
      if (!control.signal.aborted && !sesionVencida(fallo)) {
        setCatalogoError(mensajeErrorApi(fallo, "No se pudieron cargar las cuentas y categorías."));
      }
    }).finally(() => { if (!control.signal.aborted) setCatalogosListos(true); });
    return () => control.abort();
  }, [revisionCatalogos, sesionVencida]);

  useEffect(() => {
    const control = new AbortController();
    async function listar() {
      const consultar = (pagina: number) => listarTransacciones({ ...solicitud.filtros, pagina, tamano }, control.signal);
      if (solicitud.ampliar) return consultar(solicitud.pagina);

      const primera = await consultar(1);
      const ultima = Math.min(solicitud.pagina, Math.ceil(primera.total / primera.tamano));
      const restantes = await Promise.all(Array.from({ length: Math.max(0, ultima - 1) }, (_, indice) => consultar(indice + 2)));
      return { ...(restantes.at(-1) ?? primera), elementos: [primera, ...restantes].flatMap((resultado) => resultado.elementos) };
    }
    listar().then((resultado) => {
      if (control.signal.aborted) return;
      setPagina((anterior) => {
        if (!solicitud.ampliar || !anterior) return resultado;
        const ids = new Set(anterior.elementos.map((elemento) => elemento.id));
        return { ...resultado, elementos: [...anterior.elementos, ...resultado.elementos.filter((elemento) => !ids.has(elemento.id))] };
      });
    }).catch((fallo: unknown) => {
      if (!control.signal.aborted && !sesionVencida(fallo)) setError(mensajeErrorApi(fallo, "No se pudo cargar la lista de movimientos."));
    }).finally(() => { if (!control.signal.aborted) setCargando(false); });
    return () => control.abort();
  }, [solicitud, sesionVencida]);

  useEffect(() => {
    if (!id) return;
    const control = new AbortController();
    Promise.all([consultarDetalle(id, control.signal), consultarHistorial(id, control.signal)])
      .then(([movimiento, historial]) => {
        if (!control.signal.aborted) setDetalle({ id, revision: revisionDetalle, movimiento, historial });
      }).catch((fallo: unknown) => {
        if (!control.signal.aborted && !sesionVencida(fallo)) {
          setDetalle({ id, revision: revisionDetalle, historial: null });
          setAviso({ mensaje: mensajeErrorApi(fallo, "No se pudo cargar el historial.") });
          if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
            setRevisionCatalogos((revision) => revision + 1);
            setError("");
            setCargando(true);
            setSolicitud((actual) => ({ filtros: actual.filtros, pagina: actual.pagina }));
          }
        }
      });
    return () => control.abort();
  }, [id, revisionDetalle, sesionVencida]);

  function pedir(nueva: Solicitud) {
    setError("");
    setCargando(true);
    setSolicitud(nueva);
  }

  function recargar(incluirCatalogos = false) {
    setError("");
    setCargando(true);
    setSolicitud((actual) => ({ filtros: actual.filtros, pagina: actual.pagina }));
    setRevisionDetalle((revision) => revision + 1);
    if (incluirCatalogos) setRevisionCatalogos((revision) => revision + 1);
  }

  function aplicar(filtros: Filtros) {
    setSeleccionado("");
    setPagina(undefined);
    setAviso(undefined);
    pedir({ filtros, pagina: 1 });
  }

  function abrir(modo: "nuevo" | Transaccion, boton: HTMLButtonElement) {
    boton.focus();
    setAviso(undefined);
    setModoFormulario(modo);
  }

  function movimientoGuardado(transaccion: Transaccion) {
    setModoFormulario(null);
    setSeleccionado(transaccion.id);
    setAviso({ exito: true, mensaje: transaccion.duplicadoDeId
      ? "El movimiento se guardó. Se parece a otro del mismo monto; si es un duplicado, anúlalo."
      : "El movimiento se guardó y el saldo de la cuenta fue actualizado." });
    recargar();
  }

  async function cambiarEstado(movimiento: Transaccion, motivo?: string) {
    setOcupado(true);
    try {
      if (motivo) await anularTransaccion(movimiento.id, motivo);
      else await confirmarTransaccion(movimiento.id);
      setAviso({ exito: true, mensaje: motivo
        ? "El movimiento fue anulado. Se conserva en el historial y ya no afecta el saldo."
        : "El movimiento quedó confirmado y se incluyó en el saldo de la cuenta." });
      recargar();
      return true;
    } catch (fallo) {
      if (!sesionVencida(fallo)) {
        setAviso({ mensaje: mensajeErrorApi(fallo, motivo ? "No se pudo anular el movimiento." : "No se pudo confirmar el movimiento.") });
        if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) recargar(true);
      }
      return false;
    } finally {
      setOcupado(false);
    }
  }

  return (
    <div className="mov-page">
      <header className="finance-page-heading">
        <div><h1>Movimientos</h1><p className="page-lead">Todo lo que entra y sale de tus cuentas.</p></div>
        <div className="finance-actions"><button className="button button-primary" onClick={(evento) => abrir("nuevo", evento.currentTarget)} ref={botonNuevo} type="button"><Plus aria-hidden="true" size={16} />Nueva transacción</button></div>
      </header>
      <PestanasMovimientos activa="movimientos" />
      {aviso && <MensajeApi {...aviso} />}
      {catalogoError && <MensajeApi mensaje={catalogoError} />}
      <div className={`mov-columnas${movimiento ? " con-detalle" : ""}`}>
        <div>
          <FiltrosMovimientos aplicar={aplicar} catalogos={catalogos} filtros={solicitud.filtros} />
          <section aria-label="Lista de movimientos" className="panel mov-lista" aria-busy={cargando}>
            {error && <div className="page-error" role="alert"><CircleAlert aria-hidden="true" size={20} /><div><strong>No pudimos cargar los movimientos.</strong><p>{error}</p></div><button className="button button-secondary" onClick={() => pedir({ ...solicitud })} type="button">Volver a intentar</button></div>}
            {cargando && <div className="table-loading"><span className="loading-mark" aria-hidden="true" /><span>Actualizando la lista…</span></div>}
            {!cargando && !error && !elementos.length && <div className="empty-state">
              <span aria-hidden="true" className="empty-icon"><FileClock size={23} /></span>
              <h2>{tieneFiltros(solicitud.filtros) ? "No hay resultados para estos filtros" : "Aún no hay movimientos"}</h2>
              <p>{tieneFiltros(solicitud.filtros) ? "Prueba con otro período, cuenta o término de búsqueda." : "Registra un ingreso o un gasto para empezar a ver tu actividad."}</p>
              {!tieneFiltros(solicitud.filtros) && <button className="button button-secondary" onClick={(evento) => abrir("nuevo", evento.currentTarget)} type="button">Registrar movimiento</button>}
            </div>}
            {pagina && elementos.length > 0 && <>
              <TablaMovimientos pagina={pagina} categorias={catalogos[1]} seleccionado={id} seleccionar={(nuevoId) => {
                setSeleccionado(nuevoId);
                if (window.matchMedia("(max-width: 850px)").matches) panelDetalle.current?.focus();
              }} />
              <div className="mov-lista-pie"><span aria-live="polite">Mostrando {elementos.length} de {pagina.total} movimientos</span>
                {pagina.pagina * pagina.tamano < pagina.total && !error && <button className="mov-enlace" disabled={cargando} onClick={() => pedir({ filtros: solicitud.filtros, pagina: pagina.pagina + 1, ampliar: true })} type="button">Cargar más</button>}
              </div>
            </>}
          </section>
        </div>
        {movimiento && <section aria-label="Detalle del movimiento" className="panel mov-detalle" ref={panelDetalle} tabIndex={-1}>
          <DetalleMovimiento key={movimiento.id} movimiento={movimiento} catalogos={catalogos} historial={detalleActual?.historial} elementos={elementos}
            ocupado={ocupado || cargando} editar={(boton) => abrir(movimiento, boton)} cambiarEstado={(motivo) => cambiarEstado(movimiento, motivo)} />
        </section>}
      </div>
      {modoFormulario && catalogosListos && <MovementForm
        catalogoError={catalogoError} categorias={catalogos[1]} cuentas={catalogos[0]} etiquetas={catalogos[2]}
        volverA={botonNuevo} movimiento={modoFormulario === "nuevo" ? undefined : modoFormulario}
        onClose={() => setModoFormulario(null)} onRefresh={() => recargar(true)} onSaved={movimientoGuardado}
      />}
    </div>
  );
}
