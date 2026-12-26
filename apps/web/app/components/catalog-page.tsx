"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Archive, CircleAlert, Info, Pencil, Plus, X } from "lucide-react";
import {
  archivarEtiqueta,
  crearCategoria,
  crearEtiqueta,
  desactivarCategoria,
  editarCategoria,
  editarEtiqueta,
  ErrorApi,
  formatearDinero,
  hoyEnSantoDomingo,
  listarCategorias,
  listarConfirmadas,
  sumarDinero,
  listarEtiquetas,
  mensajeErrorApi,
} from "@/app/lib/finanzas-api";
import type { Categoria, Etiqueta, Moneda, TipoMovimiento, Transaccion } from "@/app/lib/finanzas-api";

import { PestanasMovimientos } from "@/app/components/finance-shell";
import { Field, FormMessage } from "@/app/components/form-controls";
import "@/app/catalogo.css";

function descendientesDe(id: string, categorias: Categoria[]): Set<string> {
  const resultado = new Set<string>([id]);
  let agrego = true;
  while (agrego) {
    agrego = false;
    for (const categoria of categorias) {
      if (categoria.categoriaPadreId && resultado.has(categoria.categoriaPadreId) && !resultado.has(categoria.id)) {
        resultado.add(categoria.id);
        agrego = true;
      }
    }
  }
  return resultado;
}

function FormularioCategoria({
  categoria,
  categorias,
  onSaved,
  onRefresh,
}: {
  categoria?: Categoria;
  categorias: Categoria[];
  onSaved: () => void;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const [nombre, setNombre] = useState(categoria?.nombre ?? "");
  const [tipo, setTipo] = useState<TipoMovimiento>(categoria?.tipo ?? "gasto");
  const [padreId, setPadreId] = useState(categoria?.categoriaPadreId ?? "");
  const [error, setError] = useState("");
  const [enviando, setEnviando] = useState(false);

  const excluidos = useMemo(
    () => categoria ? descendientesDe(categoria.id, categorias) : new Set<string>(),
    [categoria, categorias],
  );
  const posiblesPadres = useMemo(
    () => categorias.filter((c) => c.activa && c.tipo === tipo && !excluidos.has(c.id)),
    [categorias, excluidos, tipo],
  );

  async function guardar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dialogo = evento.currentTarget.closest("dialog");
    setError("");
    const limpio = nombre.trim();
    if (!limpio || limpio.length > 80) {
      return setError("Indica un nombre de 1 a 80 caracteres.");
    }
    const payload = { nombre: limpio, tipo, categoriaPadreId: padreId || null };
    setEnviando(true);
    try {
      if (categoria) {
        await editarCategoria(categoria.id, payload);
      } else {
        await crearCategoria(payload);
      }
      dialogo?.close();
      onSaved();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar la categoría."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <FormMessage tone="error">{error}</FormMessage> : null}
        <div className="movement-form-grid">
          <div className="form-field">
            <label htmlFor="cat-nombre">Nombre <span aria-hidden="true">*</span></label>
            <input autoComplete="off" className="text-input" id="cat-nombre" maxLength={80} onChange={(e) => setNombre(e.target.value)} placeholder="Ej. Salidas" required value={nombre} />
          </div>
          <div className="form-field">
            <label htmlFor="cat-tipo">Tipo <span aria-hidden="true">*</span></label>
            <select
              className="text-input"
              id="cat-tipo"
              onChange={(e) => {
                const nuevoTipo = e.target.value as TipoMovimiento;
                setTipo(nuevoTipo);
                if (padreId && categorias.find((c) => c.id === padreId)?.tipo !== nuevoTipo) setPadreId("");
              }}
              value={tipo}
            >
              <option value="gasto">Gasto</option>
              <option value="ingreso">Ingreso</option>
            </select>
          </div>
          <Field id="cat-padre" label="Categoría padre">
            <select className="text-input" id="cat-padre" onChange={(e) => setPadreId(e.target.value)} value={padreId}>
              <option value="">Ninguna (raíz)</option>
              {posiblesPadres.map((opcion) => (
                <option key={opcion.id} value={opcion.id}>{opcion.nombre}</option>
              ))}
            </select>
          </Field>
        </div>
        <div className="movement-form-actions">
          <p><span aria-hidden="true">*</span> Campos necesarios</p>
          <div>
            <button className="button button-secondary" onClick={(e) => e.currentTarget.closest("dialog")?.close()} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : "Guardar categoría"}
            </button>
          </div>
        </div>
      </form>
  );
}

function FormularioEtiqueta({
  etiqueta,
  onSaved,
  onRefresh,
}: {
  etiqueta?: Etiqueta;
  onSaved: () => void;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const [nombre, setNombre] = useState(etiqueta?.nombre ?? "");
  const [error, setError] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function guardar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dialogo = evento.currentTarget.closest("dialog");
    setError("");
    const limpio = nombre.trim();
    if (!limpio || limpio.length > 80) {
      return setError("Indica un nombre de 1 a 80 caracteres.");
    }
    setEnviando(true);
    try {
      if (etiqueta) {
        await editarEtiqueta(etiqueta.id, limpio);
      } else {
        await crearEtiqueta(limpio);
      }
      dialogo?.close();
      onSaved();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar la etiqueta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <FormMessage tone="error">{error}</FormMessage> : null}
        <div className="form-field">
          <label htmlFor="etiqueta-nombre">Nombre <span aria-hidden="true">*</span></label>
          <input autoComplete="off" className="text-input" id="etiqueta-nombre" maxLength={80} onChange={(e) => setNombre(e.target.value)} placeholder="Ej. trabajo" required value={nombre} />
        </div>
        <div className="movement-form-actions">
          <p><span aria-hidden="true">*</span> Campos necesarios</p>
          <div>
            <button className="button button-secondary" onClick={(e) => e.currentTarget.closest("dialog")?.close()} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : "Guardar etiqueta"}
            </button>
          </div>
        </div>
      </form>
  );
}

type ModoFormulario = { tipo: "categoria"; categoria?: Categoria } | { tipo: "etiqueta"; etiqueta?: Etiqueta };
type Confirmacion = { categoria: Categoria; reasignarAId: string } | { etiqueta: Etiqueta };

function CajonCatalogo({ titulo, cerrar, children }: { titulo: string; cerrar: () => void; children: React.ReactNode }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    if (!dialogo.current?.open) dialogo.current?.showModal();
  }, []);

  return (
    <dialog aria-labelledby="catalogo-formulario" className="finance-drawer catalogo-cajon" onClose={cerrar} ref={dialogo}>
      <header className="movement-form-heading">
        <h2 id="catalogo-formulario">{titulo}</h2>
        <button aria-label="Cerrar" className="icon-button" onClick={() => dialogo.current?.close()} type="button">
          <X aria-hidden="true" size={19} />
        </button>
      </header>
      {children}
    </dialog>
  );
}

function resumirCatalogo(categorias: Categoria[], movimientos: Transaccion[]) {
  const porId = new Map(categorias.map((categoria) => [categoria.id, categoria]));
  const raices = new Map<string, string>();
  const subcategorias = new Map<string, Categoria[]>();
  for (const categoria of categorias) {
    let raiz = categoria;
    while (raiz.categoriaPadreId && porId.has(raiz.categoriaPadreId)) {
      raiz = porId.get(raiz.categoriaPadreId) ?? raiz;
    }
    raices.set(categoria.id, raiz.id);
    if (categoria.activa && raiz.id !== categoria.id) {
      const grupo = subcategorias.get(raiz.id) ?? [];
      grupo.push(categoria);
      subcategorias.set(raiz.id, grupo);
    }
  }

  const monedasDeGasto = new Set(movimientos.filter(({ tipo }) => tipo === "gasto").map(({ moneda }) => moneda));
  const moneda: Moneda = monedasDeGasto.has("USD") && !monedasDeGasto.has("DOP") ? "USD" : "DOP";
  const gastos = new Map<string, string>();
  const conteos = new Map<string, number>();

  for (const movimiento of movimientos) {
    for (const id of new Set(movimiento.etiquetaIds)) conteos.set(id, (conteos.get(id) ?? 0) + 1);
    if (movimiento.tipo !== "gasto" || movimiento.moneda !== moneda) continue;
    const partes = movimiento.partes.length ? movimiento.partes : [movimiento];
    for (const parte of partes) {
      const raiz = parte.categoriaId ? raices.get(parte.categoriaId) : undefined;
      if (raiz) gastos.set(raiz, sumarDinero(gastos.get(raiz) ?? "0", parte.monto));
    }
  }
  return { conteos, gastos, moneda, raices, subcategorias };
}

const colores = ["#0b3b66", "#2075b7", "#75a6d3", "#ff9326", "#1f7a50", "#b8322a", "#5b6577"];

export function CatalogPage() {
  const router = useRouter();
  const [catalogo, setCatalogo] = useState<{ categorias: Categoria[]; etiquetas: Etiqueta[] }>();
  const [movimientos, setMovimientos] = useState<Transaccion[]>();
  const [verInactivas, setVerInactivas] = useState(false);
  const [verArchivadas, setVerArchivadas] = useState(false);
  const [version, setVersion] = useState(0);
  const [error, setError] = useState("");
  const [errorMovimientos, setErrorMovimientos] = useState("");
  const [aviso, setAviso] = useState<{ texto: string; error?: boolean }>();
  const [modo, setModo] = useState<ModoFormulario | null>(null);
  const [confirmacion, setConfirmacion] = useState<Confirmacion | null>(null);
  const [confirmando, setConfirmando] = useState(false);
  const origenFormulario = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    const control = new AbortController();
    function informar(fallo: unknown, mensaje: string, mostrar: (error: string) => void) {
      if (control.signal.aborted) return;
      if (fallo instanceof ErrorApi && fallo.status === 401) router.replace("/iniciar-sesion?retorno=/categorias");
      else mostrar(mensajeErrorApi(fallo, mensaje));
    }

    Promise.all([listarCategorias(true, control.signal), listarEtiquetas(true, control.signal)])
      .then(([categorias, etiquetas]) => {
        if (!control.signal.aborted) setCatalogo({ categorias, etiquetas });
      })
      .catch((fallo: unknown) => informar(fallo, "No se pudo cargar el catálogo.", setError));

    const hasta = hoyEnSantoDomingo();
    const inicio = new Date(hasta + "T00:00:00Z");
    inicio.setUTCDate(inicio.getUTCDate() - 29);
    listarConfirmadas(inicio.toISOString().slice(0, 10), hasta, control.signal)
      .then((lista) => {
        if (!control.signal.aborted) setMovimientos(lista);
      })
      .catch((fallo: unknown) => informar(fallo, "No se pudieron cargar los movimientos de los últimos 30 días.", setErrorMovimientos));
    return () => control.abort();
  }, [router, version]);

  function recargar() {
    setError("");
    setErrorMovimientos("");
    setVersion((actual) => actual + 1);
  }

  function abrirFormulario(formulario: ModoFormulario, boton: HTMLButtonElement) {
    origenFormulario.current = boton;
    setAviso(undefined);
    setModo(formulario);
  }

  function cerrarFormulario() {
    setModo(null);
    origenFormulario.current?.focus();
  }

  async function confirmar() {
    if (!confirmacion) return;
    setConfirmando(true);
    const esCategoria = "categoria" in confirmacion;
    try {
      if (esCategoria) {
        await desactivarCategoria(confirmacion.categoria.id, confirmacion.reasignarAId || null);
        setAviso({ texto: confirmacion.reasignarAId
          ? "La categoría se desactivó y sus movimientos se reasignaron."
          : "La categoría se desactivó. Los movimientos conservan la referencia histórica." });
      } else {
        await archivarEtiqueta(confirmacion.etiqueta.id);
        setAviso({ texto: "La etiqueta fue archivada." });
      }
      setConfirmacion(null);
      recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setAviso({ texto: mensajeErrorApi(fallo, esCategoria ? "No se pudo desactivar la categoría." : "No se pudo archivar la etiqueta."), error: true });
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setConfirmacion(null);
        recargar();
      }
    } finally {
      setConfirmando(false);
    }
  }

  const categorias = catalogo?.categorias ?? [];
  const etiquetas = catalogo?.etiquetas ?? [];
  const { conteos, gastos, moneda, raices, subcategorias } = useMemo(
    () => resumirCatalogo(catalogo?.categorias ?? [], movimientos ?? []),
    [catalogo, movimientos],
  );
  const activas = categorias.filter((categoria) => categoria.activa && raices.get(categoria.id) === categoria.id);
  const gastosRaiz = activas.filter((categoria) => categoria.tipo === "gasto");
  const ingresosRaiz = activas.filter((categoria) => categoria.tipo === "ingreso");
  const inactivas = categorias.filter((categoria) => !categoria.activa);
  const visibles = etiquetas.filter((etiqueta) => etiqueta.activa || verArchivadas);
  const maximo = gastosRaiz.reduce((max, categoria) => Math.max(max, Number(gastos.get(categoria.id) ?? "0")), 0);

  function accionesCategoria(categoria: Categoria) {
    if (categoria.esSistema || !categoria.activa) return null;
    return (
      <span className="row-actions">
        <button aria-label={"Editar " + categoria.nombre} className="icon-button"
          onClick={(e) => abrirFormulario({ tipo: "categoria", categoria }, e.currentTarget)} type="button">
          <Pencil aria-hidden="true" size={15} />
        </button>
        <button aria-label={"Desactivar " + categoria.nombre} className="icon-button" disabled={confirmando}
          onClick={() => setConfirmacion({ categoria, reasignarAId: "" })} type="button">
          <Archive aria-hidden="true" size={15} />
        </button>
      </span>
    );
  }

  function botonesConfirmacion(accion: string) {
    return (
      <div>
        <button className="button button-secondary" disabled={confirmando} onClick={() => setConfirmacion(null)} type="button">Cancelar</button>
        <button autoFocus className="button button-danger" disabled={confirmando} onClick={() => void confirmar()} type="button">
          {confirmando ? "Guardando…" : accion}
        </button>
      </div>
    );
  }

  function confirmarCategoria(raiz: Categoria) {
    if (!confirmacion || !("categoria" in confirmacion)) return null;
    const { categoria, reasignarAId } = confirmacion;
    if (raices.get(categoria.id) !== raiz.id) return null;
    const destinos = categorias.filter((c) => c.activa && c.tipo === categoria.tipo && c.id !== categoria.id);
    return (
      <div className="cancel-confirmation" role="region" aria-label={"Desactivar " + categoria.nombre}>
        <p><strong>¿Desactivar «{categoria.nombre}»?</strong></p>
        <Field id={"reasignar-" + categoria.id} label="Reasignar movimientos a (opcional)">
          <select className="text-input" id={"reasignar-" + categoria.id} disabled={confirmando}
            onChange={(e) => setConfirmacion({ categoria, reasignarAId: e.target.value })} value={reasignarAId}>
            <option value="">Sin reasignar</option>
            {destinos.map((destino) => <option key={destino.id} value={destino.id}>{destino.nombre}</option>)}
          </select>
        </Field>
        {botonesConfirmacion("Desactivar")}
      </div>
    );
  }

  function filaCategoria(categoria: Categoria, indice: number) {
    const esGasto = categoria.tipo === "gasto";
    const color = colores[indice % colores.length];
    const monto = gastos.get(categoria.id) ?? "0";
    const ancho = maximo ? 100 * Number(monto) / maximo : 0;
    return (
      <li className="catalogo-categoria" key={categoria.id}>
        <div className={esGasto ? "catalogo-categoria-grid con-gasto" : "catalogo-categoria-grid"}>
          {esGasto && <span aria-hidden="true" className="catalogo-punto" style={{ background: color }} />}
          <div className="catalogo-nombres">
            <strong>{categoria.nombre}</strong>{accionesCategoria(categoria)}
            <div className="catalogo-subcategorias">
              {subcategorias.get(categoria.id)?.map((hija, posicion) => (
                <span key={hija.id}>{posicion > 0 && " · "}{hija.nombre}{accionesCategoria(hija)}</span>
              ))}
            </div>
          </div>
          {esGasto && movimientos && (
            <>
              <svg className="catalogo-barra" viewBox="0 0 100 6" preserveAspectRatio="none" role="img"
                aria-label={categoria.nombre + ": " + formatearDinero(monto, moneda) + " en 30 días"}>
                <rect width="100" height="6" fill="#f5f3ee" />
                <rect width={ancho} height="6" fill={color} rx="1" />
              </svg>
              <strong className="catalogo-monto">{formatearDinero(monto, moneda)}</strong>
            </>
          )}
        </div>
        {confirmarCategoria(categoria)}
      </li>
    );
  }

  const tituloFormulario = modo?.tipo === "categoria"
    ? (modo.categoria ? "Editar categoría" : "Nueva categoría")
    : (modo?.etiqueta ? "Editar etiqueta" : "Nueva etiqueta");

  return (
    <div className="catalogo-pagina">
      <header className="finance-page-heading">
        <div>
          <h1>Categorías y etiquetas</h1>
          <p className="page-lead">Organiza en qué gastas y agrupa movimientos con etiquetas.</p>
        </div>
        <div className="finance-actions">
          <button className="button button-secondary" onClick={(e) => abrirFormulario({ tipo: "categoria" }, e.currentTarget)} type="button">Nueva categoría</button>
          <button className="button button-primary" onClick={(e) => abrirFormulario({ tipo: "etiqueta" }, e.currentTarget)} type="button">
            <Plus aria-hidden="true" size={16} />Crear etiqueta
          </button>
        </div>
      </header>
      <PestanasMovimientos activa="categorias" />

      {aviso && <FormMessage tone={aviso.error ? "error" : "success"}>{aviso.texto}</FormMessage>}
      {(error || errorMovimientos) && (
        <div className="page-error" role="alert">
          <CircleAlert aria-hidden="true" size={20} />
          <div>{error && <p>{error}</p>}{errorMovimientos && <p>{errorMovimientos}</p>}</div>
          <button className="button button-secondary" onClick={recargar} type="button">Volver a intentar</button>
        </div>
      )}
      {!catalogo && !error && <p className="panel-lead" role="status">Cargando catálogo…</p>}
      {catalogo && !movimientos && !errorMovimientos && <p className="panel-lead" role="status">Cargando movimientos de los últimos 30 días…</p>}

      {catalogo && (
        <div className="catalogo-paneles">
          <section aria-labelledby="catalogo-categorias" className="panel">
            <header className="panel-head">
              <div>
                <h2 id="catalogo-categorias">Tus categorías</h2>
                <p className="panel-lead">Últimos 30 días · las globales las mantiene FinGenius, tú agregas las tuyas</p>
              </div>
            </header>
            {gastosRaiz.length ? <ul className="catalogo-lista">{gastosRaiz.map(filaCategoria)}</ul> : <p className="panel-lead">Aún no hay categorías de gasto.</p>}
            <div className="catalogo-grupo">
              <h3>Ingresos</h3>
              {ingresosRaiz.length ? <ul className="catalogo-lista">{ingresosRaiz.map(filaCategoria)}</ul> : <p className="panel-lead">Aún no hay categorías de ingreso.</p>}
            </div>
            <button aria-pressed={verInactivas} className="button button-secondary catalogo-filtro" onClick={() => setVerInactivas(!verInactivas)} type="button">
              {verInactivas ? "Ocultar inactivas" : "Ver inactivas"}
            </button>
            {verInactivas && (inactivas.length ? (
              <ul className="catalogo-lista catalogo-inactivas">
                {inactivas.map((categoria) => (
                  <li key={categoria.id}>
                    <strong>{categoria.nombre}</strong>
                    <small>{categoria.tipo === "ingreso" ? "Ingreso" : "Gasto"}{categoria.categoriaPadreId && (" · " + (categorias.find((c) => c.id === categoria.categoriaPadreId)?.nombre ?? "Categoría padre"))}</small>
                  </li>
                ))}
              </ul>
            ) : <p className="panel-lead">No hay categorías inactivas.</p>)}
          </section>
          <section aria-labelledby="catalogo-etiquetas" className="panel">
            <header className="panel-head"><div><h2 id="catalogo-etiquetas">Etiquetas</h2><p className="panel-lead">Agrupa gastos de varias categorías</p></div></header>
            {visibles.length ? (
              <ul className="catalogo-lista catalogo-etiquetas">
                {visibles.map((etiqueta) => {
                  const cantidad = conteos.get(etiqueta.id) ?? 0;
                  return (
                    <li key={etiqueta.id}>
                      <div className="catalogo-etiqueta">
                        <strong>#{etiqueta.nombre}</strong>
                        {movimientos && <small>{cantidad} {cantidad === 1 ? "movimiento" : "movimientos"}</small>}
                        {etiqueta.activa ? (
                          <span className="row-actions">
                            <button aria-label={"Editar etiqueta " + etiqueta.nombre} className="icon-button"
                              onClick={(e) => abrirFormulario({ tipo: "etiqueta", etiqueta }, e.currentTarget)} type="button">
                              <Pencil aria-hidden="true" size={15} />
                            </button>
                            <button aria-label={"Archivar etiqueta " + etiqueta.nombre} className="icon-button" disabled={confirmando}
                              onClick={() => setConfirmacion({ etiqueta })} type="button">
                              <Archive aria-hidden="true" size={15} />
                            </button>
                          </span>
                        ) : <span className="state-badge anulada">Archivada</span>}
                      </div>
                      {confirmacion && "etiqueta" in confirmacion && confirmacion.etiqueta.id === etiqueta.id && (
                        <div className="cancel-confirmation" role="region" aria-label={"Archivar etiqueta " + etiqueta.nombre}>
                          <p><strong>¿Archivar «{etiqueta.nombre}»?</strong></p>
                          {botonesConfirmacion("Archivar")}
                        </div>
                      )}
                    </li>
                  );
                })}
              </ul>
            ) : <p className="panel-lead">Aún no tienes etiquetas.</p>}
            <p className="sand-note"><Info aria-hidden="true" size={15} />Puedes archivar una etiqueta; sus movimientos la conservan en el historial.</p>
            <button aria-pressed={verArchivadas} className="button button-secondary catalogo-filtro" onClick={() => setVerArchivadas(!verArchivadas)} type="button">
              {verArchivadas ? "Ocultar archivadas" : "Ver archivadas"}
            </button>
            {verArchivadas && !etiquetas.some((etiqueta) => !etiqueta.activa) && <p className="panel-lead">No hay etiquetas archivadas.</p>}
          </section>
        </div>
      )}

      {modo && (
        <CajonCatalogo titulo={tituloFormulario} cerrar={cerrarFormulario}>
          {modo.tipo === "categoria" ? (
            <FormularioCategoria categoria={modo.categoria} categorias={categorias}
              onRefresh={recargar} onSaved={() => {
                setAviso({ texto: modo.categoria ? "La categoría se actualizó." : "La categoría se creó correctamente." });
                recargar();
              }} />
          ) : (
            <FormularioEtiqueta etiqueta={modo.etiqueta}
              onRefresh={recargar} onSaved={() => {
                setAviso({ texto: modo.etiqueta ? "La etiqueta se actualizó." : "La etiqueta se creó correctamente." });
                recargar();
              }} />
          )}
        </CajonCatalogo>
      )}
    </div>
  );
}
