# HU17 · Categorías y etiquetas

Las rutas usan la cookie de sesión de identidad. Para POST y PUT envía JSON y un origen permitido.
El servidor determina el titular a partir de la sesión. Las respuestas llevan `Cache-Control: no-store`.

## Categorías

| Método | Ruta | Resultado |
| --- | --- | --- |
| GET | `/api/categorias` | 200 con las globales y propias activas |
| GET | `/api/categorias?incluirInactivas=true` | 200 con el catálogo visible, incluidas las bajas |
| GET | `/api/categorias/{id}` | 200 con una categoría activa |
| POST | `/api/categorias` | 201 con la categoría propia y su ruta en Location |
| PUT | `/api/categorias/{id}` | 200 con la categoría propia actualizada |
| POST | `/api/categorias/{id}/desactivar` | 204 y baja lógica |

Ejemplo de alta o edición de una raíz personalizada

```json
{
  "nombre": "Salidas",
  "tipo": "gasto",
  "categoriaPadreId": null
}
```

El tipo admite `ingreso` o `gasto`. Para crear una subcategoría, envía el identificador de una categoría
activa del mismo tipo en `categoriaPadreId`. Puede ser global o propia. PUT reemplaza los tres campos.
Omitir el padre convierte la categoría en raíz. La API rechaza los ciclos.

Cada respuesta individual agrega `id`, `esSistema`, `activa` y `reasignarAId`. Oculta las acciones de
edición y desactivación cuando `esSistema` sea verdadero. El catálogo global inicial incluye las familias
de gastos del prototipo, sus subcategorías y dos opciones de ingreso (Salario e Ingresos adicionales).

Antes de desactivar una categoría, mueve o desactiva sus hijas activas. Envía `{}` o el siguiente cuerpo
con el identificador real de otra categoría activa del mismo tipo.

```json
{ "reasignarAId": "17000000-0000-4000-8000-000000000001" }
```

Con destino, las transacciones no anuladas y sus partidas activas se reasignan dentro de la misma operación.
Sin destino, los movimientos conservan la referencia histórica. Una categoría en uso no puede cambiar de tipo. Repetir la desactivación
con el mismo destino devuelve 204 sin otra entrada en el historial. Cambiar ese destino devuelve 409.

## Etiquetas

| Método | Ruta | Resultado |
| --- | --- | --- |
| GET | `/api/etiquetas` | 200 con las etiquetas activas del titular |
| GET | `/api/etiquetas?incluirArchivadas=true` | 200 con activas y archivadas |
| GET | `/api/etiquetas/{id}` | 200 con una etiqueta activa |
| POST | `/api/etiquetas` | 201 con la etiqueta y su ruta en Location |
| PUT | `/api/etiquetas/{id}` | 200 con la etiqueta renombrada |
| POST | `/api/etiquetas/{id}/archivar` | 204, incluso si ya estaba archivada |

Para crear o renombrar envía `{"nombre":"trabajo"}`. Para archivar envía `{}`.
Cada etiqueta devuelve `id`, `nombre` y `activa`. El nombre es único por titular incluso tras el archivo.
La comparación distingue mayúsculas y minúsculas.

## Validación y errores

Ambos recursos recortan espacios exteriores y admiten nombres de 1 a 80 caracteres sin controles.
Cada alta, cambio efectivo o baja queda registrado en la misma transacción que el cambio de datos.

- 400 si falla la validación del nombre o del tipo.
- 401 sin sesión, 403 por origen no permitido, 415 por contenido distinto de JSON en escrituras.
- 404 si el recurso no es visible, está dado de baja al consultar o editar, o se intenta modificar una categoría global.
- 409 si la jerarquía o el destino son incompatibles, o el nombre de etiqueta está ocupado.
