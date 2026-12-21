"use client";

import Link from "next/link";
import { useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { CircleAlert, X } from "lucide-react";
import {
  crearTransaccion,
  editarTransaccion,
  ErrorApi,
  hoyEnSantoDomingo,
  mensajeErrorApi,
} from "@/app/lib/finanzas-api";
import type {
  Categoria,
  Cuenta,
  DatosTransaccion,
  Etiqueta,
  Transaccion,
  TipoMovimiento,
} from "@/app/lib/finanzas-api";

type EstadoFormulario = {
  cuentaId: string;
  tipo: TipoMovimiento;
  monto: string;
  fecha: string;
  descripcion: string;
  comercio: string;
  categoriaId: string;
  etiquetaIds: string[];
};

function estadoInicial(cuentas: Cuenta[], categorias: Categoria[], movimiento?: Transaccion): EstadoFormulario {
  return {
    cuentaId: movimiento?.cuentaId ?? cuentas[0]?.id ?? "",
    tipo: movimiento?.tipo ?? "gasto",
    monto: movimiento?.monto ?? "",
    fecha: movimiento?.fecha ?? hoyEnSantoDomingo(),
    descripcion: movimiento?.descripcion ?? "",
    comercio: movimiento?.comercio ?? "",
    categoriaId: movimiento?.categoriaId && categorias.some((categoria) => categoria.id === movimiento.categoriaId && categoria.activa)
      ? movimiento.categoriaId
      : "",
    etiquetaIds: movimiento?.etiquetaIds ?? [],
  };
}

function montoValido(monto: string) {
  const partes = /^(?:0|[1-9]\d*)(?:\.(\d{1,4}))?$/.exec(monto);
  return Boolean(partes) && /[1-9]/.test(monto);
}

export function MovementForm({
  cuentas,
  categorias,
  etiquetas,
  movimiento,
  catalogoError,
  onClose,
  onSaved,
  onRefresh,
}: {
  cuentas: Cuenta[];
  categorias: Categoria[];
  etiquetas: Etiqueta[];
  movimiento?: Transaccion;
  catalogoError?: string;
  onClose: () => void;
  onSaved: (transaccion: Transaccion) => void;
  onRefresh?: () => Promise<void>;
}) {
  const router = useRouter();
  const [valores, setValores] = useState(() => estadoInicial(cuentas, categorias, movimiento));
  const [error, setError] = useState("");
  const [erroresCampo, setErroresCampo] = useState<Record<string, string[]>>({});
  const [enviando, setEnviando] = useState(false);
  const [intentos, setIntentos] = useState(false);
  const categoriasDisponibles = useMemo(
    () => categorias.filter((categoria) => categoria.activa && categoria.tipo === valores.tipo),
    [categorias, valores.tipo],
  );
  const gruposCategorias = useMemo(() => {
    const raices = categoriasDisponibles.filter((categoria) => !categoria.categoriaPadreId);
    const grupos = raices.map((raiz) => ({
      raiz,
      hijas: categoriasDisponibles.filter((categoria) => categoria.categoriaPadreId === raiz.id),
    }));
    const idsRaiz = new Set(raices.map((raiz) => raiz.id));
    const sinGrupo = categoriasDisponibles.filter((categoria) =>
      categoria.categoriaPadreId && !idsRaiz.has(categoria.categoriaPadreId),
    );
    return { grupos, sinGrupo };
  }, [categoriasDisponibles]);
  const totalDividido = movimiento?.partes.length ?? 0;
  const hoy = hoyEnSantoDomingo();

  function cambiar<K extends keyof EstadoFormulario>(clave: K, valor: EstadoFormulario[K]) {
    setValores((actual) => ({ ...actual, [clave]: valor }));
  }

  function alternarEtiqueta(id: string) {
    cambiar("etiquetaIds", valores.etiquetaIds.includes(id)
      ? valores.etiquetaIds.filter((etiquetaId) => etiquetaId !== id)
      : [...valores.etiquetaIds, id]);
  }

  async function guardar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    setIntentos(true);
    setError("");
    setErroresCampo({});

    if (!valores.cuentaId) return setError("Selecciona una cuenta para este movimiento.");
    if (!montoValido(valores.monto)) return setError("Escribe un monto mayor que cero, con hasta cuatro decimales.");
    if (!valores.fecha || valores.fecha > hoy) return setError("La fecha no puede ser futura.");
    if (!valores.descripcion.trim() && !valores.comercio.trim()) return setError("Escribe una descripción o el nombre del comercio.");

    const datos: DatosTransaccion = {
      cuentaId: valores.cuentaId,
      tipo: valores.tipo,
      monto: valores.monto,
      fecha: valores.fecha,
      descripcion: valores.descripcion.trim(),
      comercio: valores.comercio.trim(),
      categoriaId: valores.categoriaId || null,
      etiquetaIds: valores.etiquetaIds,
      partes: movimiento?.partes ?? [],
    };

    setEnviando(true);
    try {
      const resultado = movimiento
        ? await editarTransaccion(movimiento.id, datos)
        : await crearTransaccion(datos);
      onSaved(resultado);
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      if (fallo instanceof ErrorApi && fallo.errors) {
        setErroresCampo(fallo.errors);
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar el movimiento."));
      if (fallo instanceof ErrorApi && (fallo.status === 404 || fallo.status === 409)) {
        await onRefresh?.();
      }
    } finally {
      setEnviando(false);
    }
  }

  const cuentasActivas = cuentas.filter((cuenta) => cuenta.estado === "activa");
  const puedeGuardar = cuentasActivas.length > 0;
  const errorFecha = erroresCampo.fecha?.join(" ");

  return (
    <section aria-labelledby="movement-form-title" className="movement-form-panel" id="movement-form">
      <div className="movement-form-heading">
        <div>
          <p className="eyebrow">{movimiento ? "ACTUALIZAR REGISTRO" : "REGISTRO MANUAL"}</p>
          <h2 id="movement-form-title">{movimiento ? "Editar movimiento" : "Nuevo movimiento"}</h2>
          <p>Registra el importe en la moneda de la cuenta. El movimiento se guarda confirmado y actualiza el saldo.</p>
        </div>
        <button aria-label="Cerrar formulario" className="icon-button" onClick={onClose} type="button"><X aria-hidden="true" size={19} /></button>
      </div>

      {catalogoError ? (
        <div className="form-message error" role="alert">
          <CircleAlert aria-hidden="true" size={18} />
          <div>No pudimos cargar tus cuentas y categorías: {catalogoError}</div>
        </div>
      ) : !puedeGuardar ? (
        <div className="empty-state inline-empty">
          <span aria-hidden="true" className="empty-icon">1</span>
          <h3>Necesitas una cuenta activa</h3>
          <p>Crea una cuenta desde la sección de cuentas antes de registrar un movimiento.</p>
          <Link className="button button-secondary" href="/cuentas">Ir a cuentas</Link>
        </div>
      ) : (
        <form className="movement-form" noValidate onSubmit={guardar}>
          {error ? <div className="form-message error" role="alert"><CircleAlert aria-hidden="true" size={18} />{error}</div> : null}
          <fieldset aria-describedby={totalDividido ? "tipo-hint" : undefined} className="form-fieldset">
            <legend>Tipo de movimiento</legend>
            <div className="type-choice-row">
              {(["gasto", "ingreso"] as const).map((tipo) => {
                const bloqueado = totalDividido > 0 && valores.tipo !== tipo;
                return (
                  <label className={`type-choice${valores.tipo === tipo ? " selected" : ""}${bloqueado ? " disabled" : ""}`} key={tipo}>
                    <input
                      checked={valores.tipo === tipo}
                      disabled={bloqueado}
                      name="tipo"
                      onChange={() => {
                        if (bloqueado) return;
                        cambiar("tipo", tipo);
                        if (categorias.find((categoria) => categoria.id === valores.categoriaId)?.tipo !== tipo) {
                          cambiar("categoriaId", "");
                        }
                      }}
                      type="radio"
                      value={tipo}
                    />
                    <span>{tipo === "gasto" ? "Gasto" : "Ingreso"}</span>
                  </label>
                );
              })}
            </div>
            {totalDividido ? <span className="field-hint" id="tipo-hint">No puedes cambiar el tipo de un movimiento con {totalDividido} {totalDividido === 1 ? "parte" : "partes"}.</span> : null}
          </fieldset>

          <div className="movement-form-grid">
            <div className="form-field">
              <label htmlFor="cuentaId">Cuenta <span aria-hidden="true">*</span></label>
              <select className="text-input" id="cuentaId" onChange={(event) => cambiar("cuentaId", event.target.value)} required value={valores.cuentaId}>
                {cuentasActivas.map((cuenta) => <option key={cuenta.id} value={cuenta.id}>{cuenta.datos.nombre} · {cuenta.datos.moneda}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label htmlFor="monto">Monto <span aria-hidden="true">*</span></label>
              <input
                aria-describedby={totalDividido ? "monto-hint" : undefined}
                aria-invalid={intentos && !montoValido(valores.monto)}
                autoComplete="off"
                className="text-input"
                id="monto"
                inputMode="decimal"
                max="999999999999999.9999"
                min="0.0001"
                onChange={(event) => cambiar("monto", event.target.value)}
                placeholder="0.00"
                readOnly={totalDividido > 0}
                required
                step="0.0001"
                type="number"
                value={valores.monto}
              />
              {totalDividido ? <span className="field-hint" id="monto-hint">Este registro tiene {totalDividido} partidas. Conserva el total para que sus importes sigan cuadrando.</span> : null}
            </div>
            <div className="form-field">
              <label htmlFor="fecha">Fecha <span aria-hidden="true">*</span></label>
              <input
                aria-describedby={errorFecha ? "fecha-error" : undefined}
                aria-invalid={(intentos && valores.fecha > hoy) || Boolean(errorFecha)}
                className="text-input"
                id="fecha"
                max={hoy}
                onChange={(event) => cambiar("fecha", event.target.value)}
                required
                type="date"
                value={valores.fecha}
              />
              {errorFecha ? <span className="field-error" id="fecha-error" role="alert">{errorFecha}</span> : null}
            </div>
            <div className="form-field">
              <label htmlFor="categoriaId">Categoría</label>
              <select className="text-input" id="categoriaId" onChange={(event) => cambiar("categoriaId", event.target.value)} value={valores.categoriaId}>
                <option value="">Sin categoría</option>
                {gruposCategorias.grupos.map(({ raiz, hijas }) => <optgroup key={raiz.id} label={raiz.nombre}>
                  <option value={raiz.id}>{raiz.nombre}</option>
                  {hijas.map((categoria) => <option key={categoria.id} value={categoria.id}>{categoria.nombre}</option>)}
                </optgroup>)}
                {gruposCategorias.sinGrupo.map((categoria) => <option key={categoria.id} value={categoria.id}>{categoria.nombre}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label htmlFor="descripcion">Descripción</label>
              <input autoComplete="off" className="text-input" id="descripcion" maxLength={255} onChange={(event) => cambiar("descripcion", event.target.value)} placeholder="Por ejemplo, compra del supermercado" value={valores.descripcion} />
            </div>
            <div className="form-field">
              <label htmlFor="comercio">Comercio</label>
              <input autoComplete="off" className="text-input" id="comercio" maxLength={150} onChange={(event) => cambiar("comercio", event.target.value)} placeholder="Opcional" value={valores.comercio} />
            </div>
          </div>

          {etiquetas.length ? (
            <fieldset className="form-fieldset tag-fieldset">
              <legend>Etiquetas <span className="field-hint">(opcional)</span></legend>
              <div className="tag-choice-list">
                {etiquetas.filter((etiqueta) => etiqueta.activa || movimiento?.etiquetaIds.includes(etiqueta.id)).map((etiqueta) => (
                  <label className={`tag-choice${!etiqueta.activa ? " archived" : ""}`} key={etiqueta.id}>
                    <input checked={valores.etiquetaIds.includes(etiqueta.id)} onChange={() => alternarEtiqueta(etiqueta.id)} type="checkbox" />
                    <span>{etiqueta.nombre}{!etiqueta.activa ? " · archivada" : ""}</span>
                  </label>
                ))}
              </div>
            </fieldset>
          ) : null}

          <div className="movement-form-actions">
            <p><span aria-hidden="true">*</span> Campos necesarios</p>
            <div>
              <button className="button button-quiet" onClick={onClose} type="button">Cancelar</button>
              <button className="button button-primary" disabled={enviando || !puedeGuardar} type="submit">{enviando ? "Guardando…" : movimiento ? "Guardar cambios" : "Registrar movimiento"}</button>
            </div>
          </div>
        </form>
      )}
    </section>
  );
}
