# Reglas para agentes

Lee `docs/plan-identidad.md` y `docs/requisitos-identidad.md` antes de cambiar código.

- Haz solo la tarea pedida. No adelantes tareas futuras ni crees código sin uso.
- Trabaja únicamente dentro de este repositorio. No hagas commit, push ni cambies de rama.
- Arquitectura limpia: `Domain` sin dependencias; `Application` → `Domain`; `Infrastructure` → `Application`;
  `Api` y `Worker` componen.
- Nombres de dominio en español y PascalCase. Tablas y columnas en `snake_case`.
- `Nullable` activo y advertencias como errores. No desactives advertencias ni pruebas para que algo pase.
- `async` con `CancellationToken`. Fechas en UTC mediante `TimeProvider`. Montos en `decimal`.
- Ningún secreto en el repositorio ni en los logs. Nada se borra: baja lógica.
- Versiones de paquetes centralizadas en `Directory.Packages.props`, exactas y estables.
- No afirmes que algo funciona si no lo ejecutaste; di qué no pudiste comprobar.
