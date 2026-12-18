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

## Diseño de I1: registro y verificación del correo

Rutas bajo `/api/identidad`:

| Ruta | Entrada | Respuesta |
|---|---|---|
| `POST /registro` | nombre, correo, contraseña, confirmación, aceptaTerminos, versionTerminos | `202` con `desafioId`; `400`; `429` |
| `POST /correo/reenviar` | correo | `202` con `desafioId`; `400`; `429` |
| `POST /correo/verificar` | desafioId, código | `204`; `400` si es inválido, usado o vencido, sin decir cuál; `429` |

- **Sin revelar cuentas.** Registro y reenvío responden lo mismo, con la misma forma y un trabajo de cómputo parecido,
  exista o no el correo. La contraseña se procesa siempre. Si la cuenta ya está activa, su dueño recibe un aviso por correo.
- **Cuenta ajena a medio registrar.** Si el correo está en `pendiente_correo`, un registro nuevo reemplaza nombre,
  contraseña y términos e invalida los códigos anteriores. El código solo sirve con el `desafioId` del navegador que lo
  pidió. Así, quien registre primero un correo ajeno no puede hacer que el dueño active una cuenta con otra contraseña.
- **Código.** Seis dígitos de un generador criptográfico, válido 10 minutos y de un solo uso. Se guarda como HMAC-SHA256
  con clave del servidor y contexto (tipo, usuario, desafío). El desafío es el `id` del registro en `token_acceso`.
- **Envío.** La API encola usuario y desafío; el Worker genera el código, guarda el HMAC y envía el correo. Si se
  reintenta, genera otro código para el mismo desafío. Un desafío reemplazado no envía nada.
- **Intentos.** Cinco fallos (`correo_fallo`) invalidan el código. Se bloquea la fila del usuario durante la comprobación
  para que las peticiones simultáneas no superen el límite ni usen dos veces el código.
- **Contraseña.** PBKDF2-HMAC-SHA256 con 600 000 iteraciones, sal de 16 bytes y formato versionado. De 12 (configurable)
  a 128 caracteres, con un número y un carácter especial.
- **Al verificar:** se guarda `verificado_en`, el usuario pasa a `pendiente_mfa` y se audita. No se abre sesión.

Pendiente de decidir: comprobar las contraseñas contra listas filtradas exige un servicio externo o una lista local.
