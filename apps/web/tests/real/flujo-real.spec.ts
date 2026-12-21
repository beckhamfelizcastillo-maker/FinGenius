// Desde apps/web: pnpm exec playwright test --config=tests/real --browser=chromium --workers=1
import { createHmac, randomBytes, randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import type { APIRequestContext, APIResponse, Locator, Page, Response } from "@playwright/test";

const identidad = "/api/identidad";
const cuentas = "/api/cuentas";
const transacciones = "/api/transacciones";

test.use({
  baseURL: process.env.WEB_URL,
  browserName: "chromium",
  trace: "off",
  screenshot: "off",
  video: "off",
});
test.describe.configure({ mode: "default", timeout: 150_000 });

function urlServicio(variable: "WEB_URL" | "MAILPIT_URL"): URL {
  const valor = process.env[variable];
  if (!valor) throw new Error("Define " + variable + " antes de ejecutar el flujo real.");
  return new URL(valor);
}

test.beforeEach(() => {
  urlServicio("WEB_URL");
  urlServicio("MAILPIT_URL");
});

function contrasenaAleatoria() {
  return randomBytes(24).toString("hex") + "9!";
}

function nuevoUsuario() {
  return {
    nombre: "Prueba de flujo real",
    correo: "flujo-" + randomUUID() + "@example.test",
    contrasena: contrasenaAleatoria(),
  };
}

type Usuario = ReturnType<typeof nuevoUsuario>;

function comprobarEstado(respuesta: APIResponse | Response, estado: number, operacion: string) {
  expect(respuesta.status(), operacion + " debe responder HTTP " + estado).toBe(estado);
}

async function enviar(
  page: Page, ruta: string, data: object, estado: number, operacion = "POST " + ruta,
) {
  const respuesta = await page.request.post(ruta, {
    data,
    headers: { Origin: urlServicio("WEB_URL").origin },
    maxRedirects: 0,
    timeout: 10_000,
  }).catch(() => {
    throw new Error(operacion + " no recibió respuesta HTTP de la API.");
  });
  comprobarEstado(respuesta, estado, operacion);
  return respuesta;
}

async function consultar(page: Page, ruta: string, estado: number, operacion = "GET " + ruta) {
  const respuesta = await page.request.get(ruta, { maxRedirects: 0, timeout: 10_000 });
  comprobarEstado(respuesta, estado, operacion);
  return respuesta;
}

async function respuestaDeInterfaz(
  page: Page, ruta: string, accion: () => Promise<void>, estado: number, timeout = 10_000,
) {
  const url = new URL(ruta, urlServicio("WEB_URL")).href;
  const espera = page.waitForResponse(
    (respuesta) => respuesta.url() === url && respuesta.request().method() === "POST",
    { timeout },
  ).catch(() => {
    throw new Error("La interfaz no recibió respuesta de POST " + ruta + ". Revisa que la pantalla llame a la API.");
  });
  const [respuesta] = await Promise.all([espera, accion()]);
  comprobarEstado(respuesta, estado, "POST " + ruta + " desde la interfaz");
  return respuesta;
}

type MensajeMailpit = { ID: string; Subject: string; To: { Address: string }[] };

async function leerCorreo(mailpit: APIRequestContext, correo: string, asunto: string) {
  const origen = urlServicio("MAILPIT_URL");
  const buscar = new URL("/api/v1/search", origen);
  buscar.searchParams.set("query", "to:" + correo);
  let id: string | undefined;

  await expect.poll(async () => {
    const respuesta = await mailpit.get(buscar.href, { timeout: 5_000 });
    comprobarEstado(respuesta, 200, "Buscar correo en Mailpit");
    const { messages } = await respuesta.json() as { messages: MensajeMailpit[] | null };
    id = messages?.find((mensaje) =>
      mensaje.Subject === asunto && mensaje.To.some((destino) => destino.Address === correo),
    )?.ID;
    return Boolean(id);
  }, { message: "Mailpit debe recibir «" + asunto + "» para " + correo, timeout: 45_000 }).toBe(true);

  if (!id) throw new Error("Mailpit no devolvió el identificador del correo.");
  const urlDetalle = new URL("/api/v1/message/" + encodeURIComponent(id), origen);
  const detalle = await mailpit.get(urlDetalle.href, { timeout: 5_000 });
  comprobarEstado(detalle, 200, "Leer correo en Mailpit");
  const mensaje = await detalle.json() as { Text: string };
  return mensaje.Text;
}

async function codigoCorreo(mailpit: APIRequestContext, correo: string) {
  const texto = await leerCorreo(mailpit, correo, "Verifica tu correo de FinGenius");
  const codigo = /\bTu código es (\d{6})\b/u.exec(texto)?.[1];
  if (!codigo) throw new Error("El correo de verificación no contiene el código de seis dígitos.");
  return codigo;
}

// Parámetros de la URI otpauth emitida por ServicioMfa: SHA1, seis dígitos y 30 segundos.
function codigoTotp(secreto: string) {
  const base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  if (!/^[A-Z2-7]{32}$/i.test(secreto)) throw new Error("La API no devolvió una clave TOTP Base32 de 20 bytes.");

  const clave = Buffer.alloc(20);
  let acumulado = 0;
  let bits = 0;
  let indice = 0;
  for (const caracter of secreto.toUpperCase()) {
    acumulado = (acumulado << 5) | base32.indexOf(caracter);
    bits += 5;
    if (bits >= 8) {
      bits -= 8;
      clave[indice++] = (acumulado >>> bits) & 255;
    }
  }
  const contador = Buffer.alloc(8);
  contador.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30_000)));
  const mac = createHmac("sha1", clave).update(contador).digest();
  const desplazamiento = mac[mac.length - 1] & 15;
  return String((mac.readUInt32BE(desplazamiento) & 0x7fffffff) % 1_000_000).padStart(6, "0");
}

async function codigoDelSegundoFactor(respuesta: APIResponse | Response) {
  const { secreto } = await respuesta.json() as { secreto: string };
  return codigoTotp(secreto);
}

async function registrarYVerificar(page: Page, mailpit: APIRequestContext) {
  const usuario = nuevoUsuario();
  const alta = await enviar(page, identidad + "/registro", {
    ...usuario,
    confirmacion: usuario.contrasena,
    aceptaTerminos: true,
    versionTerminos: "1",
  }, 202);
  const { desafioId } = await alta.json() as { desafioId: string };
  expect(typeof desafioId, "El registro debe devolver desafioId").toBe("string");
  const codigo = await codigoCorreo(mailpit, usuario.correo);
  await enviar(page, identidad + "/correo/verificar", { desafioId, codigo }, 204);
  return usuario;
}

function login(page: Page, usuario: Usuario, estado = 200, operacion?: string) {
  const { correo, contrasena } = usuario;
  return enviar(page, identidad + "/login", { correo, contrasena }, estado, operacion);
}

async function comprobarSesion(page: Page, correo: string) {
  const perfil = await consultar(page, identidad + "/sesion", 200);
  expect(await perfil.json()).toMatchObject({ correo });
}

async function abrirSesionNueva(page: Page, usuario: Usuario) {
  const acceso = await login(page, usuario);
  expect(await acceso.json()).toMatchObject({ siguientePaso: "configurar_mfa" });
  const configuracion = await enviar(page, identidad + "/mfa/configurar", {}, 200);
  const codigo = await codigoDelSegundoFactor(configuracion);
  const confirmacion = await enviar(page, identidad + "/mfa/confirmar", { codigo }, 200);
  const { codigosRespaldo } = await confirmacion.json() as { codigosRespaldo: string[] };
  expect(codigosRespaldo?.length, "El alta MFA debe emitir diez códigos de respaldo").toBe(10);
  await comprobarSesion(page, usuario.correo);
  return codigosRespaldo[0];
}

function hoyEnSantoDomingo() {
  const partes = new Intl.DateTimeFormat("en-CA", {
    timeZone: "America/Santo_Domingo", year: "numeric", month: "2-digit", day: "2-digit",
  }).formatToParts(new Date());
  return ["year", "month", "day"].map((tipo) => partes.find((parte) => parte.type === tipo)!.value).join("-");
}

type Cuenta = { id: string; saldoActual: number; datos: { moneda: string } };

async function crearCuenta(page: Page) {
  const alta = await enviar(page, cuentas, {
    nombre: "Cuenta del flujo real",
    tipo: "corriente",
    moneda: "DOP",
    saldoInicial: 1000,
    fechaApertura: hoyEnSantoDomingo(),
  }, 201);
  const cuenta = await alta.json() as Cuenta;
  expect(cuenta).toMatchObject({ id: expect.any(String), saldoActual: 1000, datos: { moneda: "DOP" } });
  return cuenta;
}

async function comprobarSaldo(page: Page, cuentaId: string, saldo: number) {
  const lista = await consultar(page, cuentas, 200);
  const elementos = await lista.json() as Cuenta[];
  expect(elementos.find((cuenta) => cuenta.id === cuentaId)).toMatchObject({ saldoActual: saldo });

  const saldoDop = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" }).format(saldo);
  await page.getByRole("link", { name: "Inicio", exact: true }).click();
  await expect(page).toHaveURL("/inicio");
  const patrimonio = page.getByRole("region", { name: "Patrimonio neto" });
  await expect(patrimonio.getByText(saldoDop, { exact: true }).first()).toBeVisible();
}

async function llenarSecreto(campo: Locator, secreto: string, etiqueta: string) {
  await expect(campo).toBeEditable();
  await campo.fill(secreto).catch(() => {
    throw new Error("No se pudo rellenar el campo «" + etiqueta + "».");
  });
}

test("A. El registro, la verificación y el acceso por la interfaz abren /inicio", async ({ page, request }) => {
  const usuario = nuevoUsuario();
  await page.goto("/registro");
  await page.getByLabel("Nombre completo", { exact: true }).fill(usuario.nombre);
  await page.getByLabel("Correo electrónico", { exact: true }).fill(usuario.correo);
  await llenarSecreto(page.getByLabel("Contraseña", { exact: true }), usuario.contrasena, "Contraseña");
  await llenarSecreto(page.getByLabel("Confirmar contraseña", { exact: true }), usuario.contrasena, "Confirmar contraseña");
  await page.getByRole("checkbox", { name: /Acepto los Términos/ }).check();
  await respuestaDeInterfaz(page, identidad + "/registro",
    () => page.getByRole("button", { name: "Crear cuenta", exact: true }).click(), 202);

  const codigo = await codigoCorreo(request, usuario.correo);
  await expect(page.getByRole("heading", { name: "Verifica tu correo", exact: true })).toBeVisible();
  const campoCodigo = page.getByLabel("Código de verificación", { exact: true });
  await llenarSecreto(campoCodigo, codigo, "Código de verificación");
  await respuestaDeInterfaz(page, identidad + "/correo/verificar",
    () => page.getByRole("button", { name: "Verificar correo", exact: true }).click(), 204);

  await page.goto("/iniciar-sesion");
  await page.getByLabel("Correo electrónico", { exact: true }).fill(usuario.correo);
  await llenarSecreto(page.getByLabel("Contraseña", { exact: true }), usuario.contrasena, "Contraseña");
  const configuracion = await respuestaDeInterfaz(page, identidad + "/mfa/configurar", async () => {
    const acceso = await respuestaDeInterfaz(page, identidad + "/login",
      () => page.getByRole("button", { name: "Iniciar sesión", exact: true }).click(), 200);
    expect(await acceso.json()).toMatchObject({ siguientePaso: "configurar_mfa" });
  }, 200, 25_000);

  await expect(page).toHaveURL("/configurar-segundo-factor");
  await llenarSecreto(campoCodigo, await codigoDelSegundoFactor(configuracion), "Código TOTP");
  await respuestaDeInterfaz(page, identidad + "/mfa/confirmar",
    () => page.getByRole("button", { name: "Activar y continuar", exact: true }).click(), 200);

  await expect(page).toHaveURL("/inicio");
  await expect(page.getByRole("heading", { name: /^(Hola|Bienvenido), / })).toBeVisible();
  await comprobarSesion(page, usuario.correo);
});

test("B. Un gasto real actualiza el saldo y anularlo lo restituye", async ({ page, request }) => {
  const usuario = await registrarYVerificar(page, request);
  await abrirSesionNueva(page, usuario);
  const cuenta = await crearCuenta(page);
  const descripcion = "Compra del flujo real";
  const motivo = "Anulación del gasto de prueba";

  await page.goto("/movimientos");
  await page.getByRole("button", { name: "Nueva transacción", exact: true }).click();
  const formulario = page.getByRole("dialog", { name: "Nueva transacción" });
  await formulario.getByRole("radio", { name: "Gasto", exact: true }).check();
  await formulario.getByLabel("Cuenta").selectOption(cuenta.id);
  await formulario.getByLabel("Monto").fill("250.50");
  await formulario.getByLabel("Descripción", { exact: true }).fill(descripcion);
  const alta = await respuestaDeInterfaz(page, transacciones,
    () => formulario.getByRole("button", { name: "Guardar transacción", exact: true }).click(), 201);
  const movimiento = await alta.json() as { id: string };
  expect(movimiento).toMatchObject({
    id: expect.any(String), cuentaId: cuenta.id, monto: 250.50, tipo: "gasto", estado: "confirmada",
  });

  const fila = page.getByRole("row").filter({ hasText: descripcion });
  await expect(fila.getByText("Confirmada", { exact: true })).toBeVisible();
  await comprobarSaldo(page, cuenta.id, 749.50);

  await page.getByRole("link", { name: "Movimientos", exact: true }).click();
  await fila.getByRole("button", { name: descripcion }).click();
  const detalleVisible = page.getByRole("region", { name: "Detalle del movimiento" });
  await detalleVisible.getByRole("button", { name: "Anular", exact: true }).click();
  await detalleVisible.getByLabel("Motivo de anulación", { exact: true }).fill(motivo);
  const ruta = transacciones + "/" + movimiento.id;
  await respuestaDeInterfaz(page, ruta + "/anular",
    () => detalleVisible.getByRole("button", { name: "Anular movimiento", exact: true }).click(), 204);
  await expect(fila).toHaveCount(0);
  const detalle = await consultar(page, ruta, 200);
  expect(await detalle.json()).toMatchObject({ estado: "anulada", motivoAnulacion: motivo });
  await comprobarSaldo(page, cuenta.id, 1000);
});

test("C. Los recursos ajenos devuelven 404 y sin una sesión devuelven 401", async ({ page, browser, request }) => {
  const titular = await registrarYVerificar(page, request);
  await abrirSesionNueva(page, titular);
  const cuenta = await crearCuenta(page);
  const alta = await enviar(page, transacciones, {
    cuentaId: cuenta.id,
    tipo: "gasto",
    monto: 250.50,
    fecha: hoyEnSantoDomingo(),
  }, 201);
  const movimiento = await alta.json() as { id: string };
  const rutas = [cuentas + "/" + cuenta.id, transacciones + "/" + movimiento.id];
  for (const ruta of rutas) await consultar(page, ruta, 200, "Consulta del titular a " + ruta);

  const contexto = await browser.newContext({ baseURL: urlServicio("WEB_URL").href });
  try {
    const visitante = await contexto.newPage();
    for (const ruta of rutas) await consultar(visitante, ruta, 401, "Consulta sin sesión a " + ruta);

    const otroUsuario = await registrarYVerificar(visitante, request);
    await abrirSesionNueva(visitante, otroUsuario);
    for (const ruta of rutas) await consultar(visitante, ruta, 404, "Consulta de otro usuario a " + ruta);
  } finally {
    await contexto.close();
  }
});

test("D. Tres contraseñas incorrectas bloquean la cuenta", async ({ page, request }) => {
  const usuario = await registrarYVerificar(page, request);
  for (let intento = 1; intento <= 3; intento++) {
    await login(page, { ...usuario, contrasena: contrasenaAleatoria() }, 401, "Contraseña incorrecta, intento " + intento);
  }
  await login(page, usuario, 423, "Acceso con contraseña correcta tras tres rechazos");
  await consultar(page, identidad + "/sesion", 401);
});

test("E. El enlace de Mailpit cambia la contraseña por HTTP, revoca la sesión y se usa una vez", async ({ page, request }) => {
  const usuario = await registrarYVerificar(page, request);
  const codigoRespaldo = await abrirSesionNueva(page, usuario);
  await enviar(page, identidad + "/recuperacion", { correo: usuario.correo }, 202);
  const texto = await leerCorreo(request, usuario.correo, "Recupera tu contraseña de FinGenius");
  const enlace = /https?:\/\/[^\s]+\/recuperar#token=[\w-]+/u.exec(texto)?.[0];
  const token = enlace && new URLSearchParams(new URL(enlace).hash.slice(1)).get("token");
  if (!token) throw new Error("El correo no contiene un enlace /recuperar con token en el fragmento.");

  const contrasena = contrasenaAleatoria();
  const cambio = { token, contrasena, confirmacion: contrasena };
  await enviar(page, identidad + "/recuperacion/confirmar", cambio, 204);
  await consultar(page, identidad + "/sesion", 401, "Consulta con la cookie de sesión anterior");
  await enviar(page, identidad + "/recuperacion/confirmar", cambio, 400, "Reutilizar el enlace de recuperación");
  await login(page, usuario, 401, "Acceso con la contraseña anterior");

  const acceso = await login(page, { ...usuario, contrasena });
  expect(await acceso.json()).toMatchObject({ siguientePaso: "resolver_mfa" });
  await enviar(page, identidad + "/mfa/verificar", { codigoRespaldo, confiarDispositivo: false }, 204);
  await comprobarSesion(page, usuario.correo);
});

test("F. Una tarjeta creada en /cuentas suma el gasto a la deuda, avisa del duplicado y permite cerrar sesión", async ({ page, request }) => {
  await abrirSesionNueva(page, await registrarYVerificar(page, request));
  await page.goto("/cuentas");
  await page.getByRole("button", { name: "Agregar cuenta" }).first().click();
  await page.locator("#cuenta-nombre").fill("Tarjeta real");
  await page.locator("#cuenta-tipo").selectOption("tarjeta_credito");
  await page.getByLabel("Deuda actual").fill("500");
  const alta = await respuestaDeInterfaz(page, cuentas,
    () => page.getByRole("dialog", { name: "Agregar cuenta" }).getByRole("button", { name: "Crear cuenta", exact: true }).click(), 201);
  const tarjeta = await alta.json() as Cuenta;

  await page.getByRole("link", { name: "Movimientos", exact: true }).click();
  for (const aviso of ["saldo de la cuenta fue actualizado", "Se parece a otro"]) {
    await page.getByRole("button", { name: "Nueva transacción", exact: true }).click();
    const formulario = page.getByRole("dialog", { name: "Nueva transacción" });
    await formulario.getByLabel("Monto").fill("35");
    await formulario.getByLabel("Descripción", { exact: true }).fill("Pasaje");
    await respuestaDeInterfaz(page, transacciones,
      () => formulario.getByRole("button", { name: "Guardar transacción", exact: true }).click(), 201);
    await expect(page.getByRole("status").filter({ hasText: aviso })).toBeVisible();
  }
  const actual = await consultar(page, cuentas + "/" + tarjeta.id, 200);
  expect(await actual.json()).toMatchObject({ saldoActual: 570 });

  await page.getByRole("button", { name: "Cerrar sesión", exact: true }).click();
  await expect(page).toHaveURL("/iniciar-sesion");
  await consultar(page, identidad + "/sesion", 401);
  await page.goto("/movimientos");
  await expect(page).toHaveURL(/iniciar-sesion\?retorno=/);
});

test("G. La contraseña se recupera por la interfaz con el enlace del correo", async ({ page, request }) => {
  const usuario = await registrarYVerificar(page, request);
  await page.goto("/recuperacion");
  await page.getByLabel("Correo de tu cuenta", { exact: true }).fill(usuario.correo);
  await respuestaDeInterfaz(page, identidad + "/recuperacion",
    () => page.getByRole("button", { name: "Enviar enlace", exact: true }).click(), 202);
  const texto = await leerCorreo(request, usuario.correo, "Recupera tu contraseña de FinGenius");
  const enlace = /https?:\/\/[^\s]+\/recuperar#token=[\w-]+/u.exec(texto)?.[0];
  if (!enlace) throw new Error("El correo no contiene el enlace.");
  await page.goto(enlace);
  const contrasena = contrasenaAleatoria();
  await llenarSecreto(page.getByLabel("Nueva contraseña", { exact: true }), contrasena, "Nueva contraseña");
  await llenarSecreto(page.getByLabel("Confirmar contraseña", { exact: true }), contrasena, "Confirmar contraseña");
  await expect(page).toHaveURL("/recuperar");
  await respuestaDeInterfaz(page, identidad + "/recuperacion/confirmar",
    () => page.getByRole("button", { name: "Cambiar contraseña", exact: true }).click(), 204);
  await login(page, { ...usuario, contrasena });
});
