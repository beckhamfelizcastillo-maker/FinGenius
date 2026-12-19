# Requisitos: base técnica e identidad (primera entrega)

Resumen de los documentos aprobados por el equipo. Es la referencia común para desarrollar y revisar.

## 1. Alcance

Incluido:

- Base del repositorio: solución .NET con capas, Docker Compose, PostgreSQL, migraciones iniciales y pipeline.
- API de identidad: HU01 (registro), HU02 (inicio de sesión) y HU03 (recuperar contraseña).
- De HU14, solo lo que HU02 necesita: configurar TOTP, códigos de respaldo, aviso de dispositivo nuevo y bloqueo.

Fuera de alcance: pantallas (las hace el responsable de frontend), cuentas, categorías, transacciones, landing,
passkeys (fase posterior), despliegue real en Azure.

## 2. Stack fijado

- C# 14, .NET 10 (SDK 10.0.405 en `global.json`), ASP.NET Core con Minimal APIs agrupadas por módulo.
- EF Core 10 + Npgsql, PostgreSQL 16. Nombres de tablas y columnas en `snake_case`.
- FluentValidation, ProblemDetails (RFC 9457), Serilog, OpenAPI generado por el backend.
- Hangfire 1.8 con almacenamiento en PostgreSQL, ejecutado en un proceso aparte (Worker).
- Otp.NET para TOTP. Data Protection para cifrar secretos. Argon2id o PBKDF2 (600 000 iteraciones) para contraseñas.
- Autenticación propia con cookie y tabla `usuario`. **No se usa ASP.NET Identity.**
- Pruebas: xUnit v3, NSubstitute, Testcontainers con PostgreSQL real.

Arquitectura limpia: `Domain` no depende de nada; `Application` depende de `Domain`; `Infrastructure` implementa las
interfaces de `Application`; `Api` y `Worker` componen todo.

```
src/FinGenius.Domain  src/FinGenius.Application  src/FinGenius.Infrastructure  src/FinGenius.Api  src/FinGenius.Worker
tests/FinGenius.UnitTests  tests/FinGenius.IntegrationTests
db/  apps/web/ (reservado para frontend)  docker-compose.yml  .github/workflows/
```

El documento aprobado preveía Azure DevOps (`azure-pipelines.yml`). Desde el 18 de diciembre de 2026 se usa GitHub; falta
confirmarlo con el equipo.

Convenciones: nombres de dominio en español, PascalCase, `Nullable` activo, advertencias como errores, `async` con
`CancellationToken`, reglas de negocio en el dominio, un caso de uso por acción (`RegistrarUsuario`).

## 3. Historias y criterios de aceptación

### HU01 - Registrar usuario
- Ingresa nombre, correo, contraseña y confirmación de la contraseña.
- Contraseña con requisitos mínimos: longitud, números y caracteres especiales.
- El sistema valida que el correo no esté registrado.
- Se envía un correo de verificación antes de activar la cuenta.
- Puede registrarse con Google sin crear contraseña.
- Debe aceptar los términos y la política de privacidad.

### HU02 - Iniciar sesión
- Entra con correo y contraseña, o con Google.
- Con datos incorrectos, el error no indica qué dato falló.
- Tras 3 intentos fallidos la cuenta se bloquea y la desbloquea soporte.
- La sesión se cierra tras 15 minutos sin uso.
- Después de la contraseña se pide el segundo factor (MFA).

### HU03 - Recuperar contraseña
- Ingresa su correo y, si existe, recibe un enlace o código de recuperación.
- El mensaje es el mismo exista o no el correo.
- El enlace o código vence a los 30 minutos y es de un solo uso.
- La nueva contraseña cumple las reglas de HU01.
- Al cambiarla se envía un aviso por correo y se cierran las sesiones abiertas.

### HU14 (parte necesaria)
- Al crear la cuenta se debe configurar MFA.
- El MFA se vuelve a pedir cada cierto tiempo y en dispositivos nuevos.
- El usuario recibe códigos de respaldo.
- Aviso por correo al iniciar sesión desde un dispositivo nuevo.

### Lo que muestran las pantallas aprobadas
- El registro tiene 3 pasos: datos, verificar el correo con un **código**, activar la verificación en dos pasos.
- El segundo paso pide un código TOTP de 6 dígitos, con la opción «Usar un código de respaldo» y los intentos restantes.
- «Confiar en este dispositivo por 30 días» omite el MFA en ese dispositivo. No alarga la sesión de 15 minutos.
- La recuperación envía un **enlace** de un solo uso.
- Acceso bloqueado: «Bloqueado hasta verificar tu identidad»; ofrece contactar a soporte y recuperar la contraseña.

## 4. Modelo de datos (E-R aprobado)

`TIMESTAMPTZ` en todas las fechas.

**usuario**: id UUID PK · correo VARCHAR(254) NOT NULL único · nombre VARCHAR(120) NOT NULL · hash_contrasena
VARCHAR(255) NULL · sujeto_google VARCHAR(255) NULL único · foto_ref VARCHAR(255) NULL · idioma VARCHAR(5) NOT NULL ·
tema VARCHAR(15) NOT NULL · plan VARCHAR(20) NOT NULL · estado VARCHAR(24) NOT NULL · registrado_en NOT NULL ·
verificado_en NULL · intentos_fallidos INTEGER NOT NULL · bloqueado_en NULL · terminos_version VARCHAR(24) NOT NULL ·
acepto_terminos_en NOT NULL

**sesion**: id UUID PK · usuario_id UUID FK NOT NULL · token_hash VARCHAR(128) NOT NULL único · dispositivo VARCHAR(120)
NOT NULL · navegador VARCHAR(80) NULL · ubicacion VARCHAR(160) NULL · inicio NOT NULL · ultima_actividad NOT NULL ·
confiable_hasta NULL · revocada_en NULL

**token_acceso**: id UUID PK · usuario_id UUID FK NOT NULL · tipo VARCHAR(24) NOT NULL · token_hash VARCHAR(128) NOT NULL
único · creado_en NOT NULL · vence_en NOT NULL · usado_en NULL · ip_solicitud VARCHAR(45) NULL

**configuracion_seguridad**: id UUID PK · usuario_id UUID FK NOT NULL único · metodo_mfa VARCHAR(24) NOT NULL ·
secreto_mfa_cifrado BYTEA NULL · respaldo_cifrado BYTEA NULL · verificado_en NULL · version_credencial INTEGER NOT NULL

**auditoria** (solo inserción): id UUID PK · administrador_id UUID NULL · actor_usuario_id UUID NULL ·
usuario_afectado_id UUID NULL · accion VARCHAR(50) NOT NULL · objeto VARCHAR(80) NOT NULL · referencia_objeto VARCHAR(90)
NULL · fecha NOT NULL · motivo TEXT NULL. *Tomada de un borrador anterior del E-R; confirmar contra la versión final.*

Reglas:
- `CHECK (hash_contrasena IS NOT NULL OR sujeto_google IS NOT NULL)`.
- Las columnas `estado`, `tipo`, `metodo_mfa`, `plan` y `tema` solo aceptan valores de su catálogo (CHECK).
- Tokens guardados solo como hash, con vencimiento y de un solo uso.
- Índices en todas las FK.
- Nada se borra: la aplicación usa un rol de PostgreSQL **sin permiso DELETE**.
- `auditoria` rechaza UPDATE y DELETE mediante trigger.

## 5. Seguridad

- Cookie httpOnly, Secure, SameSite=Lax. Web y API comparten dominio (`/api`).
- Límite de peticiones por IP en registro, inicio de sesión y recuperación.
- No registrar contraseñas, tokens ni códigos en los logs. No devolver trazas al cliente.
- Ningún secreto en el repositorio: secretos de usuario de .NET y `.env` ignorado por Git.
- Google mediante OpenID Connect, con credenciales por configuración. Sin ellas la API arranca con Google desactivado.
- Correo detrás de una interfaz. En desarrollo, servidor SMTP local en Docker.

## 6. Contradicciones entre documentos

| Tema | Historias y pantallas | Documento de arquitectura | Decisión provisional |
|---|---|---|---|
| Longitud de contraseña | 8 o más | 12 o más | Configurable; valor inicial 12 |
| Bloqueo tras 3 intentos | Lo desbloquea soporte | Bloqueo temporal | Desbloquea soporte |
| Recordar dispositivo | HU02 quitó «Recordar sesión» | — | Solo omite el MFA 30 días, no alarga la sesión |
