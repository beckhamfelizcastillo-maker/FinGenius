# Análisis de requisitos de identidad

Informe elaborado con GPT (Codex). Las decisiones finales están en `plan-identidad.md`.

## 1. Huecos y decisiones

La única fuente es `docs/requisitos-identidad.md`. En lo que sigue, **requisito** identifica lo aprobado y **propuesta** identifica una decisión de diseño pendiente de aceptación.

| Tema | Requisito y decisión recomendada |
|---|---|
| Contraseña | Hay dos mínimos, 8 y 12. **Propuesta:** fijar 12 como criterio de aceptación, con al menos un número y un carácter especial, tanto en registro como en recuperación. Una configuración que permita bajar a 8 reabriría la contradicción. |
| Verificación | Las pantallas mezclan dos códigos. Usar el código **recibido por correo** para verificar la dirección y el TOTP de seis dígitos **generado por la aplicación autenticadora** para confirmar el alta de MFA y para desafíos posteriores. Propuesta para correo: seis dígitos, diez minutos, cinco intentos y reenvío que invalida el anterior. |
| Bloqueo | Tres fallos y desbloqueo exclusivo por soporte permiten que un tercero bloquee una cuenta conociendo el correo. Recomiendo revisar ese criterio a favor de una demora progresiva. Mientras siga aprobado, contar fallos consecutivos de contraseña o de MFA de acceso y conservar el bloqueo incluso después de recuperar la contraseña. |
| Google y consentimiento | Exigir consentimiento también en el alta con Google. Propongo aceptar `email_verified=true` como verificación de correo y exigir el mismo MFA local. Una versión conjunta de términos y privacidad cabe en `terminos_version` si identifica ambos textos de forma inequívoca. |
| Persistencia y operación | Acordar catálogos y valores iniciales de idioma, tema y plan antes de migrar. Confirmar el E-R de auditoría y quién acredita a soporte. Separar el rol de migraciones, el rol de identidad sin `DELETE` y los permisos de mantenimiento de Hangfire sobre su propio esquema. |

## 2. Estados y flujos propuestos

**Usuario:** `pendiente_correo → pendiente_mfa → activo`. Google verificado empieza en `pendiente_mfa`. `bloqueado_en` representa el bloqueo superpuesto al estado de alta. Soporte verifica la identidad por un procedimiento acordado, limpia bloqueo y contador y registra actor, motivo y fecha.

1. **Alta local.** Validar nombre, correo normalizado, contraseña, confirmación y consentimiento. Crear usuario y código en una transacción. Responder igual ante correo duplicado. Guardar el código como HMAC con clave privada y contexto de desafío, pues seis dígitos son fáciles de enumerar fuera de línea. Al consumirlo, marcar `usuario.verificado_en` y avanzar a `pendiente_mfa`.
2. **Alta MFA.** Tras acreditar contraseña o Google y verificar el correo, emitir un permiso breve y restringido de alta. Entregar el secreto TOTP por ese canal y persistirlo cifrado. El primer TOTP válido confirma `configuracion_seguridad.verificado_en`, activa al usuario y abre sesión. Entregar los respaldos una sola vez y guardar sus verificadores dentro de `respaldo_cifrado`. Una alta interrumpida se reanuda acreditando de nuevo el primer factor.
3. **Acceso.** Validar el primer factor y el bloqueo. Sin confianza vigente, crear un `token_acceso` de tipo `mfa_login`, aleatorio, con hash único y caducidad propuesta de cinco minutos. Su cookie restringida solo autoriza resolver el desafío. Un TOTP o respaldo válido consume el desafío y crea `sesion` con un **nuevo** token opaco. Reiniciar el contador únicamente al completar el acceso. Mostrar intentos restantes solo dentro del desafío autenticado.
4. **Dispositivo.** Tras un acceso completo, emitir una cookie de dispositivo protegida con Data Protection que identifique usuario, fila de sesión de referencia y `version_credencial`. Si se elige confiar, fijar `confiable_hasta` a 30 días desde el MFA. Esa cookie permite reconocer el dispositivo y omitir el desafío mientras dure la confianza. Cada nuevo acceso exige primer factor y crea su propia sesión. El cierre ordinario revoca el acceso y conserva la confianza elegida. Un dispositivo sin prueba válida genera aviso tras el acceso exitoso.
5. **Sesión y recuperación.** Rechazar la sesión revocada o con 15 minutos de inactividad antes de actualizar `ultima_actividad`. Para recuperación local, responder siempre igual. El enlace vence a los 30 minutos. Al confirmar, consumirlo, cambiar el hash, revocar sesiones e invalidar desafíos, otros enlaces y confianza, incrementar `version_credencial` y enviar aviso. Una cuenta exclusivamente Google mantiene su modalidad de acceso.

**Esquema.** El desafío y la confianza caben en las tablas existentes. Para impedir reutilización concurrente de TOTP propongo `ultimo_paso_totp BIGINT NULL` en `configuracion_seguridad`. Para limitar intentos por código de correo propongo `intentos INTEGER` en `token_acceso` si no se dispone de un contador compartido y atómico.

## 3. Contrato HTTP propuesto

Rutas bajo `/api/identidad`. Errores en `ProblemDetails`. Comunes: `400` validación, `401` credencial inválida o caducada, `403` autorización o CSRF, `429` límite de peticiones.

| Método y ruta | Entrada | Respuesta y errores |
|---|---|---|
| POST `/registro` | Nombre, correo, contraseña, confirmación, consentimiento y versión | `202` genérico, `400/429` |
| POST `/correo/reenviar` | Correo | `202` genérico, `429` |
| POST `/correo/verificar` | Correo y código | `204`, `400` inválido, usado o vencido, `429` |
| POST `/login` | Correo y contraseña | `200` con siguiente paso: verificar correo, configurar MFA, resolver MFA o sesión abierta. `401/429`, `423` solo tras acreditar primer factor |
| POST `/google/iniciar` · GET `/google/callback` | Intención de acceso o alta, consentimiento para alta · código y estado OIDC | `303` a Google y luego a ruta local fija según el mismo flujo. `400/401`, `409` conflicto tras validar Google, `503` desactivado |
| POST `/mfa/configurar` · POST `/mfa/confirmar` | Permiso de alta · permiso y TOTP | `200` secreto de configuración · `200` respaldos y cookie de sesión. `401/409/429` |
| POST `/mfa/verificar` | Cookie de desafío, TOTP o respaldo, confiar sí/no | `204` con sesión, `401/423/429` |
| POST `/logout` | Cookie de sesión | `204` idempotente |
| POST `/recuperacion` · POST `/recuperacion/confirmar` | Correo · token, contraseña y confirmación | `202` genérico · `204`. `400/429` |
| POST `/soporte/desbloqueos` | Identidad de soporte autorizada, usuario y motivo | `204`, `401/403/404` |

## 4. Riesgos y mitigaciones

- **Enumeración y bloqueo malicioso.** Uniformar cuerpo, código y tiempos de respuesta públicos. Verificar un hash ficticio para correos desconocidos. Aplicar cuotas por IP y cuenta antes de contabilizar intentos, con demoras progresivas. Persiste el riesgo derivado del bloqueo obligatorio.
- **Carreras y repetición.** Serializar por usuario fallos, bloqueo, acceso y recuperación. En la misma transacción exigir token vigente sin consumir, retirar el respaldo utilizado o avanzar el último paso TOTP solo si el aceptado es posterior. Así dos peticiones simultáneas producen un solo éxito.
- **CSRF y fijación.** Cookies `HttpOnly`, `Secure`, `SameSite=Lax`. Validar origen y antifalsificación en operaciones de navegador que cambian estado. El GET del enlace de recuperación solo muestra el formulario. Generar credenciales nuevas al elevar privilegios.
- **Unión con Google.** Validar firma, emisor, audiencia, caducidad, `state` y `nonce`. Identificar por sujeto de Google. Ante correo coincidente sin vínculo previo, rechazar la unión automática. Excluir secretos, códigos y enlaces de logs y proteger el contenido de trabajos de correo.

## 5. Orden de entrega

Cada incremento debe compilar y pasar su comprobación.

- **Base técnica.** ① Solución, capas, SDK fijado y prueba de dependencias. ② Compose con PostgreSQL 16 y SMTP local, comprobación de conectividad. ③ EF y migraciones, aplicación desde vacío con Testcontainers. ④ API con ProblemDetails, OpenAPI y logs saneados. ⑤ Worker Hangfire con trabajo de prueba. ⑥ Pipeline que restaura, compila y ejecuta ambas suites.
- **Identidad.** ① Esquema y restricciones. ② Alta y correo. ③ Configuración TOTP y respaldos. ④ Acceso, desafío y sesión. ⑤ Confianza y avisos. ⑥ Bloqueo y soporte. ⑦ Recuperación y revocación. ⑧ Google. Cerrar cada incremento con su prueba de integración.

## 6. Pruebas imprescindibles

Probar con PostgreSQL real duplicados normalizados concurrentes, consentimiento ausente, reenvío y código anterior, alta interrumpida y rechazo de acceso con cookie pendiente. Enviar en paralelo tres fallos, dos TOTP iguales, dos usos del mismo respaldo y dos confirmaciones del mismo enlace. Verificar límites exactos de 15 minutos, 30 minutos y 30 días, aviso en dispositivo nuevo, logout, revocación global y bloqueo persistente tras recuperación. Cubrir CSRF, rotación de cookies, respuestas indistinguibles, soporte sin permiso, Google desactivado, callback manipulado y colisión con cuenta local.