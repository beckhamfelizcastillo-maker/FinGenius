"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import type { RefObject } from "react";
import { useRouter } from "next/navigation";
import { CircleAlert, Info, X } from "lucide-react";
import { Field, FormMessage } from "@/app/components/form-controls";
import {
  crearTransaccion, decimalValido, editarTransaccion, ErrorApi, formatearDinero,
  hoyEnSantoDomingo, mensajeErrorApi, sumarDinero,
} from "@/app/lib/finanzas-api";
import type { Categoria, Cuenta, DatosTransaccion, Etiqueta, Transaccion, TipoMovimiento } from "@/app/lib/finanzas-api";
import "@/app/movimientos.css";

type EstadoFormulario = Omit<DatosTransaccion, "partes" | "categoriaId"> & { categoriaId: string };

function estadoInicial(cuentas: Cuenta[], categorias: Categoria[], movimiento?: Transaccion): EstadoFormulario {
  return {
    cuentaId: movimiento?.cuentaId ?? cuentas[0]?.id ?? "",
    tipo: movimiento?.tipo ?? "gasto",
    monto: movimiento?.monto ?? "",
    fecha: movimiento?.fecha ?? hoyEnSantoDomingo(),
    descripcion: movimiento?.descripcion ?? "",
    comercio: movimiento?.comercio ?? "",
    categoriaId: categorias.find((categoria) => categoria.id === movimiento?.categoriaId && categoria.activa)?.id ?? "",
    etiquetaIds: movimiento?.etiquetaIds ?? [],
  };
}

const montoValido = (monto: string) => decimalValido(monto, false) && /[1-9]/.test(monto);

export function MovementForm({
  cuentas, categorias, etiquetas, movimiento, catalogoError, volverA, onClose, onSaved, onRefresh,
}: {
  cuentas: Cuenta[];
  categorias: Categoria[];
  etiquetas: Etiqueta[];
  movimiento?: Transaccion;
  catalogoError?: string;
  volverA: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
  onSaved: (transaccion: Transaccion) => void;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const dialogo = useRef<HTMLDialogElement>(null);
  const cuentasActivas = cuentas.filter((cuenta) => cuenta.estado === "activa");
  const [valores, setValores] = useState(() => estadoInicial(cuentasActivas, categorias, movimiento));
  const [error, setError] = useState("");
  const [errorFecha, setErrorFecha] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const [intentos, setIntentos] = useState(false);
  const disponibles = categorias.filter((categoria) => categoria.activa && categoria.tipo === valores.tipo);
  const raices = disponibles.filter((categoria) => !categoria.categoriaPadreId);
  const sinGrupo = disponibles.filter((categoria) => categoria.categoriaPadreId && !raices.some((raiz) => raiz.id === categoria.categoriaPadreId));
  const visibles = etiquetas.filter((etiqueta) => etiqueta.activa || movimiento?.etiquetaIds.includes(etiqueta.id));
  const partes = movimiento?.partes ?? [];
  const cuenta = cuentasActivas.find((elemento) => elemento.id === valores.cuentaId);
  const moneda = cuenta?.datos.moneda ?? movimiento?.moneda ?? "DOP";
  const hoy = hoyEnSantoDomingo();
  const signo = valores.tipo === "gasto" ? "−" : "+";
  const importe = montoValido(valores.monto) ? formatearDinero(valores.monto, moneda) : formatearDinero("0", moneda);
  const revisaDuplicado = !movimiento || movimiento.cuentaId !== valores.cuentaId || movimiento.fecha !== valores.fecha ||
    (montoValido(valores.monto) && sumarDinero(movimiento.monto) !== sumarDinero(valores.monto));

  useEffect(() => {
    if (!dialogo.current || dialogo.current.open) return;
    if (!(document.activeElement instanceof HTMLButtonElement)) volverA.current?.focus();
    dialogo.current.showModal();
  }, [volverA]);

  function cerrar() {
    dialogo.current?.close();
  }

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
    setErrorFecha(undefined);

    if (!valores.cuentaId) return setError("Selecciona una cuenta para este movimiento.");
    if (!montoValido(valores.monto)) return setError("Escribe un monto mayor que cero, con hasta cuatro decimales.");
    if (!valores.fecha || valores.fecha > hoy) return setError("La fecha no puede ser futura.");
    if (!valores.descripcion.trim() && !valores.comercio.trim()) return setError("Escribe una descripción o el nombre del comercio.");

    const datos: DatosTransaccion = {
      ...valores,
      descripcion: valores.descripcion.trim(),
      comercio: valores.comercio.trim(),
      categoriaId: valores.categoriaId || null,
      partes,
    };

    setEnviando(true);
    try {
      const resultado = movimiento ? await editarTransaccion(movimiento.id, datos) : await crearTransaccion(datos);
      cerrar();
      onSaved(resultado);
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/movimientos");
        return;
      }
      if (fallo instanceof ErrorApi) {
        setErrorFecha(fallo.errors?.fecha?.join(" "));
        if (fallo.status === 404 || fallo.status === 409) onRefresh();
      }
      setError(mensajeErrorApi(fallo, "No se pudo guardar el movimiento."));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <dialog aria-labelledby="movement-form-title" className="finance-drawer mov-cajon" onClose={onClose} ref={dialogo}
      onCancel={(evento) => { if (enviando) evento.preventDefault(); }}>
      <div className="mov-cajon-cuerpo">
        <header className="movement-form-heading">
          <div>
            <h2 id="movement-form-title">{movimiento ? "Editar transacción" : "Nueva transacción"}</h2>
            <p>Queda en tu historial con la fecha y el autor de cada cambio.</p>
          </div>
          <button aria-label="Cerrar" autoFocus className="icon-button" disabled={enviando} onClick={cerrar} type="button"><X aria-hidden="true" size={19} /></button>
        </header>
        {catalogoError ? <FormMessage tone="error"><CircleAlert aria-hidden="true" size={18} />No pudimos cargar tus cuentas y categorías: {catalogoError}</FormMessage> :
          cuentasActivas.length === 0 ? <div className="empty-state">
            <h3>Necesitas una cuenta activa</h3>
            <p>Crea una cuenta desde la sección de cuentas antes de registrar un movimiento.</p>
            <Link className="button button-secondary" href="/cuentas?nueva=1">Ir a cuentas</Link>
          </div> : (
          <form className="movement-form" id="movement-form" noValidate onSubmit={guardar}>
            {error && <FormMessage tone="error"><CircleAlert aria-hidden="true" size={18} />{error}</FormMessage>}
            <fieldset aria-describedby={partes.length ? "tipo-hint" : undefined} className="form-fieldset">
              <legend className="visually-hidden">Tipo de movimiento</legend>
              <div className="type-choice-row">
                {(["gasto", "ingreso"] as const).map((tipo: TipoMovimiento) => (
                  <label className="type-choice" key={tipo}>
                    <input checked={valores.tipo === tipo} disabled={partes.length > 0 && valores.tipo !== tipo} name="tipo"
                      onChange={() => {
                        cambiar("tipo", tipo);
                        if (categorias.find((categoria) => categoria.id === valores.categoriaId)?.tipo !== tipo) cambiar("categoriaId", "");
                      }} type="radio" value={tipo} />
                    <span>{tipo === "gasto" ? "Gasto" : "Ingreso"}</span>
                  </label>
                ))}
              </div>
              {partes.length > 0 && <span className="field-hint" id="tipo-hint">No puedes cambiar el tipo de un movimiento con {partes.length} {partes.length === 1 ? "parte" : "partes"}.</span>}
            </fieldset>
            <div className="mov-cajon-monto">
              <Field id="monto" label="Monto" hint={partes.length > 0 ? `Este registro tiene ${partes.length} partidas. Conserva el total para que sus importes sigan cuadrando.` : undefined}>
                <div className="mov-cajon-importe">
                  <span aria-hidden="true" className="mov-simbolo">{signo}{formatearDinero("0", moneda).replace(/[\d.,]/g, "").trim()}</span>
                  <input aria-describedby={partes.length ? "monto-hint" : undefined} aria-invalid={intentos && !montoValido(valores.monto)}
                    autoComplete="off" className="text-input" id="monto" inputMode="decimal" max="999999999999999.9999" min="0.0001"
                    onChange={(evento) => cambiar("monto", evento.target.value)} placeholder="0.00" readOnly={partes.length > 0} required step="0.0001" type="number" value={valores.monto} />
                  <span aria-hidden="true" className="mov-importe-formateado">{signo}{importe}</span>
                </div>
              </Field>
            </div>
            <div className="movement-form-grid">
              <Field id="fecha" label="Fecha" error={errorFecha} hint="No puede ser futura.">
                <input aria-describedby={errorFecha ? "fecha-error" : "fecha-hint"} aria-invalid={(intentos && (!valores.fecha || valores.fecha > hoy)) || Boolean(errorFecha)}
                  className="text-input" id="fecha" max={hoy} onChange={(evento) => cambiar("fecha", evento.target.value)} required type="date" value={valores.fecha} />
              </Field>
              <Field id="cuentaId" label="Cuenta">
                <select className="text-input" id="cuentaId" onChange={(evento) => cambiar("cuentaId", evento.target.value)} required value={valores.cuentaId}>
                  {cuentasActivas.map(({ id, datos }) => <option key={id} value={id}>{datos.nombre} · {datos.moneda}</option>)}
                </select>
              </Field>
            </div>
            <Field id="descripcion" label="Descripción">
              <input autoComplete="off" className="text-input" id="descripcion" maxLength={255} onChange={(evento) => cambiar("descripcion", evento.target.value)} placeholder="Por ejemplo, compra del supermercado" value={valores.descripcion} />
            </Field>
            <Field id="comercio" label="Comercio">
              <input autoComplete="off" className="text-input" id="comercio" maxLength={150} onChange={(evento) => cambiar("comercio", evento.target.value)} placeholder="Opcional" value={valores.comercio} />
            </Field>
            <Field id="categoriaId" label="Categoría">
              <select className="text-input" id="categoriaId" onChange={(evento) => cambiar("categoriaId", evento.target.value)} value={valores.categoriaId}>
                <option value="">Sin categoría</option>
                {raices.map((raiz) => <optgroup key={raiz.id} label={raiz.nombre}>
                  <option value={raiz.id}>{raiz.nombre}</option>
                  {disponibles.filter((categoria) => categoria.categoriaPadreId === raiz.id).map(({ id, nombre }) => <option key={id} value={id}>{nombre}</option>)}
                </optgroup>)}
                {sinGrupo.map(({ id, nombre }) => <option key={id} value={id}>{nombre}</option>)}
              </select>
            </Field>
            {visibles.length > 0 && <fieldset className="form-fieldset tag-fieldset">
              <legend>Etiquetas</legend>
              <div className="tag-choice-list">{visibles.map(({ id, nombre, activa }) => (
                <label className="tag-choice" key={id}>
                  <input checked={valores.etiquetaIds.includes(id)} onChange={() => alternarEtiqueta(id)} type="checkbox" />
                  <span>#{nombre}{!activa ? " · archivada" : ""}</span>
                </label>
              ))}</div>
            </fieldset>}
            {partes.length > 0 && <section className="mov-cajon-partes" aria-label="Partes del movimiento">
              <h3>Partes del movimiento</h3>
              <ul>{partes.map(({ categoriaId, monto }, indice) => <li key={`${categoriaId}-${indice}`}>
                <span>{categorias.find((categoria) => categoria.id === categoriaId)?.nombre ?? "Categoría guardada"}</span>
                <strong>{formatearDinero(monto, moneda)}</strong>
              </li>)}</ul>
            </section>}
            {revisaDuplicado && <p className="sand-note mov-duplicado-nota"><Info aria-hidden="true" size={16} />Al guardar revisamos si ya existe uno igual.</p>}
          </form>
        )}
      </div>
      <footer className="mov-cajon-pie">
        <button className="button button-secondary" disabled={enviando} onClick={cerrar} type="button">Cancelar</button>
        {!catalogoError && cuentasActivas.length > 0 && <button className="button button-primary" disabled={enviando} form="movement-form" type="submit">
          {enviando ? "Guardando…" : movimiento ? "Guardar cambios" : "Guardar transacción"}
        </button>}
      </footer>
    </dialog>
  );
}
