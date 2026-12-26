# Guía de integración para Enmanuel · Movimientos e Inicio

La API de HU07 cubre ingresos y gastos manuales. HU16 aporta cuentas y saldos, y HU17 aporta categorías y etiquetas. Este cambio no incluye pantallas, transferencias, captura automática ni un endpoint de resumen de Inicio.

## Conectar Next.js

1. Sigue el [arranque local y las migraciones](../README.md#arranque-local). Comprueba que `GET /api/salud` devuelva `{"estado":"ok"}`. En desarrollo puedes consultar [OpenAPI](http://127.0.0.1:5080/openapi/v1.json).
2. En desarrollo, configura Next.js para reenviar `/api/:path*` a `http://127.0.0.1:5080/api/:path*`. Abre la web en `http://localhost:3000` y usa rutas relativas en el navegador. Conserva las cookies y el encabezado de origen.
3. Completa el [inicio de sesión con segundo factor](api-identidad.md#inicio-de-sesión-hu02). Comprueba la sesión con `GET /api/identidad/sesion`. La cookie es HttpOnly. El backend obtiene el titular de esa sesión.
4. En POST y PUT usa JSON, incluso al confirmar con `{}`. El navegador añade el origen. Una respuesta 204 carece de cuerpo.

## Datos de cada pantalla

| Pantalla | Consulta y comportamiento |
| --- | --- |
| Nueva transacción | Carga en paralelo [cuentas](api-cuentas.md), [categorías y etiquetas](api-catalogo.md) con GET a `/api/cuentas`, `/api/categorias` y `/api/etiquetas`. Si no hay cuentas, ofrece crear una antes de guardar. |
| Formulario | La cuenta devuelve `id`, `datos.nombre`, `datos.moneda` y `saldoActual`. Filtra categorías por `tipo` y agrúpalas según `categoriaPadreId`. Envía montos positivos, fecha local de Santo Domingo y los identificadores elegidos. |
| Movimientos | Usa el [listado paginado y sus filtros](api-transacciones.md#listado). Al cambiar filtros, vuelve a la página 1. Si `total` es 0, muestra el estado vacío. Para incluir anuladas usa `estado=todos`. |
| Detalle | Consulta `GET /api/transacciones/{id}` y `GET /api/transacciones/{id}/historial`. Para resolver nombres antiguos carga también `/api/categorias?incluirInactivas=true` y `/api/etiquetas?incluirArchivadas=true`. |
| Inicio | Usa `saldoActual` de cada cuenta. En `tarjeta_credito` y `prestamo` un saldo positivo representa deuda. Separa DOP y USD. Para los últimos movimientos pide `?estado=confirmada&pagina=1&tamano=5`. Para sumar ingresos y gastos del período recorre todas las páginas confirmadas entre `desde` y `hasta`, separando moneda y tipo. |

La fecha de operación es `AAAA-MM-DD`. Consérvala como texto al rellenar el formulario para evitar desplazarla un día. Usa `datos.fechaApertura` de la cuenta como fecha mínima en el alta y si cambia la fecha o la cuenta al editar. Las marcas de tiempo del historial se muestran en `America/Santo_Domingo`.

## Ejemplo de alta desde el navegador

El siguiente ejemplo recibe el ID de una cuenta activa y la fecha elegida. El [contrato completo](api-transacciones.md#alta-y-edición) incluye los campos opcionales y un ejemplo con partidas.

```ts
type Movimiento = {
  id: string
  estado: "confirmada" | "por_revisar" | "anulada"
  duplicadoDeId: string | null
}

async function registrarGasto(cuentaId: string, fecha: string): Promise<Movimiento> {
  const respuesta = await fetch("/api/transacciones", {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ cuentaId, fecha, tipo: "gasto", monto: 250, descripcion: "Taxi" }),
  })
  if (!respuesta.ok) {
    const problema = await respuesta.json().catch(() => ({}))
    throw Object.assign(new Error(problema.title ?? "No se pudo guardar el gasto"), {
      estadoHttp: respuesta.status,
      errores: problema.errors,
    })
  }
  return respuesta.json()
}
```

## Después de guardar

- **201 o 200 con `confirmada`**. Actualiza la lista y los saldos. Al editar con PUT envía el formulario completo, incluidas las etiquetas y partidas que quieras conservar.
- **Con `duplicadoDeId`**. Muestra un aviso y permite consultar el posible duplicado. Los dos movimientos confirmados ya cuentan en el saldo. Para descartar uno en una cuenta activa, solicita un motivo y usa POST a `/api/transacciones/{id}/anular` con `{"motivo":"Registro duplicado"}`.
- **204 al anular**. Actualiza lista, detalle, historial y saldos. Oculta las opciones de edición y confirmación de movimientos anulados. Si la edición cambia de cuenta, actualiza las dos.
- **Errores**. Con 400 muestra `errors.fecha` junto al campo de fecha si está presente, o usa `errors.transaccion`, `errors.motivo` o `title`. Con 401 vuelve al acceso. Con 403 o 415 revisa el origen y JSON. Con 404 o 409 actualiza los datos disponibles y conserva el borrador. Anular un movimiento de una cuenta archivada devuelve 409.

## Prueba manual con datos locales

Usa una cuenta corriente DOP nueva con saldo inicial de RD$1,000. Después de cada paso, consulta su saldo y el historial del movimiento correspondiente.

| Acción | Estado esperado | Saldo |
| --- | --- | ---: |
| Registrar el gasto de taxi de RD$250 | Confirmada | RD$750 |
| Repetirlo en la misma cuenta y fecha | Confirmada con aviso de posible duplicado | RD$500 |
| Anular el segundo gasto con motivo | Anulada | RD$750 |
| Cambiar el primero a RD$200 | Confirmada | RD$800 |
| Filtrar por `estado=anulada` | Aparece solo el segundo gasto | RD$800 |

El historial del segundo gasto debe mostrar la creación y la anulación. Al volver al listado sin filtros, solo aparece el primero.
