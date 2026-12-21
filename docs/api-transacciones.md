# HU07 · API de transacciones

Usa la sesión de identidad con `credentials: "include"`. Para POST y PUT envía JSON desde el origen permitido.
Las fechas de operación son días de Santo Domingo en formato `AAAA-MM-DD`. Las marcas de confirmación e historial son UTC.

| Método | Ruta | Éxito |
| --- | --- | --- |
| POST | `/api/transacciones` | 201 con el movimiento y su ruta en Location |
| GET | `/api/transacciones` | 200 con lista paginada |
| GET | `/api/transacciones/{id}` | 200 con el detalle, incluso después de anular |
| PUT | `/api/transacciones/{id}` | 200 con el movimiento reemplazado |
| POST | `/api/transacciones/{id}/confirmar` | 200 con el movimiento confirmado |
| POST | `/api/transacciones/{id}/anular` | 204 sin cuerpo |
| GET | `/api/transacciones/{id}/historial` | 200 con los cambios en orden cronológico |

## Alta y edición

Obtén los identificadores de [cuentas](api-cuentas.md) y del [catálogo](api-catalogo.md).
Sustituye los UUID de ejemplo por identificadores de la sesión actual.

```json
{
  "cuentaId": "eeeeeeee-1111-4444-8888-aaaaaaaaaaaa",
  "tipo": "gasto",
  "monto": 1450,
  "fecha": "2026-01-15",
  "descripcion": "Compra semanal",
  "comercio": "Supermercado Nacional",
  "categoriaId": "17000000-0000-4000-8000-000000000001",
  "etiquetaIds": ["eeeeeeee-1111-4444-8888-bbbbbbbbbbbb"],
  "partes": [
    { "categoriaId": "17000000-0000-4000-8000-000000000010", "monto": 1200 },
    { "categoriaId": "17000000-0000-4000-8000-000000000014", "monto": 250 }
  ]
}
```

- Son obligatorios `cuentaId`, `tipo` (`ingreso` o `gasto`), `monto` positivo y `fecha` no futura.
- La fecha puede coincidir con `fechaApertura` de la cuenta o ser posterior. Al editar, esta regla se aplica si cambia la fecha o la cuenta.
- El monto admite 15 enteros y 4 decimales. La cuenta determina la moneda. Muestra el signo según el tipo.
- Si se incluyen partidas, deben ser positivas, tener categoría y sumar el total. Solo el total afecta al saldo.
- PUT reemplaza el formulario. Omitir categorías, etiquetas o partidas las desvincula del movimiento. Sus cambios quedan en el historial.
- Se puede cambiar de cuenta al editar. El importe enviado se interpreta en la moneda de destino sin conversión automática.
- Los identificadores de etiquetas no se repiten. Puedes conservar una etiqueta archivada vinculada previamente.
- Las categorías deben estar activas y ser del mismo tipo. Si una categoría se desactivó sin destino, elige otra o quítala al editar.

La respuesta incluye los campos del formulario y además `id`, `cuenta` (nombre), `moneda`, `estado`, `origen`
(`manual`), `duplicadoDeId`, `confirmadaEn` y `motivoAnulacion`.

## Duplicados, saldos e historial

Un registro manual se guarda como `confirmada` tanto al crear como al editar y cuenta en el saldo.
Si coincide con otro movimiento no anulado de la misma cuenta y monto a dos días o menos de distancia,
`duplicadoDeId` identifica el posible duplicado como aviso. Para anularlo envía
`{"motivo":"Registro duplicado"}`. La anulación exige un motivo de 1 a 500 caracteres.
`por_revisar` y el endpoint de confirmación quedan disponibles para los movimientos pendientes.

Solo las transacciones confirmadas afectan el saldo. Al cambiar monto, fecha o cuenta se comprueban de nuevo los duplicados.
Las anuladas quedan en el historial y ya no admiten edición ni confirmación. En una cuenta activa, repetir la anulación conserva el primer motivo.
El historial devuelve una lista con `autorId`, `fecha`, `accion` y `cambio` con las versiones `anterior` y `actual`.
Al crear, `anterior` vale null. Archivar una cuenta conserva la consulta de sus movimientos.

## Listado

```http
GET /api/transacciones?desde=2026-01-01&hasta=2026-01-31&tipo=gasto&estado=confirmada&buscar=super&pagina=1&tamano=25
```

| Parámetro opcional | Uso |
| --- | --- |
| `desde`, `hasta` | Fechas inclusivas |
| `cuentaId`, `categoriaId`, `etiquetaId` | UUID. La categoría también busca en partidas activas |
| `tipo` | `ingreso` o `gasto` |
| `estado` | `confirmada`, `por_revisar`, `anulada` o `todos`. Al omitirlo se ocultan las anuladas |
| `buscar` | Texto en descripción o comercio sin distinguir mayúsculas |
| `pagina`, `tamano` | Desde 1. Por defecto 1 y 25. Máximo 100 por página |

La respuesta contiene `elementos`, `total`, `pagina` y `tamano`. El orden es por fecha descendente y luego por UUID.
El total y los elementos corresponden al mismo instante de consulta. Los cambios posteriores pueden afectar la siguiente página.
Para mostrar «Cargar más», comprueba si `pagina * tamano < total`.

## Errores

- 400 si fallan el formulario, el motivo o los filtros.
- 400 con `errors.fecha` si la fecha es anterior a la de apertura al crear o al cambiar de fecha o cuenta.
- 401 sin sesión, 403 por origen no permitido, 415 si falta contenido JSON en una escritura.
- 404 si el movimiento no existe o no pertenece al titular, o la cuenta de destino no está disponible.
- 409 para referencias de catálogo incompatibles o cambios que el estado del movimiento o de la cuenta impide, incluida la anulación en una cuenta archivada.
