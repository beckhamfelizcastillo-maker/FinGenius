# Informe de pruebas · HU06 y HU07

## Alcance

Se verificaron las pantallas web de Inicio y Movimientos en `apps/web`, incluyendo lectura de cuentas y catálogos, filtros paginados, creación, detección de posibles duplicados, confirmación, anulación lógica e historial. Los importes se conservan como decimales en el cliente y se presentan por separado para DOP y USD.

## Casos cubiertos

| Caso | Resultado esperado | Comprobación |
|---|---|---|
| HU06: saldos y actividad reciente | Saldo por cuenta y moneda, ingresos/gastos del mes y cinco movimientos confirmados | Inicio con datos de prueba DOP/USD |
| HU07: filtros | Búsqueda por texto y filtros por fecha, tipo, estado, cuenta, categoría y etiqueta | La lista usa los parámetros del endpoint y vuelve a la primera página |
| HU07: paginación | Avanzar por resultados de más de 25 elementos | Controles anterior/siguiente y rango de resultados |
| HU07: alta | Registrar importe, fecha, cuenta, tipo y datos opcionales | Respuesta confirmada o pendiente de revisión si coincide con un movimiento existente |
| HU07: duplicado | Confirmar el movimiento pendiente y consultar su historial | La confirmación queda reflejada en el estado y la trazabilidad |
| HU07: baja lógica | Pedir confirmación y motivo, anular y conservar el registro | El movimiento sale de la vista activa; no se elimina físicamente |
| HU07: precisión decimal | Enviar y mostrar un monto grande con cuatro decimales | El cuerpo HTTP conserva los dígitos y la vista redondea a dos decimales para mostrar |
| Accesibilidad y escritorio | Teclado, etiquetas y WCAG 2.2 AA en 1440 px; sin desbordamiento horizontal a 1280 px | axe-core y comprobación de ancho de documento |

## Ejecución local

- `pnpm lint`: correcto.
- `pnpm exec tsc --noEmit --incremental false`: correcto.
- `pnpm build`: correcto con Next.js 16.5.3.
- `pnpm test:e2e --workers=1`: 18 de 18 pruebas correctas: 6 en Chrome, 6 en Edge y 6 en Firefox. Las comprobaciones axe no encontraron infracciones en Inicio ni Movimientos.
- `dotnet build FinGenius.slnx -c Release`: correcto; cero advertencias y cero errores con .NET SDK 10.0.405.
- `dotnet format FinGenius.slnx --verify-no-changes --no-restore`: correcto.
- `dotnet test FinGenius.slnx -c Release --no-build`: 237 de 237 pruebas correctas (80 unitarias y 157 de integración, incluidas las que usan PostgreSQL con Testcontainers).

## Datos y límites de verificación

Los datos de Playwright están en `apps/web/tests/fixtures/datos-prueba.ts`; son sintéticos y usan la fecha actual de `America/Santo_Domingo`. `api-finanzas.ts` intercepta las rutas HTTP durante las pruebas de navegador. La API sí quedó cubierta por los 157 tests de integración, incluidos los escenarios de PostgreSQL con Testcontainers.

Las pantallas requieren una sesión autenticada y se conectan mediante la cookie de la API. Playwright verifica las pantallas con respuestas simuladas y no cubre el flujo completo de inicio de sesión del navegador; la integración de las pantallas de acceso existentes queda fuera del alcance de HU06/HU07.
