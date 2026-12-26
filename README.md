<h1 align="center">
  <img src="docs/imagenes/logo-fingenius.png" alt="FinGenius" width="480">
</h1>

Base técnica de la API y el Worker en .NET 10. Ejecuta los comandos desde la raíz del repositorio en PowerShell, con el SDK 10.0.405 y Docker Compose v2 instalados.

## Arranque local

Configura cuatro contraseñas distintas en `.env`. Si conservas un volumen anterior, conserva también sus contraseñas y añade las que falten. Usa comillas simples alrededor de valores que contengan `$` para que Compose los lea literalmente.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
notepad .env
```

```powershell
docker compose up -d --wait
```

En un volumen vacío, PostgreSQL ejecuta `db/init/01-roles.sh` al inicializarse. Para un volumen anterior, ejecuta ahora `docker compose exec postgres sh /docker-entrypoint-initdb.d/01-roles.sh`. El script crea los roles que falten y no cambia la contraseña de los existentes. Configura las conexiones y aplica las migraciones según la sección siguiente antes de iniciar la API.

```powershell
dotnet restore
dotnet build --no-restore
dotnet run --no-build --project src/FinGenius.Api -- --environment Development --urls http://127.0.0.1:5080
```

Desde otra terminal, comprueba la API e inicia el Worker.

```powershell
(Invoke-WebRequest -UseBasicParsing http://127.0.0.1:5080/api/salud).Content
dotnet run --no-build --project src/FinGenius.Worker -- --environment Development
```

Salud devuelve `{"estado":"ok"}`. El documento OpenAPI está en `/openapi/v1.json` en entorno `Development`. PostgreSQL escucha en el puerto local 5432 y Mailpit recibe SMTP en 1025. Abre la bandeja de correo en [Mailpit local](http://127.0.0.1:8025).

Detén cada proceso .NET con Ctrl+C. Ejecuta `docker compose down` para detener los contenedores y conservar el volumen de PostgreSQL.

## Clave de verificación de correo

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

`Identidad:MinimoContrasena` admite valores entre 8 y 128. Su valor inicial es 12.

## Conexiones y migraciones

En desarrollo, guarda `ConnectionStrings:FinGenius` en los secretos de usuario de la API. En otros entornos puedes proporcionar `ConnectionStrings__FinGenius`. Para las migraciones, la fábrica de diseño lee `FINGENIUS_CONEXION_MIGRADOR` del entorno del proceso.

En PowerShell, introduce las contraseñas que asignaste en `.env` cuando se soliciten. El constructor de cadenas de conexión escapa los caracteres especiales.

```powershell
function Get-ConexionLocal([string]$rol) {
    $credencial = Get-Credential -UserName $rol -Message "Contraseña local de $rol"
    $cadena = [System.Data.Common.DbConnectionStringBuilder]::new()
    $cadena.psbase.ConnectionString = 'Host=127.0.0.1;Port=5432;Database=fingenius'
    $cadena['Username'] = $rol
    $cadena['Password'] = $credencial.GetNetworkCredential().Password
    $cadena.psbase.ConnectionString
}

& {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    $secretos = @{
        'ConnectionStrings:FinGenius' = Get-ConexionLocal 'fingenius_app'
        'ConnectionStrings:Trabajos' = Get-ConexionLocal 'fingenius_trabajos'
    } | ConvertTo-Json
    $secretos | dotnet user-secrets set --project src/FinGenius.Api
    $secretos | dotnet user-secrets set --project src/FinGenius.Worker
}

dotnet tool restore
$env:FINGENIUS_CONEXION_MIGRADOR = Get-ConexionLocal 'fingenius_migrador'
try {
    dotnet ef database update --project src/FinGenius.Infrastructure
} finally {
    Remove-Item Env:FINGENIUS_CONEXION_MIGRADOR
}
```

Aplica las migraciones con `fingenius_migrador`, dueño del esquema `public`. Cada migración que cree tablas debe conceder a `fingenius_app` los permisos que necesite sobre ellas. En B2 son lectura, inserción y actualización en las cuatro tablas operativas, y solo inserción en `auditoria`. El historial de migraciones es de uso exclusivo del migrador y del administrador.

## Trabajos y correo

El Worker procesa la cola de Hangfire con la conexión `Trabajos` (rol `fingenius_trabajos`, dueño solo del esquema `hangfire`) y los datos de negocio con `FinGenius`. La API solo encola. Los argumentos de un trabajo llevan identificadores, nunca correos, códigos, tokens ni enlaces, y cada tipo de trabajo debe agregarse a la lista permitida al registrar Hangfire.

En `Development` los correos llegan a Mailpit, no a personas reales. En otros entornos configura `Correo__Host`, `Correo__Puerto`, `Correo__Remitente`, `Correo__Seguridad` (`StartTls` o `SslOnConnect`) y, si hacen falta, `Correo__Usuario` y `Correo__Contrasena`. Sin TLS el Worker no arranca fuera de `Development`.

## Acceso y segundo factor

Las cookies de sesión exigen HTTPS, salvo en `localhost`. `Identidad:OrigenWeb` es el origen público de la web (por ejemplo, `https://app.example.test`): el Worker lo exige para crear los enlaces de recuperación y la API lo acepta como origen de las peticiones. En desarrollo vale `http://localhost:3000`. Otros módulos protegen sus rutas con `RequireAuthorization()` y obtienen el usuario de `ClaimTypes.NameIdentifier`.

Fuera de `Development`, la API exige `DataProtection:Blob` y `DataProtection:Clave` (Azure) para conservar las claves que cifran los secretos TOTP. En desarrollo usa el llavero local de tu usuario.

Google está desactivado hasta configurar `Google:ClientId` y `Google:ClientSecret` como secretos de la API. En Google Cloud, crea un cliente OAuth de tipo web y registra como URI de redirección el valor de `Identidad:OrigenWeb` seguido de `/api/identidad/google/callback`.

Soporte desbloquea una cuenta con el Worker, después de verificar la identidad de la persona:

```powershell
dotnet run --project src/FinGenius.Worker -- desbloquear --environment Development --correo persona@example.test --motivo "Cómo se verificó la identidad"
```

## Guías para el frontend

- [Identidad y sesión](docs/api-identidad.md)
- [Integración de Movimientos e Inicio con Next.js](docs/integracion-movimientos.md)
- [Cuentas y saldos](docs/api-cuentas.md)
- [Categorías y etiquetas](docs/api-catalogo.md)
- [Transacciones, filtros e historial](docs/api-transacciones.md)

## Aplicación web

La app de Next.js para Inicio y Movimientos vive en `apps/web`. En desarrollo reenvía las rutas `/api` al backend en `http://127.0.0.1:5080`. Para usar otro origen, define `FINGENIUS_API_ORIGIN` en el entorno de Next.js.

```powershell
Set-Location apps/web
pnpm install --frozen-lockfile
pnpm dev
```

Abre `http://localhost:3000`. La API debe estar iniciada y tener las migraciones aplicadas; las pantallas usan la cookie de sesión y no incluyen datos simulados en ejecución.

Las pruebas de Playwright usan datos aislados y simulan la API. Instala los navegadores una vez y luego ejecuta las comprobaciones:

```powershell
pnpm exec playwright install chromium msedge firefox
pnpm lint
pnpm exec tsc --noEmit --incremental false
pnpm test:e2e
```

Las pruebas cubren HU06, registro y anulación de HU07, filtros, paginación, tamaño de 1280 px y accesibilidad axe-core en Chrome, Edge y Firefox.

## Verificación

```powershell
dotnet format --verify-no-changes
dotnet build
dotnet test
```

Las pruebas de identidad comparten un contenedor `postgres:16`. Para ejecutarlas por separado usa `dotnet test --filter "Categoria=Docker"`. Para las pruebas que funcionan sin Docker usa `dotnet test --filter "Categoria!=Docker"`.

GitHub Actions ejecuta estas comprobaciones en cada PR y en cada cambio de `main` y `develop` ([`pruebas.yml`](.github/workflows/pruebas.yml)). Los resultados de xUnit quedan 14 días en la ejecución, como `resultados-pruebas`. Para impedir que se una un PR con fallos, exige la comprobación «Formato, compilación y pruebas» en las reglas de la rama `main`.
