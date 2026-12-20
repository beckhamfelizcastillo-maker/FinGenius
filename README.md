# FinGenius Web

Frontend inicial de FinGenius basado en el prototipo incluido en `FinGenius.pdf` y en las decisiones de arquitectura del equipo.

## Qué incluye

- Landing estática con presentación del producto y movimiento suave que respeta `prefers-reduced-motion`.
- Registro, inicio de sesión, recuperación, verificación de código y configuración del segundo factor.
- Tokens visuales del sistema FinGenius y formularios con React Hook Form y Zod.
- Interfaz en español, enfocada primero en escritorio y adaptable a pantallas pequeñas.

## Ejecutar

```bash
pnpm install
pnpm dev
```

Abre `http://localhost:3000`.

## Integración pendiente

Las pantallas y validaciones de navegador están listas para conectar con la API de identidad. El repositorio todavía no contiene backend ni contrato OpenAPI; por eso el registro, acceso, verificación y recuperación muestran estados de demostración y no crean sesiones ni envían correos. Al incorporar la API, conecta estos formularios con el cliente TypeScript generado desde OpenAPI y conserva la validación del servidor como autoridad.
