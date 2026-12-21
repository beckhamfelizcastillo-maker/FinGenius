"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowDownLeft, ArrowRight, ArrowUpRight, CircleAlert, WalletCards } from "lucide-react";
import {
  cargarResumen,
  ErrorApi,
  esCuentaDeuda,
  formatearDinero,
  formatearFecha,
  negarDinero,
  nombreMovimiento,
  nombresTipoCuenta,
  sumarDinero,
} from "@/app/lib/finanzas-api";
import type { Resumen, Moneda } from "@/app/lib/finanzas-api";

const monedas: Moneda[] = ["DOP", "USD"];

function MonedaLista({ moneda, valores }: { moneda: Moneda; valores: Record<Moneda, string> }) {
  return <span>{formatearDinero(valores[moneda], moneda)}</span>;
}

function EstadoCargando() {
  return (
    <section aria-busy="true" aria-label="Cargando resumen financiero" className="dashboard-loading">
      <span className="loading-mark" aria-hidden="true" />
      <p>Preparando tu resumen…</p>
    </section>
  );
}

export function SummaryDashboard() {
  const router = useRouter();
  const [resumen, setResumen] = useState<Resumen | null>(null);
  const [error, setError] = useState<ErrorApi | Error | null>(null);
  const [cargando, setCargando] = useState(true);

  useEffect(() => {
    const control = new AbortController();
    cargarResumen(control.signal)
      .then(setResumen)
      .catch((fallo: unknown) => {
        if (fallo instanceof Error && fallo.name === "AbortError") return;
        if (fallo instanceof ErrorApi && fallo.status === 401) {
          router.replace("/iniciar-sesion?retorno=/inicio");
          return;
        }
        setError(fallo instanceof Error ? fallo : new Error("No se pudo cargar el resumen."));
      })
      .finally(() => {
        if (!control.signal.aborted) setCargando(false);
      });
    return () => control.abort();
  }, [router]);

  if (cargando) return <EstadoCargando />;
  if (error || !resumen) {
    return (
      <section className="page-error" role="alert">
        <CircleAlert aria-hidden="true" size={21} />
        <div><strong>No pudimos cargar tu resumen.</strong><p>{error?.message ?? "Inténtalo de nuevo."}</p></div>
        <button className="button button-secondary" onClick={() => window.location.reload()} type="button">Volver a intentar</button>
      </section>
    );
  }

  const saldos = Object.fromEntries(monedas.map((moneda) => [
    moneda,
    sumarDinero(...resumen.cuentas
      .filter((cuenta) => cuenta.datos.moneda === moneda)
      .map((cuenta) => esCuentaDeuda(cuenta.datos.tipo) ? negarDinero(cuenta.saldoActual) : cuenta.saldoActual)),
  ])) as Record<Moneda, string>;
  const ingresos = Object.fromEntries(monedas.map((moneda) => [moneda, resumen.totales[moneda].ingresos])) as Record<Moneda, string>;
  const gastos = Object.fromEntries(monedas.map((moneda) => [moneda, resumen.totales[moneda].gastos])) as Record<Moneda, string>;
  const periodo = new Intl.DateTimeFormat("es-DO", { month: "long", year: "numeric", timeZone: "America/Santo_Domingo" })
    .format(new Date(`${resumen.periodo.desde}T12:00:00-04:00`));

  return (
    <div className="dashboard-page">
      <header className="finance-page-heading dashboard-heading">
        <div>
          <p className="eyebrow">TU DINERO, EN PERSPECTIVA</p>
          <h1>Un resumen claro.</h1>
          <p className="page-lead">Aquí tienes el pulso de tus cuentas y tus movimientos de {periodo}.</p>
        </div>
        <Link className="button button-primary" href="/movimientos?nuevo=1">
          <ArrowUpRight aria-hidden="true" size={18} /> Nuevo movimiento
        </Link>
      </header>

      <section aria-label="Saldo actual por moneda" className="balance-grid">
        {monedas.map((moneda) => {
          const cuentasMoneda = resumen.cuentas.filter((cuenta) => cuenta.datos.moneda === moneda);
          const tieneDeuda = cuentasMoneda.some((cuenta) => esCuentaDeuda(cuenta.datos.tipo));
          return (
            <article className={`balance-card${moneda === "USD" ? " balance-card-usd" : ""}`} key={moneda}>
              <div className="balance-card-top"><span>Saldo disponible</span><span aria-hidden="true" className="balance-icon"><WalletCards size={20} /></span></div>
              <p className="balance-value">{formatearDinero(saldos[moneda], moneda)}</p>
              <p className="balance-note">{cuentasMoneda.length} {cuentasMoneda.length === 1 ? "cuenta" : "cuentas"} en {moneda}{tieneDeuda ? " (descuenta deuda)" : ""}</p>
            </article>
          );
        })}
      </section>

      <section aria-label={`Ingresos y gastos de ${periodo}`} className="period-grid">
        <article className="period-card">
          <div className="period-card-head"><span className="period-icon income"><ArrowDownLeft aria-hidden="true" size={17} /></span><span>Ingresos del período</span></div>
          <div className="period-amounts">{monedas.map((moneda) => <div key={moneda}><small>{moneda}</small><strong><MonedaLista moneda={moneda} valores={ingresos} /></strong></div>)}</div>
        </article>
        <article className="period-card">
          <div className="period-card-head"><span className="period-icon expense"><ArrowUpRight aria-hidden="true" size={17} /></span><span>Gastos del período</span></div>
          <div className="period-amounts">{monedas.map((moneda) => <div key={moneda}><small>{moneda}</small><strong><MonedaLista moneda={moneda} valores={gastos} /></strong></div>)}</div>
        </article>
      </section>

      {resumen.cuentas.length > 0 ? (
        <section aria-labelledby="accounts-summary-title" className="recent-section">
          <div className="section-heading">
            <div><p className="eyebrow">CUENTAS ACTIVAS</p><h2 id="accounts-summary-title">Tus cuentas</h2></div>
            <Link className="inline-link" href="/cuentas">Gestionar cuentas <ArrowRight aria-hidden="true" size={16} /></Link>
          </div>
          <div className="table-scroll">
            <table className="movement-table recent-table">
              <caption className="visually-hidden">Cuentas activas con su saldo o deuda actual</caption>
              <thead><tr><th scope="col">Cuenta</th><th scope="col">Tipo</th><th scope="col">Moneda</th><th scope="col">Saldo / Deuda</th></tr></thead>
              <tbody>
                {resumen.cuentas.map((cuenta) => {
                  const deuda = esCuentaDeuda(cuenta.datos.tipo);
                  return (
                    <tr key={cuenta.id}>
                      <td><span><strong>{cuenta.datos.nombre}</strong>{cuenta.datos.ultimosCuatro ? <small>•••• {cuenta.datos.ultimosCuatro}</small> : null}</span></td>
                      <td>{nombresTipoCuenta[cuenta.datos.tipo]}</td>
                      <td>{cuenta.datos.moneda}</td>
                      <td className={`amount-cell${deuda ? " gasto" : " ingreso"}`}>
                        <small>{deuda ? "Deuda" : "Saldo"}</small>
                        {formatearDinero(cuenta.saldoActual, cuenta.datos.moneda)}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>
      ) : null}

      <section aria-labelledby="recent-title" className="recent-section">
        <div className="section-heading">
          <div><p className="eyebrow">ACTIVIDAD</p><h2 id="recent-title">Movimientos recientes</h2></div>
          <Link className="inline-link" href="/movimientos">Ver todos <ArrowRight aria-hidden="true" size={16} /></Link>
        </div>
        {resumen.recientes.length === 0 ? (
          <div className="empty-state recent-empty"><span aria-hidden="true" className="empty-icon"><WalletCards size={23} /></span><h3>Tu actividad empieza aquí</h3><p>Cuando registres un movimiento, lo verás en este resumen.</p><Link className="button button-secondary" href="/movimientos?nuevo=1">Registrar movimiento</Link></div>
        ) : (
          <div className="table-scroll">
            <table className="movement-table recent-table">
              <caption className="visually-hidden">Los cinco movimientos confirmados más recientes</caption>
              <thead><tr><th scope="col">Movimiento</th><th scope="col">Cuenta</th><th scope="col">Fecha</th><th scope="col">Importe</th></tr></thead>
              <tbody>
                {resumen.recientes.map((movimiento) => (
                  <tr key={movimiento.id}>
                    <td><span aria-hidden="true" className={`movement-mark ${movimiento.tipo}`}>
                      {movimiento.tipo === "ingreso" ? <ArrowDownLeft size={17} /> : <ArrowUpRight size={17} />}
                    </span><span><strong>{nombreMovimiento(movimiento)}</strong><small>{movimiento.tipo === "ingreso" ? "Ingreso" : "Gasto"}</small></span></td>
                    <td>{movimiento.cuenta}<small>{movimiento.moneda}</small></td>
                    <td>{formatearFecha(movimiento.fecha)}</td>
                    <td className={`amount-cell ${movimiento.tipo}`}>{movimiento.tipo === "ingreso" ? "+" : "−"}{formatearDinero(movimiento.monto, movimiento.moneda)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
