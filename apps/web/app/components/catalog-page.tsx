"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { Archive, CircleAlert, CircleCheck, FolderTree, Pencil, Plus, Tag, X } from "lucide-react";
import {
  archivarEtiqueta,
  crearCategoria,
  crearEtiqueta,
  desactivarCategoria,
  editarCategoria,
  editarEtiqueta,
  ErrorApi,
  listarCategorias,
  listarEtiquetas,
  mensajeErrorApi,
} from "@/app/lib/finanzas-api";
import type { Categoria, Etiqueta, TipoMovimiento } from "@/app/lib/finanzas-api";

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

function CategoryForm({
  categoria,
  categorias,
  onClose,
  onSaved,
  onRefresh,
}: {
  categoria?: Categoria;
  categorias: Categoria[];
  onClose: () => void;
  onSaved: (esEdicion: boolean) => void;
  onRefresh: () => Promise<void>;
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
      onSaved(Boolean(categoria));
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar la categoría."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        await onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section aria-labelledby="cat-form-title" className="movement-form-panel">
      <div className="movement-form-heading">
        <div>
          <p className="eyebrow">{categoria ? "EDITAR CATEGORÍA" : "NUEVA CATEGORÍA"}</p>
          <h2 id="cat-form-title">{categoria ? "Editar categoría" : "Crear categoría"}</h2>
        </div>
        <button aria-label="Cerrar formulario de categoría" className="icon-button" onClick={onClose} type="button">
          <X aria-hidden="true" size={19} />
        </button>
      </div>
      <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <div className="form-message error" role="alert"><CircleAlert aria-hidden="true" size={18} />{error}</div> : null}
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
          <div className="form-field">
            <label htmlFor="cat-padre">Categoría padre</label>
            <select className="text-input" id="cat-padre" onChange={(e) => setPadreId(e.target.value)} value={padreId}>
              <option value="">Ninguna (raíz)</option>
              {posiblesPadres.map((opcion) => (
                <option key={opcion.id} value={opcion.id}>{opcion.nombre}</option>
              ))}
            </select>
          </div>
        </div>
        <div className="movement-form-actions">
          <p><span aria-hidden="true">*</span> Campos necesarios</p>
          <div>
            <button className="button button-quiet" onClick={onClose} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : categoria ? "Guardar cambios" : "Crear categoría"}
            </button>
          </div>
        </div>
      </form>
    </section>
  );
}

function TagForm({
  etiqueta,
  onClose,
  onSaved,
  onRefresh,
}: {
  etiqueta?: Etiqueta;
  onClose: () => void;
  onSaved: (esEdicion: boolean) => void;
  onRefresh: () => Promise<void>;
}) {
  const router = useRouter();
  const [nombre, setNombre] = useState(etiqueta?.nombre ?? "");
  const [error, setError] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function guardar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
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
      onSaved(Boolean(etiqueta));
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar la etiqueta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        await onRefresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section aria-labelledby="tag-form-title" className="movement-form-panel">
      <div className="movement-form-heading">
        <div>
          <p className="eyebrow">{etiqueta ? "EDITAR ETIQUETA" : "NUEVA ETIQUETA"}</p>
          <h2 id="tag-form-title">{etiqueta ? "Renombrar etiqueta" : "Crear etiqueta"}</h2>
        </div>
        <button aria-label="Cerrar formulario de etiqueta" className="icon-button" onClick={onClose} type="button">
          <X aria-hidden="true" size={19} />
        </button>
      </div>
      <form className="movement-form" noValidate onSubmit={guardar}>
        {error ? <div className="form-message error" role="alert"><CircleAlert aria-hidden="true" size={18} />{error}</div> : null}
        <div className="form-field">
          <label htmlFor="etiqueta-nombre">Nombre <span aria-hidden="true">*</span></label>
          <input autoComplete="off" className="text-input" id="etiqueta-nombre" maxLength={80} onChange={(e) => setNombre(e.target.value)} placeholder="Ej. trabajo" required value={nombre} />
        </div>
        <div className="movement-form-actions">
          <p><span aria-hidden="true">*</span> Campos necesarios</p>
          <div>
            <button className="button button-quiet" onClick={onClose} type="button">Cancelar</button>
            <button className="button button-primary" disabled={enviando} type="submit">
              {enviando ? "Guardando…" : etiqueta ? "Guardar cambios" : "Crear etiqueta"}
            </button>
          </div>
        </div>
      </form>
    </section>
  );
}

export function CatalogPage() {
  const router = useRouter();
  const [categorias, setCategorias] = useState<Categoria[]>([]);
  const [etiquetas, setEtiquetas] = useState<Etiqueta[]>([]);
  const [verInactivas, setVerInactivas] = useState(false);
  const [verArchivadas, setVerArchivadas] = useState(false);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState("");
  const [aviso, setAviso] = useState("");
  const [avisoExito, setAvisoExito] = useState(false);
  const [modoCat, setModoCat] = useState<"nuevo" | Categoria | null>(null);
  const [desactivarId, setDesactivarId] = useState("");
  const [reasignarAId, setReasignarAId] = useState("");
  const [desactivando, setDesactivando] = useState(false);
  const [modoEti, setModoEti] = useState<"nuevo" | Etiqueta | null>(null);
  const [archivarEtiId, setArchivarEtiId] = useState("");
  const [archivandoEti, setArchivandoEti] = useState(false);

  const recargar = useCallback(async () => {
    setCargando(true);
    try {
      const [cats, etis] = await Promise.all([
        listarCategorias(verInactivas),
        listarEtiquetas(verArchivadas),
      ]);
      setCategorias(cats);
      setEtiquetas(etis);
      setError("");
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setError(mensajeErrorApi(fallo, "No se pudo cargar el catálogo."));
    } finally {
      setCargando(false);
    }
  }, [router, verArchivadas, verInactivas]);

  useEffect(() => {
    const control = new AbortController();
    Promise.all([
      listarCategorias(verInactivas, control.signal),
      listarEtiquetas(verArchivadas, control.signal),
    ])
      .then(([cats, etis]) => {
        setCategorias(cats);
        setEtiquetas(etis);
        setError("");
      })
      .catch((fallo: unknown) => {
        if (fallo instanceof Error && fallo.name === "AbortError") return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/categorias");
          return;
        }
        setError(mensajeErrorApi(fallo, "No se pudo cargar el catálogo."));
      })
      .finally(() => {
        if (!control.signal.aborted) setCargando(false);
      });
    return () => control.abort();
  }, [router, verArchivadas, verInactivas]);

  const categoriasSistema = useMemo(() => categorias.filter((c) => c.esSistema), [categorias]);
  const categoriasPropias = useMemo(() => categorias.filter((c) => !c.esSistema), [categorias]);

  function nombrePadre(id: string | null) {
    if (!id) return "Raíz";
    return categorias.find((c) => c.id === id)?.nombre ?? "Categoría padre";
  }

  async function confirmarDesactivacion(categoria: Categoria) {
    setDesactivando(true);
    try {
      await desactivarCategoria(categoria.id, reasignarAId || null);
      setAvisoExito(true);
      setAviso(reasignarAId
        ? "La categoría se desactivó y sus movimientos se reasignaron."
        : "La categoría se desactivó. Los movimientos conservan la referencia histórica.");
      setDesactivarId("");
      setReasignarAId("");
      await recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setAvisoExito(false);
      setAviso(mensajeErrorApi(fallo, "No se pudo desactivar la categoría."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setDesactivarId("");
        setReasignarAId("");
        await recargar();
      }
    } finally {
      setDesactivando(false);
    }
  }

  async function confirmarArchivoEtiqueta(etiqueta: Etiqueta) {
    setArchivandoEti(true);
    try {
      await archivarEtiqueta(etiqueta.id);
      setAvisoExito(true);
      setAviso("La etiqueta fue archivada.");
      setArchivarEtiId("");
      await recargar();
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/categorias");
        return;
      }
      setAvisoExito(false);
      setAviso(mensajeErrorApi(fallo, "No se pudo archivar la etiqueta."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        setArchivarEtiId("");
        await recargar();
      }
    } finally {
      setArchivandoEti(false);
    }
  }

  return (
    <div className="movements-page">
      <header className="finance-page-heading movements-heading">
        <div>
          <p className="eyebrow">CATÁLOGO PERSONAL</p>
          <h1>Categorías y etiquetas.</h1>
          <p className="page-lead">Consulta las categorías del sistema y organiza las tuyas.</p>
        </div>
        <button className="button button-primary" onClick={() => { setModoCat("nuevo"); setAviso(""); }} type="button">
          <Plus aria-hidden="true" size={18} />Nueva categoría
        </button>
      </header>

      {aviso ? (
        <div className={`inline-notice${avisoExito ? " notice-success" : " notice-error"}`} role={avisoExito ? "status" : "alert"}>
          {avisoExito ? <CircleCheck aria-hidden="true" size={18} /> : <CircleAlert aria-hidden="true" size={18} />}{aviso}
        </div>
      ) : null}

      {error ? (
        <div className="page-error" role="alert">
          <CircleAlert aria-hidden="true" size={20} />
          <div><strong>No pudimos cargar el catálogo.</strong><p>{error}</p></div>
          <button className="button button-secondary" onClick={() => void recargar()} type="button">Volver a intentar</button>
        </div>
      ) : null}

      {modoCat ? (
        <CategoryForm
          categoria={modoCat === "nuevo" ? undefined : modoCat}
          categorias={categorias}
          key={modoCat === "nuevo" ? "nueva-cat" : modoCat.id}
          onClose={() => setModoCat(null)}
          onRefresh={recargar}
          onSaved={async (esEdicion) => {
            setModoCat(null);
            setAvisoExito(true);
            setAviso(esEdicion ? "La categoría se actualizó." : "La categoría se creó correctamente.");
            await recargar();
          }}
        />
      ) : null}

      <section aria-labelledby="categories-title" className="list-section">
        <div className="list-toolbar">
          <div>
            <p className="eyebrow">CATEGORÍAS</p>
            <h2 id="categories-title">Categorías</h2>
          </div>
          <label className="checkbox-row">
            <input
              checked={verInactivas}
              onChange={(e) => {
                setCargando(true);
                setVerInactivas(e.target.checked);
              }}
              type="checkbox"
            />
            <span>Ver inactivas</span>
          </label>
        </div>

        {cargando ? (
          <div aria-busy="true" className="table-loading"><span aria-hidden="true" className="loading-mark" /><span>Cargando categorías…</span></div>
        ) : (
          <>
            <h3 className="catalog-subhead">Tus categorías</h3>
            {categoriasPropias.length === 0 ? (
              <div className="empty-state inline-empty">
                <span aria-hidden="true" className="empty-icon"><FolderTree size={21} /></span>
                <h3>Aún no tienes categorías propias</h3>
                <p>Crea una categoría para personalizar cómo agrupas tus ingresos y gastos.</p>
              </div>
            ) : (
              <div className="table-scroll">
                <table className="movement-table catalog-table">
                  <caption className="visually-hidden">Categorías propias del usuario</caption>
                  <thead>
                    <tr>
                      <th scope="col">Categoría</th>
                      <th scope="col">Tipo</th>
                      <th scope="col">Estado</th>
                      <th scope="col"><span className="visually-hidden">Acciones</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    {categoriasPropias.map((categoria) => {
                      const destinos = categorias.filter((c) => c.activa && c.tipo === categoria.tipo && c.id !== categoria.id);
                      return (
                        <tr key={categoria.id}>
                          <td><span><strong>{categoria.nombre}</strong><small>{nombrePadre(categoria.categoriaPadreId)}</small></span></td>
                          <td>{categoria.tipo === "ingreso" ? "Ingreso" : "Gasto"}</td>
                          <td>
                            <span className={`state-badge${categoria.activa ? "" : " anulada"}`}>
                              <span aria-hidden="true" />{categoria.activa ? "Activa" : "Inactiva"}
                            </span>
                          </td>
                          <td>
                            {categoria.activa ? (
                              <div className="row-actions">
                                <button aria-label={`Editar ${categoria.nombre}`} className="icon-button" onClick={() => setModoCat(categoria)} type="button">
                                  <Pencil aria-hidden="true" size={17} />
                                </button>
                                <button
                                  aria-label={`Desactivar ${categoria.nombre}`}
                                  className="icon-button"
                                  onClick={() => { setDesactivarId(categoria.id); setReasignarAId(""); }}
                                  type="button"
                                >
                                  <Archive aria-hidden="true" size={17} />
                                </button>
                              </div>
                            ) : null}
                            {desactivarId === categoria.id ? (
                              <div className="cancel-confirmation" role="region" aria-label={`Desactivar ${categoria.nombre}`}>
                                <p><strong>¿Desactivar «{categoria.nombre}»?</strong></p>
                                <label htmlFor={`reasignar-${categoria.id}`}>Reasignar movimientos a (opcional)</label>
                                <select id={`reasignar-${categoria.id}`} onChange={(e) => setReasignarAId(e.target.value)} value={reasignarAId}>
                                  <option value="">Sin reasignar</option>
                                  {destinos.map((destino) => (
                                    <option key={destino.id} value={destino.id}>{destino.nombre}</option>
                                  ))}
                                </select>
                                <div>
                                  <button className="button button-quiet" onClick={() => setDesactivarId("")} type="button">Cancelar</button>
                                  <button autoFocus className="button button-danger" disabled={desactivando} onClick={() => void confirmarDesactivacion(categoria)} type="button">
                                    {desactivando ? "Desactivando…" : "Desactivar"}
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
            )}

            <h3 className="catalog-subhead">Categorías del sistema</h3>
            <div className="table-scroll">
              <table className="movement-table catalog-table">
                <caption className="visually-hidden">Categorías del sistema de solo lectura</caption>
                <thead>
                  <tr>
                    <th scope="col">Categoría</th>
                    <th scope="col">Tipo</th>
                    <th scope="col">Origen</th>
                  </tr>
                </thead>
                <tbody>
                  {categoriasSistema.map((categoria) => (
                    <tr key={categoria.id}>
                      <td><span><strong>{categoria.nombre}</strong><small>{nombrePadre(categoria.categoriaPadreId)}</small></span></td>
                      <td>{categoria.tipo === "ingreso" ? "Ingreso" : "Gasto"}</td>
                      <td><span className="state-badge sistema"><span aria-hidden="true" />Sistema</span></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </section>

      {modoEti ? (
        <TagForm
          etiqueta={modoEti === "nuevo" ? undefined : modoEti}
          key={modoEti === "nuevo" ? "nueva-eti" : modoEti.id}
          onClose={() => setModoEti(null)}
          onRefresh={recargar}
          onSaved={async (esEdicion) => {
            setModoEti(null);
            setAvisoExito(true);
            setAviso(esEdicion ? "La etiqueta se actualizó." : "La etiqueta se creó correctamente.");
            await recargar();
          }}
        />
      ) : null}

      <section aria-labelledby="tags-title" className="list-section">
        <div className="list-toolbar">
          <div>
            <p className="eyebrow">ETIQUETAS</p>
            <h2 id="tags-title">Etiquetas</h2>
          </div>
          <div className="row-actions">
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
            <button className="button button-secondary filter-submit" onClick={() => { setModoEti("nuevo"); setAviso(""); }} type="button">
              <Plus aria-hidden="true" size={16} />Nueva etiqueta
            </button>
          </div>
        </div>

        {!cargando && etiquetas.length === 0 ? (
          <div className="empty-state list-empty">
            <span aria-hidden="true" className="empty-icon"><Tag size={21} /></span>
            <h3>Aún no tienes etiquetas</h3>
            <p>Usa etiquetas para marcar proyectos, viajes o gastos puntuales.</p>
          </div>
        ) : !cargando ? (
          <div className="table-scroll">
            <table className="movement-table catalog-table">
              <caption className="visually-hidden">Etiquetas personales y su estado</caption>
              <thead>
                <tr>
                  <th scope="col">Etiqueta</th>
                  <th scope="col">Estado</th>
                  <th scope="col"><span className="visually-hidden">Acciones</span></th>
                </tr>
              </thead>
              <tbody>
                {etiquetas.map((etiqueta) => (
                  <tr key={etiqueta.id}>
                    <td><span><strong>{etiqueta.nombre}</strong></span></td>
                    <td>
                      <span className={`state-badge${etiqueta.activa ? "" : " anulada"}`}>
                        <span aria-hidden="true" />{etiqueta.activa ? "Activa" : "Archivada"}
                      </span>
                    </td>
                    <td>
                      {etiqueta.activa ? (
                        <div className="row-actions">
                          <button aria-label={`Editar etiqueta ${etiqueta.nombre}`} className="icon-button" onClick={() => setModoEti(etiqueta)} type="button">
                            <Pencil aria-hidden="true" size={17} />
                          </button>
                          <button aria-label={`Archivar etiqueta ${etiqueta.nombre}`} className="icon-button" onClick={() => setArchivarEtiId(etiqueta.id)} type="button">
                            <Archive aria-hidden="true" size={17} />
                          </button>
                        </div>
                      ) : null}
                      {archivarEtiId === etiqueta.id ? (
                        <div className="cancel-confirmation" role="region" aria-label={`Archivar etiqueta ${etiqueta.nombre}`}>
                          <p><strong>¿Archivar «{etiqueta.nombre}»?</strong></p>
                          <div>
                            <button className="button button-quiet" onClick={() => setArchivarEtiId("")} type="button">Cancelar</button>
                            <button autoFocus className="button button-danger" disabled={archivandoEti} onClick={() => void confirmarArchivoEtiqueta(etiqueta)} type="button">
                              {archivandoEti ? "Archivando…" : "Archivar etiqueta"}
                            </button>
                          </div>
                        </div>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </section>
    </div>
  );
}
