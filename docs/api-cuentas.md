# HU16 · Cuentas financieras

La API usa la cookie de sesión de identidad. El titular sale de la sesión. Envía las credenciales en cada
petición y, para POST y PUT, un origen permitido y contenido JSON. Para archivar envía `{}`.

| Método | Ruta | Éxito |
| --- | --- | --- |
| GET | `/api/cuentas` | 200 con las cuentas activas ordenadas por nombre |
| GET | `/api/cuentas?incluirArchivadas=true` | 200 con activas y archivadas del titular |
| GET | `/api/cuentas/{id}` | 200 con la cuenta activa |
| POST | `/api/cuentas` | 201 con la cuenta y su ruta en Location |
| PUT | `/api/cuentas/{id}` | 200 con la cuenta actualizada |
| POST | `/api/cuentas/{id}/archivar` | 204 incluso si ya estaba archivada |

## Crear o reemplazar datos

```json
{
  "nombre": "Nómina",
  "tipo": "corriente",
  "moneda": "DOP",
  "saldoInicial": 12500.50,
  "fechaApertura": "2026-12-01",
  "institucion": "Banco de ejemplo",
  "ultimosCuatro": "0123"
}
```

Los cinco primeros campos son obligatorios. La moneda admite `DOP` y `USD`.
Se admiten los tipos `corriente`, `ahorro`, `efectivo`, `billetera_digital`, `tarjeta_credito` y `prestamo`.
Los importes admiten hasta 15 dígitos enteros y 4 decimales. Se permiten saldos iniciales negativos.
Solo se permite cambiar de moneda si la cuenta no tiene movimientos asociados, incluidos los anulados.
Si se cambia `fechaApertura`, puede coincidir con la fecha del primer movimiento no anulado o ser anterior.
PUT reemplaza los datos y pone en null los opcionales omitidos.

Otros campos opcionales son `diaCorte` y `diaPago` (1–31), `pagoMinimo` y `limiteCredito` (no negativos)
y `cuotasPactadas` (entero positivo). Envía solo los últimos cuatro dígitos, nunca el número completo, CVV o vencimiento.

## Respuesta y errores

Cada cuenta devuelve `id`, `estado` (`activa` o `archivada`), `datos` (los campos del formulario)
y `saldoActual`. En `tarjeta_credito` y `prestamo`, `saldoInicial` y `saldoActual` representan deuda.
Un importe positivo es deuda pendiente. Los gastos confirmados la aumentan y los ingresos confirmados la reducen.
En los demás tipos, el saldo actual suma al inicial los ingresos confirmados y resta los gastos confirmados.

- 400 si los datos son inválidos. El formulario puede consultar `errors.saldoInicial` o `errors.cuenta`.
- 401 sin sesión, 403 si el origen no está permitido y 415 si falta contenido JSON en una escritura.
- 404 para cuentas ajenas, inexistentes o archivadas en la consulta individual y edición.
- 409 al superar 15 cuentas activas del plan gratuito, cambiar de moneda con movimientos, cambiar la fecha de apertura
  a una posterior al primer movimiento no anulado o editar en paralelo.

Archivar libera un cupo. La fila permanece en PostgreSQL y el historial de creación, cambios y archivo
se conserva en `registro_historial`. La aplicación solo puede insertar en esa tabla.
