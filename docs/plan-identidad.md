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
| `POST /correo/reenviar` | correo, desafioId anterior | `202` con `desafioId`; `400`; `429` |
| `POST /correo/verificar` | desafioId, código | `204`; `400` si es inválido, usado o vencido, sin decir cuál; `429` |

- **Sin revelar cuentas.** Registro y reenvío responden lo mismo, con la misma forma y un trabajo de cómputo parecido,
  exista o no el correo. La contraseña se procesa siempre. Si la cuenta ya está activa, su dueño recibe un aviso por correo.
- **Cuenta ajena a medio registrar.** Si el correo está en `pendiente_correo`, un registro nuevo reemplaza nombre,
  contraseña y términos e invalida los códigos anteriores. El código solo sirve con el `desafioId` del navegador que lo
  pidió. Así, quien registre primero un correo ajeno no puede hacer que el dueño active una cuenta con otra contraseña.
- **Código.** Seis dígitos de un generador criptográfico, válido 10 minutos y de un solo uso. Se guarda como HMAC-SHA256
  con clave del servidor y contexto (tipo, usuario, desafío). El desafío es el `id` del registro en `token_acceso`.
- **Envío.** La API encola usuario y desafío; el Worker genera el código, guarda el HMAC y envía el correo. Si se
  reintenta, genera otro código para el mismo desafío. Un desafío reemplazado antes de prepararse no envía nada;
  si el correo ya estaba saliendo puede llegar después del nuevo, pero su código ya no sirve.
- **Intentos.** Cinco fallos (`correo_fallo`) invalidan el código. Se bloquea la fila del usuario durante la comprobación
  para que las peticiones simultáneas no superen el límite ni usen dos veces el código.
- **Contraseña.** PBKDF2-HMAC-SHA256 con 600 000 iteraciones, sal de 16 bytes y formato versionado. De 12 (configurable)
  a 128 caracteres, con un número y un carácter especial.
- **Al verificar:** se guarda `verificado_en`, el usuario pasa a `pendiente_mfa` y se audita. No se abre sesión.

El navegador conserva el `desafioId` del registro y lo presenta al reenviar. Pedir un nuevo código solo con el correo permitiría al titular verificar por accidente la contraseña elegida por quien inició un registro ajeno. Sin el desafío correspondiente, el reenvío de un registro pendiente devuelve un identificador opaco y el titular puede comenzar un registro propio. Un desafío vencido puede reemplazarse si sigue siendo el último y no se consumió.

La API y el Worker necesitan la misma `Identidad:ClaveCodigos` (base64 de 32 bytes aleatorios como mínimo). Desde la raíz, ejecuta una vez este bloque en PowerShell para guardar una clave local en ambos almacenes de secretos. Cambiarla invalida los códigos emitidos con la clave anterior.

```powershell
& {
    $bytes = New-Object byte[] 32
    $generador = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generador.GetBytes($bytes) } finally { $generador.Dispose() }
    $json = @{ 'Identidad:ClaveCodigos' = [Convert]::ToBase64String($bytes) } | ConvertTo-Json -Compress
    $json | dotnet user-secrets set --project src/FinGenius.Api
    $json | dotnet user-secrets set --project src/FinGenius.Worker
}
```

Pendiente de decidir: comprobar las contraseñas contra listas filtradas exige un servicio externo o una lista local.

## Diseño de I2 a I7

Cookies `__Host-`, `HttpOnly`, `Secure`, `SameSite=Lax`, con valores opacos de 32 bytes guardados como SHA-256:

| Cookie | Respaldo | Duración |
|---|---|---|
| `__Host-fg_desafio` | `token_acceso` `mfa_alta` o `mfa_login` | 15 o 5 minutos |
| `__Host-fg_sesion` | `sesion` | 15 minutos sin uso; 12 horas como máximo |
| `__Host-fg_dispositivo` | Data Protection: usuario, sesión de referencia y `version_credencial` | 30 días |

| Ruta | Entrada | Respuesta |
|---|---|---|
| `POST /login` | correo, contraseña | `200` con `siguientePaso`: `verificar_correo`, `configurar_mfa`, `resolver_mfa` o `sesion_abierta`; `401`; `423`; `429` |
| `POST /mfa/configurar` | cookie de desafío `mfa_alta` | `200` con secreto y URI `otpauth`; `401` |
| `POST /mfa/confirmar` | cookie, código | `200` con 10 códigos de respaldo y sesión abierta; `400`; `401`; `429` |
| `POST /mfa/verificar` | cookie, código o código de respaldo, confiarDispositivo | `204`; `400` con intentos restantes; `401`; `423`; `429` |
| `GET /sesion` | cookie de sesión | `200` con nombre, correo, plan, idioma y tema; `401` |
| `POST /logout` | cookie de sesión | `204` siempre |
| `POST /recuperacion` | correo | `202` siempre igual; `400`; `429` |
| `POST /recuperacion/confirmar` | token, contraseña, confirmación | `204`; `400`; `429` |
| `GET /google/iniciar`, callback | intención, aceptación de términos | redirección a rutas locales fijas; `503` si está desactivado |

- **I2, TOTP.** Secreto de 20 bytes cifrado con Data Protection. Se acepta el paso actual y uno a cada lado. Cada paso
  usado inserta `totp_usado`. Los códigos de respaldo se muestran una vez y se guardan como hash dentro de
  `respaldo_cifrado`; al usar uno se elimina de la lista. Volver a configurar solo es posible mientras no esté verificado.
- **I3, acceso.** El `401` no distingue correo inexistente de contraseña incorrecta y siempre calcula un hash. El `423`
  solo se devuelve a quien acreditó la contraseña. El contador vuelve a cero al completar el acceso. La actividad se
  guarda como mucho una vez por minuto. Las peticiones que cambian estado exigen JSON y un `Origin` permitido.
- **I4, dispositivo.** «Confiar 30 días» omite el MFA si la cookie, la sesión de referencia y `version_credencial`
  coinciden; nunca omite la contraseña. Un dispositivo sin cookie válida genera un aviso por correo tras entrar.
- **I5, bloqueo.** Los códigos errados al configurar el MFA no cuentan. Tres fallos seguidos de contraseña o MFA fijan `bloqueado_en`, avisan por correo y se auditan. No cierra
  sesiones abiertas, para que un tercero no pueda expulsar al dueño. Hasta que exista el módulo de administración, se
  desbloquea con un comando de operador del Worker que exige motivo y queda auditado.
- **I6, recuperación.** El Worker genera el token y envía `{origen web}/recuperar#token=…`; el fragmento no llega a logs ni
  a cabeceras. Al confirmar: consume el token, cambia el hash, revoca sesiones y confianza, sube `version_credencial`,
  invalida desafíos y enlaces, audita y avisa. No desbloquea. Una cuenta solo de Google recibe un correo que lo explica.
- **I7, Google.** OpenID Connect con código y PKCE. Para crear una cuenta exige `email_verified` y que Google
  responda por el correo (Gmail o Workspace, claim `hd`); después basta con `sujeto_google`. Los términos solo cuentan si
  la petición sale de la propia web (`Sec-Fetch-Site`). Si el correo ya tiene una cuenta local
  verificada no la une. Si solo hay un registro sin verificar, pasa a quien entra con Google y se descarta su contraseña:
  pudo elegirla otra persona. El alta requiere haber aceptado los términos y termina en `pendiente_mfa`.

Data Protection debe conservar sus claves: si se pierden, nadie puede usar su TOTP. Fuera de desarrollo, la API no arranca
sin un almacén de claves configurado.
