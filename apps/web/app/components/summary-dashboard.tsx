"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { CalendarDays, Check, CircleAlert, Plus } from "lucide-react";
import { useNombreUsuario } from "@/app/components/finance-shell";
import {
  cargarResumen, ErrorApi, esCuentaDeuda, formatearDinero, formatearFecha, negarDinero, sumarDinero,
} from "@/app/lib/finanzas-api";
import type { Cuenta, Moneda, Resumen, Transaccion } from "@/app/lib/finanzas-api";
import "@/app/inicio.css";

const zona = "America/Santo_Domingo";
const fechaLarga = new Intl.DateTimeFormat("es-DO", { weekday: "long", day: "numeric", month: "long", timeZone: zona });
const mesCorto = new Intl.DateTimeFormat("es-DO", { month: "short", timeZone: zona });
const mesLargo = new Intl.DateTimeFormat("es-DO", { month: "long", year: "numeric", timeZone: zona });
const colores = ["#0b3b66", "#2075b7", "#4f8ec5", "#9bbfe0", "#1f7a50", "#b8322a", "#e3ded4"];

const fechaLocal = (fecha: string) => new Date(`${fecha}T12:00:00-04:00`);
const diaCompleto = (fecha: string) => fechaLarga.format(fechaLocal(fecha)).replace(",", "");
const iso = (fecha: Date) => fecha.toISOString().slice(0, 10);
const abreviar = (monto: number) => Math.abs(monto) >= 1e6 ? `${(monto / 1e6).toFixed(1)}M` : Math.abs(monto) >= 1000 ? `${Math.round(monto / 1000)}k` : String(Math.round(monto));
const conSigno = ({ tipo, monto }: Transaccion) => tipo === "gasto" ? negarDinero(monto) : monto;
const esPositivo = (monto: string) => !monto.startsWith("-") && /[1-9]/.test(monto);
const saldoNeto = (cuenta: Cuenta) => esCuentaDeuda(cuenta.datos.tipo) ? negarDinero(cuenta.saldoActual) : cuenta.saldoActual;

function calcularMeses(resumen: Resumen, moneda: Moneda, cuentas: Cuenta[]) {
  const [anio, mes] = resumen.periodo.desde.split("-").map(Number);
  const movimientos = resumen.confirmadas.filter((movimiento) => movimiento.moneda === moneda);
  const porCuenta = new Map<string, Transaccion[]>();
  for (const movimiento of movimientos) {
    const grupo = porCuenta.get(movimiento.cuentaId) ?? [];
    grupo.push(movimiento);
    porCuenta.set(movimiento.cuentaId, grupo);
  }

  return Array.from({ length: 6 }, (_, indice) => {
    const fecha = iso(new Date(Date.UTC(anio, mes - 1 + indice, 1)));
    const cierre = indice === 5 ? resumen.periodo.hasta : iso(new Date(Date.UTC(anio, mes + indice, 0)));
    const delMes = movimientos.filter((movimiento) => movimiento.fecha >= fecha && movimiento.fecha <= cierre);
    const patrimonio = sumarDinero(...cuentas.filter((cuenta) => cuenta.datos.fechaApertura <= cierre).map((cuenta) => {
      const posteriores = porCuenta.get(cuenta.id)?.filter((movimiento) => movimiento.fecha > cierre) ?? [];
      return posteriores.reduce((saldo, movimiento) => sumarDinero(saldo, negarDinero(conSigno(movimiento))), saldoNeto(cuenta));
    }));

    return {
      fecha, cierre, patrimonio,
      etiqueta: mesCorto.format(fechaLocal(fecha)).slice(0, 3),
      ingresos: delMes.reduce((total, movimiento) => movimiento.tipo === "ingreso" ? sumarDinero(total, movimiento.monto) : total, "0"),
      gastos: delMes.reduce((total, movimiento) => movimiento.tipo === "gasto" ? sumarDinero(total, movimiento.monto) : total, "0"),
    };
  });
}

type Meses = ReturnType<typeof calcularMeses>;

function Evolucion({ meses, moneda }: { meses: Meses; moneda: Moneda }) {
  const montos = meses.map((mes) => Number(mes.patrimonio));
  const minimo = Math.min(...montos);
  const rango = Math.max(...montos) - minimo;
  const puntos = montos.map((monto, indice) => [4 + indice * 94, rango ? 130 - ((monto - minimo) / rango) * 108 : 78]);
  const linea = puntos.map((punto) => punto.join(",")).join(" ");
  const [ultimoX, ultimoY] = puntos[puntos.length - 1];
  return (
    <div className="inicio-evolucion">
      <h2>Evolución del patrimonio</h2>
      <svg viewBox="0 0 520 152" role="img" aria-label={meses.map(({ cierre, patrimonio }) => `${formatearFecha(cierre)}: ${formatearDinero(patrimonio, moneda)}`).join("; ")}>
        <defs><linearGradient id="inicio-area" x2="0" y2="1"><stop stopColor="#75a6d3" stopOpacity=".3" /><stop offset="1" stopColor="#75a6d3" stopOpacity="0" /></linearGradient></defs>
        {[22, 76, 130].map((y) => <g key={y}>
          <line x1="4" x2="474" y1={y} y2={y} stroke="#c0d7ed" strokeOpacity=".28" strokeDasharray="4 4" />
          {rango > 0 && <text fill="#c0d7ed" fontSize="12" x="486" y={y + 4}>{abreviar(minimo + (130 - y) / 108 * rango)}</text>}
        </g>)}
        <polygon fill="url(#inicio-area)" points={`4,151 ${linea} ${ultimoX},151`} />
        <polyline fill="none" points={linea} stroke="white" strokeWidth="2.5" strokeLinejoin="round" />
        <circle cx={ultimoX} cy={ultimoY} r="5" fill="#ff9326" stroke="white" strokeWidth="2" />
      </svg>
      <div aria-hidden="true" className="inicio-meses">{meses.map(({ fecha, etiqueta }) => <span key={fecha}>{etiqueta}</span>)}</div>
    </div>
  );
}

function Barras({ meses, moneda }: { meses: Meses; moneda: Moneda }) {
  const maximo = Math.max(...meses.flatMap((mes) => [Number(mes.ingresos), Number(mes.gastos)]), 1);
  const escala = (monto: string) => Number(monto) / maximo * 216;
  return (
    <section className="panel inicio-barras">
      <header className="panel-head"><div><h2>Ingresos y gastos</h2><p className="panel-lead">Últimos 6 meses · en {moneda === "DOP" ? "pesos" : "dólares"}</p></div></header>
      <svg viewBox="0 0 496 234" role="img" aria-label={meses.map(({ fecha, ingresos, gastos }) =>
        `${mesLargo.format(fechaLocal(fecha))}: ingresos ${formatearDinero(ingresos, moneda)}, gastos ${formatearDinero(gastos, moneda)}`).join("; ")}>
        {[10, 118, 226].map((y) => <g key={y}>
          <line x1="0" x2="456" y1={y} y2={y} stroke="#e3ded4" />
          <text fill="#5b6577" fontSize="12" x="464" y={y + 4}>{abreviar((226 - y) / 216 * maximo)}</text>
        </g>)}
        {meses.map(({ fecha, ingresos, gastos }, indice) => <g key={fecha} transform={`translate(${76 * indice + 13} 0)`}>
          <rect rx="6" y={226 - escala(ingresos)} width="22" height={escala(ingresos)} fill={colores[0]} />
          <rect rx="6" x="26" y={226 - escala(gastos)} width="22" height={escala(gastos)} fill={colores[1]} />
        </g>)}
      </svg>
      <div aria-hidden="true" className="inicio-meses">{meses.map(({ fecha, etiqueta }) => <span key={fecha}>{etiqueta}</span>)}</div>
      <div aria-hidden="true" className="inicio-leyenda"><span><i style={{ background: colores[0] }} />Ingresos</span><span><i style={{ background: colores[1] }} />Gastos</span></div>
    </section>
  );
}

function Dona({ movimientos, categorias, moneda }: { movimientos: Transaccion[]; categorias: Resumen["categorias"]; moneda: Moneda }) {
  const gastos = new Map<string | null, string>();
  for (const { tipo, partes, categoriaId, monto } of movimientos) {
    if (tipo !== "gasto") continue;
    for (const parte of partes.length ? partes : [{ categoriaId, monto }]) {
      gastos.set(parte.categoriaId, sumarDinero(gastos.get(parte.categoriaId) ?? "0", parte.monto));
    }
  }
  const nombres = new Map(categorias.map(({ id, nombre }) => [id, nombre]));
  const ordenados = [...gastos].sort(([, a], [, b]) => {
    const diferencia = sumarDinero(b, negarDinero(a));
    return diferencia.startsWith("-") ? -1 : esPositivo(diferencia) ? 1 : 0;
  });
  const total = ordenados.reduce((suma, [, monto]) => sumarDinero(suma, monto), "0");
  const otros = ordenados.slice(6).reduce((suma, [, monto]) => sumarDinero(suma, monto), "0");
  const filas = ordenados.slice(0, 6).map(([id, monto]) => ({ id, nombre: nombres.get(id ?? "") ?? "Sin categoría", monto }));
  if (esPositivo(otros)) filas.push({ id: "otros", nombre: "Otros", monto: otros });
  const porcentaje = (monto: string) => Number(monto) / Number(total) * 100;
  const sectores = filas.map((fila, indice) => {
    const previo = filas.slice(0, indice).reduce((suma, { monto }) => sumarDinero(suma, monto), "0");
    return { ...fila, proporcion: porcentaje(fila.monto), inicio: porcentaje(previo), color: colores[indice] };
  });
  return (
    <section className="panel inicio-gastos">
      <header className="panel-head"><div><h2>Dónde se fue el dinero</h2><p className="panel-lead">Gastos confirmados · últimos 30 días</p></div></header>
      <div className="inicio-dona">
        <svg viewBox="0 0 180 180" role="img" aria-label={`Total ${formatearDinero(total, moneda)}${sectores.map(({ nombre, monto }) => `; ${nombre}: ${formatearDinero(monto, moneda)}`).join("")}`}>
          <circle cx="90" cy="90" r="73" fill="none" stroke="#f5f3ee" strokeWidth="30" />
          {sectores.map(({ id, proporcion, inicio, color }) => <circle key={id ?? "sin-categoria"} cx="90" cy="90" r="73" pathLength="100"
            fill="none" stroke={color} strokeWidth="30" transform="rotate(-90 90 90)"
            strokeDasharray={`${sectores.length === 1 ? 100 : Math.max(0, proporcion - .45)} 100`} strokeDashoffset={-inicio} />)}
        </svg>
        <div><strong>{formatearDinero(total, moneda)}</strong><small>en gastos</small></div>
      </div>
      {sectores.length > 0 ? <ul className="inicio-categorias">
        {sectores.map(({ id, nombre, monto, color, proporcion }) => <li key={id ?? "sin-categoria"}>
          <i aria-hidden="true" style={{ background: color }} /><span>{nombre}</span><span>{formatearDinero(monto, moneda)}</span><strong>{Math.round(proporcion)} %</strong>
        </li>)}
      </ul> : <p className="panel-lead">Sin gastos confirmados en este período.</p>}
    </section>
  );
}

function proximoPago(cuentas: Cuenta[], hoy: string) {
  const [anio, mes] = hoy.split("-").map(Number);
  function fechaPago(mesCalendario: number, dia: number) {
    const ultimoDia = new Date(Date.UTC(anio, mesCalendario, 0)).getUTCDate();
    return iso(new Date(Date.UTC(anio, mesCalendario - 1, Math.min(dia, ultimoDia))));
  }
  return cuentas.flatMap((cuenta) => {
    const { tipo, diaPago } = cuenta.datos;
    if (!esCuentaDeuda(tipo) || !diaPago || !esPositivo(cuenta.saldoActual)) return [];
    const fecha = fechaPago(mes, diaPago);
    return [{ cuenta, fecha: fecha >= hoy ? fecha : fechaPago(mes + 1, diaPago) }];
  }).sort((a, b) => a.fecha.localeCompare(b.fecha))[0];
}

function Pago({ cuenta, fecha }: { cuenta: Cuenta; fecha: string }) {
  const { nombre, ultimosCuatro, moneda, pagoMinimo, limiteCredito } = cuenta.datos;
  const uso = limiteCredito && esPositivo(limiteCredito) ? Number(cuenta.saldoActual) / Number(limiteCredito) * 100 : null;
  return (
    <section className="panel inicio-pago">
      <h2><CalendarDays aria-hidden="true" size={16} />Próximo pago</h2>
      <h3>{nombre}{ultimosCuatro ? ` ··${ultimosCuatro}` : ""}</h3>
      <p className="panel-lead">Vence el {diaCompleto(fecha)}{pagoMinimo !== null ? ` · mínimo ${formatearDinero(pagoMinimo, moneda)}` : ""}</p>
      <p className="panel-amount">{formatearDinero(cuenta.saldoActual, moneda)}</p>
      {uso !== null && limiteCredito && <>
        <p className="panel-lead">de {formatearDinero(limiteCredito, moneda)} · {Math.round(uso)} % del límite</p>
        <svg width="100%" height="8" role="img" aria-label={`${Math.round(uso)} % del límite de ${formatearDinero(limiteCredito, moneda)}`}>
          <rect width="100%" height="8" rx="4" fill="#e3ded4" /><rect width={`${Math.min(100, uso)}%`} height="8" rx="4" fill="#2075b7" />
        </svg>
      </>}
    </section>
  );
}

function PrimerUso() {
  return (
    <div className="inicio-primer-uso">
      <section className="panel">
        <header className="panel-head"><div><h2>Configura tu cuenta</h2><p className="panel-lead">1 de 3 pasos</p></div></header>
        <progress aria-label="Configuración de la cuenta" max={3} value={1} />
        <ol>
          <li><span className="paso-listo"><Check aria-hidden="true" size={16} /></span><strong>Crea tu cuenta y activa la verificación en dos pasos</strong><span className="state-badge confirmada">Listo</span></li>
          <li><span className="paso-actual">2</span><strong>Agrega tus cuentas y tarjetas</strong><Link className="button button-primary" href="/cuentas?nueva=1">Agregar cuenta</Link></li>
          <li><span>3</span><strong>Registra tu primer movimiento</strong><Link className="button button-secondary" href="/movimientos?nuevo=1">Registrar movimiento</Link></li>
        </ol>
      </section>
      <section aria-label="Tu patrimonio" className="panel panel-dark inicio-vacio">
        <p className="panel-label">Tu patrimonio</p><p className="panel-amount">{formatearDinero("0", "DOP")}</p>
        <p className="panel-lead">Aparece cuando agregues tu primera cuenta o tarjeta.</p>
      </section>
    </div>
  );
}

function ResumenConCuentas({ resumen }: { resumen: Resumen }) {
  const moneda = resumen.cuentas.some((cuenta) => cuenta.datos.moneda === "DOP") ? "DOP" : "USD";
  const principales = resumen.cuentas.filter((cuenta) => cuenta.datos.moneda === moneda);
  const otras = resumen.cuentas.filter((cuenta) => cuenta.datos.moneda !== moneda);
  const activos = sumarDinero(...principales.filter((cuenta) => !esCuentaDeuda(cuenta.datos.tipo)).map((cuenta) => cuenta.saldoActual));
  const pasivos = sumarDinero(...principales.filter((cuenta) => esCuentaDeuda(cuenta.datos.tipo)).map((cuenta) => cuenta.saldoActual));
  const neto = sumarDinero(activos, negarDinero(pasivos));
  const inicio30 = fechaLocal(resumen.periodo.hasta);
  inicio30.setUTCDate(inicio30.getUTCDate() - 29);
  const desde = iso(inicio30);
  const recientes = resumen.confirmadas.filter((movimiento) => movimiento.moneda === moneda && movimiento.fecha >= desde);
  const flujo = recientes.reduce((total, movimiento) => sumarDinero(total, conSigno(movimiento)), "0");
  const meses = calcularMeses(resumen, moneda, principales);
  const pago = proximoPago(resumen.cuentas, resumen.periodo.hasta);
  return (
    <>
      <section aria-label="Patrimonio neto" className="panel panel-dark inicio-patrimonio">
        <div>
          <p className="panel-label">Patrimonio neto · al {formatearFecha(resumen.periodo.hasta)}</p>
          <p className="panel-amount inicio-neto">{formatearDinero(neto, moneda)}</p>
          <p className="panel-lead">Lo que tienes menos lo que debes.</p>
          <dl className="inicio-saldos">
            <div><dt>Activos</dt><dd>{formatearDinero(activos, moneda)}</dd></div>
            <div><dt>Pasivos</dt><dd>{formatearDinero(pasivos, moneda)}</dd></div>
            <div><dt>Flujo 30 días</dt><dd className={esPositivo(flujo) ? "flujo-positivo" : undefined}>{esPositivo(flujo) ? "+" : ""}{formatearDinero(flujo, moneda)}</dd></div>
            {otras.length > 0 && <div><dt>{moneda === "DOP" ? "En dólares" : "En pesos"}</dt><dd>{formatearDinero(sumarDinero(...otras.map(saldoNeto)), otras[0].datos.moneda)}</dd></div>}
          </dl>
        </div>
        <Evolucion meses={meses} moneda={moneda} />
      </section>
      <div className="inicio-columnas">
        <Barras meses={meses} moneda={moneda} />
        <Dona movimientos={recientes} categorias={resumen.categorias} moneda={moneda} />
        <div className="inicio-avisos">
          <section className="panel panel-dark inicio-revision" aria-label="Movimientos por revisar">
            {resumen.porRevisar > 0 ? <>
              <h2><span>{resumen.porRevisar}</span> por revisar</h2>
              <p className="panel-lead">No cuentan hasta que los confirmes.</p>
              <Link className="button button-secondary" href="/movimientos?estado=por_revisar">Revisar ahora</Link>
            </> : <><h2>Todo al día</h2><p className="panel-lead">No tienes movimientos por revisar.</p></>}
          </section>
          {pago && <Pago {...pago} />}
        </div>
      </div>
    </>
  );
}

export function SummaryDashboard() {
  const router = useRouter();
  const nombre = useNombreUsuario().trim().split(/\s+/)[0];
  const [resumen, setResumen] = useState<Resumen>();
  const [error, setError] = useState("");

  useEffect(() => {
    const control = new AbortController();
    cargarResumen(control.signal).then((datos) => {
      if (!control.signal.aborted) setResumen(datos);
    }).catch((fallo: unknown) => {
      if (control.signal.aborted) return;
      if (fallo instanceof ErrorApi && fallo.status === 401) {
        router.replace("/iniciar-sesion?retorno=/inicio");
        return;
      }
      setError(fallo instanceof Error ? fallo.message : "No se pudo cargar el resumen.");
    });
    return () => control.abort();
  }, [router]);

  if (error) return (
    <section className="page-error" role="alert">
      <CircleAlert aria-hidden="true" size={21} />
      <div><strong>No pudimos cargar tu resumen.</strong><p>{error}</p></div>
      <button className="button button-secondary" onClick={() => window.location.reload()} type="button">Volver a intentar</button>
    </section>
  );
  if (!resumen) return (
    <section aria-busy="true" aria-label="Cargando resumen financiero" className="dashboard-loading">
      <span className="loading-mark" aria-hidden="true" /><p>Preparando tu resumen…</p>
    </section>
  );

  const primerUso = resumen.cuentas.length === 0;
  return (
    <div className="inicio-page">
      <header className="finance-page-heading">
        <div>
          <h1>{primerUso ? "Bienvenido" : "Hola"}{nombre ? `, ${nombre}` : ""}</h1>
          <p className="page-lead">{primerUso ? "Tu cuenta está lista. Completa estos pasos para empezar." :
            `Así va tu dinero al ${diaCompleto(resumen.periodo.hasta)}. Los movimientos por revisar no se cuentan.`}</p>
        </div>
        <div className="finance-actions"><Link className="button button-primary" href="/movimientos?nuevo=1"><Plus aria-hidden="true" size={16} />Nueva transacción</Link></div>
      </header>
      {primerUso ? <PrimerUso /> : <ResumenConCuentas resumen={resumen} />}
    </div>
  );
}
