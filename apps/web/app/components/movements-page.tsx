"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import {
  ArrowDownLeft,
  ArrowRight,
  ArrowUpRight,
  CircleAlert,
  CircleCheck,
  Clock3,
  Eye,
  FileClock,
  Pencil,
  Plus,
  Search,
  X,
} from "lucide-react";
import { MovementForm } from "@/app/components/movement-form";
import {
  anularTransaccion,
  cargarCatalogos,
  confirmarTransaccion,
  consultarDetalle,
  consultarHistorial,
  ErrorApi,
  formatearDinero,
  formatearFecha,
  hoyEnSantoDomingo,
  listarTransacciones,
  mensajeErrorApi,
  nombreMovimiento,
} from "@/app/lib/finanzas-api";
import type {
  CambioTransaccion,
  Categoria,
  Cuenta,
  EstadoMovimiento,
  Etiqueta,
  FiltrosTransaccion,
  PaginaTransacciones,
  Transaccion,
  TipoMovimiento,
} from "@/app/lib/finanzas-api";

const tamanoPagina = 25;

const nombresAccionHistorial: Record<string, string> = {
  crear: "Movimiento creado",
  editar: "Movimiento editado",
  confirmar: "Movimiento confirmado",
  anular: "Movimiento anulado",
  reasignar: "Categoría reasignada",
};

function nombreEstado(estado: EstadoMovimiento) {
  if (estado === "por_revisar") return "Por revisar";
  if (estado === "anulada") return "Anulado";
  return "Confirmado";
}

function EtiquetaEstado({ estado }: { estado: EstadoMovimiento }) {
  return <span className={`state-badge ${estado}`}><span aria-hidden="true" />{nombreEstado(estado)}</span>;
}

function MensajeApi({ mensaje, exito = false }: { mensaje: string; exito?: boolean }) {
  return <div className={`inline-notice${exito ? " notice-success" : " notice-error"}`} role={exito ? "status" : "alert"}>
    {exito ? <CircleCheck aria-hidden="true" size={18} /> : <CircleAlert aria-hidden="true" size={18} />}{mensaje}
  </div>;
}

export function MovementsPage({ abrirFormularioInicial = false }: { abrirFormularioInicial?: boolean }) {
  const router = useRouter();
  const [cuentas, setCuentas] = useState<Cuenta[]>([]);
  const [categorias, setCategorias] = useState<Categoria[]>([]);
  const [etiquetas, setEtiquetas] = useState<Etiqueta[]>([]);
  const [catalogosCargados, setCatalogosCargados] = useState(false);
  const [catalogoError, setCatalogoError] = useState("");
  const [pagina, setPagina] = useState<PaginaTransacciones | null>(null);
  const [paginaActual, setPaginaActual] = useState(1);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [tipo, setTipo] = useState<"" | TipoMovimiento>("");
  const [estado, setEstado] = useState<"" | EstadoMovimiento | "todos">("");
  const [cuentaId, setCuentaId] = useState("");
  const [categoriaFiltro, setCategoriaFiltro] = useState("");
  const [etiquetaFiltro, setEtiquetaFiltro] = useState("");
  const [filtros, setFiltros] = useState<FiltrosTransaccion>({ pagina: 1, tamano: tamanoPagina });
  const [modoFormulario, setModoFormulario] = useState<"nuevo" | Transaccion | null>(() => abrirFormularioInicial ? "nuevo" : null);
  const [detalleId, setDetalleId] = useState("");
  const [detalle, setDetalle] = useState<Transaccion | null>(null);
  const [historial, setHistorial] = useState<CambioTransaccion[]>([]);
  const [detalleCargando, setDetalleCargando] = useState(false);
  const [anularId, setAnularId] = useState("");
  const [motivo, setMotivo] = useState("");
  const [guardandoAnulacion, setGuardandoAnulacion] = useState(false);
  const [aviso, setAviso] = useState("");
  const [avisoExito, setAvisoExito] = useState(false);

  useEffect(() => {
    const control = new AbortController();
    cargarCatalogos(control.signal)
      .then(([cuentasApi, categoriasApi, etiquetasApi]) => {
        setCuentas(cuentasApi);
        setCategorias(categoriasApi);
        setEtiquetas(etiquetasApi);
      })
      .catch((fallo: unknown) => {
        if (fallo instanceof Error && fallo.name === "AbortError") return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/movimientos");
          return;
        }
        setCatalogoError(mensajeErrorApi(fallo, "No se pudieron cargar las cuentas y categorías."));
      })
      .finally(() => {
        if (!control.signal.aborted) setCatalogosCargados(true);
      });
    return () => control.abort();
  }, [router]);

  useEffect(() => {
    const control = new AbortController();
    listarTransacciones({ ...filtros, pagina: paginaActual, tamano: tamanoPagina }, control.signal)
      .then(setPagina)
      .catch((fallo: unknown) => {
        if (fallo instanceof Error && fallo.name === "AbortError") return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/movimientos");
          return;
        }
        setError(mensajeErrorApi(fallo, "No se pudo cargar la lista de movimientos."));
      })
      .finally(() => {
        if (!control.signal.aborted) setCargando(false);
      });
    return () => control.abort();
  }, [filtros, paginaActual, router]);

  const recargar = useCallback(async (incluirCatalogos = false) => {
    setCargando(true);
    try {
      const nuevaPagina = await listarTransacciones({ ...filtros, pagina: paginaActual, tamano: tamanoPagina });
      setPagina(nuevaPagina);
      setError("");
      if (incluirCatalogos) {
        const [cuentasApi, categoriasApi, etiquetasApi] = await cargarCatalogos();
        setCuentas(cuentasApi);
        setCategorias(categoriasApi);
        setEtiquetas(etiquetasApi);
        setCatalogoError("");
      }
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo actualizar la lista."));
    } finally {
      setCargando(false);
    }
  }, [filtros, paginaActual, router]);

  const cuentasActivas = useMemo(() => cuentas.filter((cuenta) => cuenta.estado === "activa"), [cuentas]);
  const totalPaginas = pagina ? Math.max(1, Math.ceil(pagina.total / pagina.tamano)) : 1;
  const hayFiltrosActivos = Boolean(
    filtros.buscar || filtros.desde || filtros.hasta || filtros.tipo
    || filtros.estado || filtros.cuentaId || filtros.categoriaId || filtros.etiquetaId,
  );

  function aplicarFiltros(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    setCargando(true);
    setError("");
    const nuevos: FiltrosTransaccion = { pagina: 1, tamano: tamanoPagina };
    if (busqueda.trim()) nuevos.buscar = busqueda.trim();
    if (desde) nuevos.desde = desde;
    if (hasta) nuevos.hasta = hasta;
    if (tipo) nuevos.tipo = tipo;
    if (estado) nuevos.estado = estado;
    if (cuentaId) nuevos.cuentaId = cuentaId;
    if (categoriaFiltro) nuevos.categoriaId = categoriaFiltro;
    if (etiquetaFiltro) nuevos.etiquetaId = etiquetaFiltro;
    setPaginaActual(1);
    setFiltros(nuevos);
    setAviso("");
  }

  function movimientoGuardado(transaccion: Transaccion) {
    setModoFormulario(null);
    setAvisoExito(true);
    setAviso(transaccion.duplicadoDeId
      ? "El movimiento se guardó. Se parece a otro del mismo monto; si es un duplicado, anúlalo."
      : "El movimiento se guardó y el saldo de la cuenta fue actualizado.");
    setCargando(true);
    setPaginaActual(1);
    setFiltros((actuales) => ({ ...actuales, pagina: 1 }));
  }

  async function abrirDetalle(id: string) {
    setDetalleId(id);
    setDetalle(null);
    setHistorial([]);
    setDetalleCargando(true);
    try {
      const [transaccion, cambios] = await Promise.all([consultarDetalle(id), consultarHistorial(id)]);
      setDetalle(transaccion);
      setHistorial(cambios);
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      setAviso(mensajeErrorApi(fallo, "No se pudo cargar el historial."));
      setAvisoExito(false);
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setDetalleId("");
        await recargar(true);
      }
    } finally {
      setDetalleCargando(false);
    }
  }

  async function confirmarPendiente(transaccion: Transaccion) {
    try {
      await confirmarTransaccion(transaccion.id);
      setAviso("El movimiento quedó confirmado y se incluyó en el saldo de la cuenta.");
      setAvisoExito(true);
      setAnularId("");
      await recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      setAviso(mensajeErrorApi(fallo, "No se pudo confirmar el movimiento."));
      setAvisoExito(false);
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        await recargar(true);
      }
    }
  }

  async function anular(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!anularId || !motivo.trim()) return;
    setGuardandoAnulacion(true);
    try {
      await anularTransaccion(anularId, motivo.trim());
      setAviso("El movimiento fue anulado. Se conserva en el historial y ya no afecta el saldo.");
      setAvisoExito(true);
      setAnularId("");
      setMotivo("");
      await recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      setAviso(mensajeErrorApi(fallo, "No se pudo anular el movimiento."));
      setAvisoExito(false);
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setAnularId("");
        setMotivo("");
        await recargar(true);
      }
    } finally {
      setGuardandoAnulacion(false);
    }
  }

  if (!catalogosCargados) {
    return <section aria-busy="true" className="dashboard-loading"><span aria-hidden="true" className="loading-mark" /><p>Cargando movimientos y cuentas…</p></section>;
  }

  return (
    <div className="movements-page">
      <header className="finance-page-heading movements-heading">
        <div><p className="eyebrow">INGRESOS Y GASTOS</p><h1>Tus movimientos.</h1><p className="page-lead">Registra y revisa cada movimiento de tus cuentas.</p></div>
        <button className="button button-primary" onClick={() => { setModoFormulario("nuevo"); setAviso(""); }} type="button"><Plus aria-hidden="true" size={18} />Nuevo movimiento</button>
      </header>

      {aviso ? <MensajeApi exito={avisoExito} mensaje={aviso} /> : null}
      {catalogoError ? <MensajeApi mensaje={catalogoError} /> : null}

      {modoFormulario ? (
        <MovementForm
          catalogoError={catalogoError}
          categorias={categorias}
          cuentas={cuentasActivas}
          etiquetas={etiquetas}
          key={modoFormulario === "nuevo" ? "nuevo" : modoFormulario.id}
          movimiento={modoFormulario === "nuevo" ? undefined : modoFormulario}
          onClose={() => setModoFormulario(null)}
          onRefresh={() => recargar(true)}
          onSaved={movimientoGuardado}
        />
      ) : null}

      {detalleId ? (
        <section aria-labelledby="history-title" className="history-panel">
          <div className="history-panel-head"><div><p className="eyebrow">TRAZABILIDAD</p><h2 id="history-title">Detalle e historial</h2></div><button aria-label="Cerrar detalle" className="icon-button" onClick={() => { setDetalleId(""); setDetalle(null); }} type="button"><X aria-hidden="true" size={19} /></button></div>
          {detalleCargando ? <p aria-live="polite">Cargando historial…</p> : detalle ? (
            <>
              <div className="history-summary"><strong>{nombreMovimiento(detalle)}</strong><span>{formatearFecha(detalle.fecha)} · {formatearDinero(detalle.monto, detalle.moneda)}</span><EtiquetaEstado estado={detalle.estado} /></div>
              {historial.length ? <ol className="history-list">{historial.map((cambio, indice) => <li key={`${cambio.fecha}-${cambio.accion}-${indice}`}><span aria-hidden="true" className="history-timeline-dot" /><div><strong>{nombresAccionHistorial[cambio.accion] ?? cambio.accion}</strong><time dateTime={cambio.fecha}>{new Intl.DateTimeFormat("es-DO", { dateStyle: "medium", timeStyle: "short", timeZone: "America/Santo_Domingo" }).format(new Date(cambio.fecha))}</time></div></li>)}</ol> : <p className="field-hint">No hay cambios registrados.</p>}
            </>
          ) : <p className="field-hint">El registro ya no está disponible.</p>}
        </section>
      ) : null}

      <form aria-label="Filtros de movimientos" className="filter-panel" onSubmit={aplicarFiltros}>
        <div className="filter-heading"><div><p className="eyebrow">BUSCAR Y FILTRAR</p><h2>Encuentra un movimiento</h2></div><button className="button button-secondary filter-submit" type="submit"><Search aria-hidden="true" size={17} />Aplicar filtros</button></div>
        <div className="filter-grid">
          <div className="form-field filter-search"><label htmlFor="buscar">Descripción o comercio</label><input autoComplete="off" className="text-input" id="buscar" onChange={(evento) => setBusqueda(evento.target.value)} placeholder="Ej. supermercado" value={busqueda} /></div>
          <div className="form-field"><label htmlFor="desde">Desde</label><input className="text-input" id="desde" max={hasta || hoyEnSantoDomingo()} onChange={(evento) => setDesde(evento.target.value)} type="date" value={desde} /></div>
          <div className="form-field"><label htmlFor="hasta">Hasta</label><input className="text-input" id="hasta" max={hoyEnSantoDomingo()} min={desde || undefined} onChange={(evento) => setHasta(evento.target.value)} type="date" value={hasta} /></div>
          <div className="form-field"><label htmlFor="tipo">Tipo</label><select className="text-input" id="tipo" onChange={(evento) => setTipo(evento.target.value as "" | TipoMovimiento)} value={tipo}><option value="">Ingresos y gastos</option><option value="ingreso">Ingresos</option><option value="gasto">Gastos</option></select></div>
          <div className="form-field"><label htmlFor="estado">Estado</label><select className="text-input" id="estado" onChange={(evento) => setEstado(evento.target.value as "" | EstadoMovimiento | "todos")} value={estado}><option value="">Activos (excluye anulados)</option><option value="confirmada">Confirmados</option><option value="por_revisar">Por revisar</option><option value="anulada">Anulados</option><option value="todos">Todos los estados</option></select></div>
          <div className="form-field"><label htmlFor="filtro-cuenta">Cuenta</label><select className="text-input" id="filtro-cuenta" onChange={(evento) => setCuentaId(evento.target.value)} value={cuentaId}><option value="">Todas las cuentas</option>{cuentas.map((cuenta) => <option key={cuenta.id} value={cuenta.id}>{cuenta.datos.nombre} · {cuenta.datos.moneda}</option>)}</select></div>
          <div className="form-field"><label htmlFor="filtro-categoria">Categoría</label><select className="text-input" id="filtro-categoria" onChange={(evento) => setCategoriaFiltro(evento.target.value)} value={categoriaFiltro}><option value="">Todas las categorías</option>{categorias.map((categoria) => <option key={categoria.id} value={categoria.id}>{categoria.nombre}</option>)}</select></div>
          <div className="form-field"><label htmlFor="filtro-etiqueta">Etiqueta</label><select className="text-input" id="filtro-etiqueta" onChange={(evento) => setEtiquetaFiltro(evento.target.value)} value={etiquetaFiltro}><option value="">Todas las etiquetas</option>{etiquetas.map((etiqueta) => <option key={etiqueta.id} value={etiqueta.id}>{etiqueta.nombre}</option>)}</select></div>
        </div>
      </form>

      <section aria-labelledby="list-title" className="list-section">
        <div className="list-heading"><div><p className="eyebrow">REGISTRO</p><h2 id="list-title">Todos tus movimientos</h2></div><span className="list-count">{pagina?.total ?? 0} {pagina?.total === 1 ? "resultado" : "resultados"}</span></div>

        {error ? <div className="page-error" role="alert"><CircleAlert aria-hidden="true" size={20} /><div><strong>No pudimos cargar los movimientos.</strong><p>{error}</p></div><button className="button button-secondary" onClick={() => void recargar()} type="button">Volver a intentar</button></div> : null}
        {cargando ? <div aria-busy="true" className="table-loading"><span className="loading-mark" aria-hidden="true" /><span>Actualizando la lista…</span></div> : null}
        {!cargando && !error && pagina?.elementos.length === 0 ? (
          <div className="empty-state list-empty"><span aria-hidden="true" className="empty-icon"><FileClock size={23} /></span><h3>{hayFiltrosActivos ? "No hay resultados para estos filtros" : "Aún no hay movimientos"}</h3><p>{hayFiltrosActivos ? "Prueba con otro período, cuenta o término de búsqueda." : "Registra un ingreso o un gasto para empezar a ver tu actividad."}</p><button className="button button-secondary" onClick={() => { if (!hayFiltrosActivos) { setModoFormulario("nuevo"); return; } setBusqueda(""); setDesde(""); setHasta(""); setTipo(""); setEstado(""); setCuentaId(""); setCategoriaFiltro(""); setEtiquetaFiltro(""); setCargando(true); setFiltros({ pagina: 1, tamano: tamanoPagina }); setPaginaActual(1); }} type="button">{hayFiltrosActivos ? "Limpiar filtros" : "Registrar movimiento"}</button></div>
        ) : null}

        {!cargando && !error && pagina?.elementos.length ? (
          <div className="table-scroll">
            <table className="movement-table full-movement-table">
              <caption className="visually-hidden">Movimientos, estado, cuenta e importe</caption>
              <thead><tr><th scope="col">Movimiento</th><th scope="col">Cuenta</th><th scope="col">Fecha</th><th scope="col">Estado</th><th scope="col">Importe</th><th scope="col"><span className="visually-hidden">Acciones</span></th></tr></thead>
              <tbody>{pagina.elementos.map((movimiento) => {
                const cuentaActiva = cuentasActivas.some((cuenta) => cuenta.id === movimiento.cuentaId);
                const puedeEditar = movimiento.estado !== "anulada" && cuentaActiva;
                const duplicado = movimiento.duplicadoDeId
                  ? pagina.elementos.find((elemento) => elemento.id === movimiento.duplicadoDeId)
                  : undefined;
                const subtitulo = movimiento.duplicadoDeId
                  ? `Posible duplicado${duplicado ? ` de ${nombreMovimiento(duplicado)}` : ""}`
                  : movimiento.categoriaId
                    ? categorias.find((categoria) => categoria.id === movimiento.categoriaId)?.nombre ?? "Categoría guardada"
                    : "Sin categoría";
                return (
                  <tr key={movimiento.id}>
                    <td><span aria-hidden="true" className={`movement-mark ${movimiento.tipo}`}>{movimiento.tipo === "ingreso" ? <ArrowDownLeft size={17} /> : <ArrowUpRight size={17} />}</span><span><strong>{nombreMovimiento(movimiento)}</strong><small>{subtitulo}</small></span></td>
                    <td>{movimiento.cuenta}<small>{movimiento.moneda}</small></td>
                    <td>{formatearFecha(movimiento.fecha)}</td>
                    <td><EtiquetaEstado estado={movimiento.estado} /></td>
                    <td className={`amount-cell ${movimiento.tipo}`}>{movimiento.tipo === "ingreso" ? "+" : "−"}{formatearDinero(movimiento.monto, movimiento.moneda)}</td>
                    <td><div className="row-actions">
                      {movimiento.estado === "por_revisar" ? <button aria-label={`Confirmar ${nombreMovimiento(movimiento)}`} className="action-button confirm-action" onClick={() => void confirmarPendiente(movimiento)} type="button"><CircleCheck aria-hidden="true" size={16} /><span>Confirmar</span></button> : null}
                      {puedeEditar ? <button aria-label={`Editar ${nombreMovimiento(movimiento)}`} className="icon-button" onClick={() => setModoFormulario(movimiento)} type="button"><Pencil aria-hidden="true" size={17} /></button> : null}
                      {movimiento.estado !== "anulada" ? <button aria-label={`Anular ${nombreMovimiento(movimiento)}`} className="icon-button" onClick={() => { setAnularId(movimiento.id); setMotivo(""); }} type="button"><X aria-hidden="true" size={17} /></button> : null}
                      <button aria-label={`Ver historial de ${nombreMovimiento(movimiento)}`} className="icon-button" onClick={() => void abrirDetalle(movimiento.id)} type="button"><Eye aria-hidden="true" size={17} /></button>
                    </div>
                    {anularId === movimiento.id ? <form className="cancel-confirmation" onSubmit={anular}><p><strong>¿Está seguro que desea eliminar el registro?</strong></p><p>El movimiento quedará anulado, no afectará el saldo y se conservará en el historial.</p><label htmlFor={`motivo-${movimiento.id}`}>Motivo de anulación</label><textarea autoFocus id={`motivo-${movimiento.id}`} maxLength={500} onChange={(evento) => setMotivo(evento.target.value)} required rows={2} value={motivo} /><div><button className="button button-quiet" onClick={() => setAnularId("")} type="button">Cancelar</button><button className="button button-danger" disabled={!motivo.trim() || guardandoAnulacion} type="submit">{guardandoAnulacion ? "Anulando…" : "Anular movimiento"}</button></div></form> : null}
                    </td>
                  </tr>
                );
              })}</tbody>
            </table>
          </div>
        ) : null}

        {pagina && pagina.total > tamanoPagina ? <nav aria-label="Paginación de movimientos" className="pagination"><span>Mostrando {((paginaActual - 1) * pagina.tamano) + 1}–{Math.min(paginaActual * pagina.tamano, pagina.total)} de {pagina.total}</span><div><button aria-label="Página anterior" className="button button-secondary" disabled={paginaActual <= 1 || cargando} onClick={() => { setCargando(true); setError(""); setPaginaActual((actual) => Math.max(1, actual - 1)); }} type="button">Anterior</button><span aria-live="polite">Página {paginaActual} de {totalPaginas}</span><button aria-label="Página siguiente" className="button button-secondary" disabled={paginaActual >= totalPaginas || cargando} onClick={() => { setCargando(true); setError(""); setPaginaActual((actual) => Math.min(totalPaginas, actual + 1)); }} type="button">Siguiente <ArrowRight aria-hidden="true" size={15} /></button></div></nav> : null}
      </section>
      <p className="privacy-note"><Clock3 aria-hidden="true" size={15} />Los movimientos confirmados actualizan el saldo. Los registros anulados permanecen en el historial.</p>
    </div>
  );
}
