# Plan: base técnica e identidad

Parte de `requisitos-identidad.md` y `analisis-identidad.md`. Si se contradicen, manda este documento.

## Decisiones

| Tema | Decisión |
|---|---|
| Estados de usuario | `pendiente_correo` → `pendiente_mfa` → `activo`; además `desactivado`. El bloqueo se representa con `bloqueado_en`. |
| Contraseña | Mínimo 12 (configurable), un número y un carácter especial. Pendiente de confirmar con el equipo. |
| Verificación del correo | Código de 6 dígitos, vence en 10 minutos. Se guarda como HMAC con contexto del desafío. |
| Bloqueo | Tres fallos consecutivos; lo quita soporte. Recuperar la contraseña no desbloquea. |
| Repetición de TOTP | Sin columna nueva: se inserta en `token_acceso` un registro `totp_usado` cuyo `token_hash` único deriva de usuario y paso. La restricción única impide el doble uso, también en paralelo. |
| Intentos del código de correo | Sin columna nueva: cada fallo inserta un registro `correo_fallo` en `token_acceso`; cinco fallos invalidan el código. |
| Dispositivo de confianza | `sesion.confiable_hasta` y cookie protegida con `version_credencial`. Omite el MFA, nunca el primer factor. |
| Google | Se identifica por `sujeto_google`. Nunca se une automáticamente a una cuenta local con el mismo correo. |
| Desbloqueo por soporte | Caso de uso con auditoría. Sin endpoint público hasta que exista el módulo de administración. |
| Roles de PostgreSQL | `fingenius_migrador` es dueño de `public`. Los datos de negocio usan `fingenius_app` sin DELETE. `fingenius_trabajos` es dueño solo de `hangfire` y carece de acceso a las tablas de `public`. |
| Argumentos de trabajos | Solo identificadores. El Worker genera el secreto, guarda su hash y lo envía. Nunca se encolan correos, códigos, tokens ni enlaces. |

`auditoria.administrador_id` queda sin clave foránea hasta incorporar la tabla `administrador` en su módulo. `actor_usuario_id` y `usuario_afectado_id` referencian `usuario.id`.

## Tareas

Base técnica:

- **B1.** Solución, capas, SDK fijado, API mínima, Docker Compose, pipeline y pruebas de arquitectura.
- **B2.** EF Core, esquema de identidad, restricciones, roles y pruebas con Testcontainers.
- **B3.** Worker con Hangfire y envío de correo por SMTP local.

Identidad:

- **I1.** Registro y verificación del correo.
- **I2.** Configuración de TOTP y códigos de respaldo.
- **I3.** Inicio de sesión, desafío MFA, sesión y cierre por inactividad.
- **I4.** Dispositivo de confianza y avisos.
- **I5.** Bloqueo, desbloqueo y auditoría.
- **I6.** Recuperación de contraseña.
- **I7.** Google.

Cada tarea compila sin advertencias, incluye sus pruebas y pasa por tres manos: Codex programa, Antigravity corrige y
Claude revisa y ejecuta las pruebas.
