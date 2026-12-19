# API de identidad: guía para las pantallas

Todas las rutas empiezan por `/api/identidad`. En desarrollo, el contrato completo está en `/openapi/v1.json`.

## Reglas comunes

- La web y la API comparten dominio. **En desarrollo**, Next.js reenvía `/api/*` a la API y conserva las cookies.
- **En Azure**, el proxy de entrada debe enviar `/api/*` directamente a la API, sin pasar por Next.js. Si pasa, la API ve
  una sola IP y todas las personas comparten el mismo límite de solicitudes.
- Las peticiones `POST` llevan `Content-Type: application/json`, aunque el cuerpo sea `{}`. El navegador añade `Origin`
  solo; en herramientas como Postman hay que escribirlo.
- Las cookies son `HttpOnly`: JavaScript no puede leerlas y no debe guardar tokens. Exigen HTTPS, salvo en `localhost`.
- Los errores usan ProblemDetails. En un `400`, `errors` trae los mensajes por campo, listos para mostrar.

| Código | Significado para la pantalla |
|---|---|
| `400` | Datos o código incorrectos. Mostrar `errors` |
| `401` | Credenciales incorrectas, sesión vencida o paso vencido. Volver a iniciar sesión |
| `403` | La petición viene de otro sitio o falta `Origin` |
| `415` | Falta `Content-Type: application/json` |
| `423` | Cuenta bloqueada. Mostrar «Bloqueado hasta verificar tu identidad» |
| `429` | Demasiadas solicitudes. Pedir que espere un minuto |
| `503` | Servicio no disponible. Pedir que intente más tarde |

## Registro (HU01)

1. `POST /registro` con `nombre`, `correo`, `contrasena`, `confirmacion`, `aceptaTerminos` y `versionTerminos`. Devuelve
   `202` con `desafioId`. **Responde lo mismo si el correo ya existe**: mostrar siempre «Revisa tu correo».
2. `POST /correo/verificar` con `desafioId` y `codigo`. Devuelve `204`.
3. Para otro código, `POST /correo/reenviar` con `correo` y el `desafioId` anterior. Guardar el nuevo `desafioId`.
4. Después de verificar, `POST /login` para continuar con el segundo factor.

El código vence a los 10 minutos y se invalida al quinto fallo. En ese caso, iniciar sesión envía uno nuevo.

## Inicio de sesión (HU02)

`POST /login` con `correo` y `contrasena`. Según `siguientePaso`:

| `siguientePaso` | Qué hacer |
|---|---|
| `verificar_correo` | Pedir el código enviado, con el `desafioId` de la respuesta |
| `configurar_mfa` | `POST /mfa/configurar` con `{}`: `uri` es el QR y `secreto` la clave manual. Después `POST /mfa/confirmar` con `codigo`. Devuelve `codigosRespaldo`, que **solo se muestran esa vez** |
| `resolver_mfa` | `POST /mfa/verificar` con `codigo` o `codigoRespaldo`, y `confiarDispositivo` |
| `sesion_abierta` | Entrar. El dispositivo es de confianza |

- Un código incorrecto en `/mfa/verificar` devuelve `400` con `intentosRestantes`; el tercero seguido, `423`. En `/mfa/confirmar` devuelve `400` y no
  cuenta para el bloqueo.
- El QR se genera en el navegador. No enviar `uri` a un servicio externo: contiene el secreto.
- `GET /sesion` devuelve `nombre`, `correo`, `plan`, `idioma` y `tema`, o `401`. Cuenta como actividad: consultarla con un
  temporizador impediría el cierre a los 15 minutos.
- `POST /logout` con `{}` devuelve `204`.

## Recuperar contraseña (HU03)

1. `POST /recuperacion` con `correo`. Devuelve `202` exista o no la cuenta.
2. El correo enlaza a `/recuperar#token=…`. Leer el token de `location.hash` y quitarlo de la barra con
   `history.replaceState`.
3. `POST /recuperacion/confirmar` con `token`, `contrasena` y `confirmacion`. Devuelve `204` y cierra todas las sesiones.

Recuperar la contraseña no desbloquea una cuenta bloqueada.

## Google

Enlazar a `GET /google/iniciar` desde la propia web: un enlace externo no cuenta como aceptación de términos. En la pantalla de registro, tras aceptar los términos, añadir
`?aceptaTerminos=true&versionTerminos=…`. Devuelve `503` si Google no está configurado. Al volver, el navegador llega a
`/acceso/google?resultado=…`:

| `resultado` | Qué hacer |
|---|---|
| `configurar_mfa`, `resolver_mfa`, `sesion_abierta` | Igual que en el inicio de sesión |
| `terminos_requeridos` | Falta crear la cuenta. Llevar al registro para aceptar los términos |
| `cuenta_existente` | El correo ya pertenece a otra cuenta. Pedir que entre como lo hizo al registrarse |
| `correo_no_verificado` | Google no puede confirmar ese correo. Ofrecer el registro con correo y contraseña |
| `error` | Fallo temporal. Ofrecer reintentar |
| `bloqueado`, `rechazado`, `cancelado` | Mostrar el mensaje y volver a iniciar sesión |
