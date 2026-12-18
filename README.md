# FinGenius

Base técnica de la API y el Worker en .NET 10. Ejecuta los comandos desde la raíz del repositorio en PowerShell, con el SDK 10.0.405 y Docker Compose v2 instalados.

## Arranque local

Configura tres contraseñas distintas en `.env`. Si conservas el volumen de B1, conserva también su `POSTGRES_PASSWORD` y añade `FINGENIUS_MIGRADOR_PASSWORD` y `FINGENIUS_APP_PASSWORD`. Usa comillas simples alrededor de valores que contengan `$` para que Compose los lea literalmente.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
notepad .env
```

```powershell
docker compose up -d --wait
```

En un volumen vacío, PostgreSQL ejecuta `db/init/01-roles.sh` al inicializarse. Para un volumen de B1, ejecuta ahora `docker compose exec postgres sh /docker-entrypoint-initdb.d/01-roles.sh` una sola vez. El script crea ambos roles en una transacción. Configura las conexiones y aplica las migraciones según la sección siguiente antes de iniciar la API.

```powershell
dotnet restore
dotnet build --no-restore
dotnet run --no-build --project src/FinGenius.Api -- --environment Development --urls http://127.0.0.1:5080
```

Desde otra terminal, comprueba la API e inicia el Worker.

```powershell
(Invoke-WebRequest -UseBasicParsing http://127.0.0.1:5080/api/salud).Content
dotnet run --no-build --project src/FinGenius.Worker
```

Salud devuelve `{"estado":"ok"}`. El documento OpenAPI está en `/openapi/v1.json` en entorno `Development`. PostgreSQL escucha en el puerto local 5432 y Mailpit recibe SMTP en 1025. Abre la bandeja de correo en [Mailpit local](http://127.0.0.1:8025).

Detén cada proceso .NET con Ctrl+C. Ejecuta `docker compose down` para detener los contenedores y conservar el volumen de PostgreSQL.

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
    @{ 'ConnectionStrings:FinGenius' = Get-ConexionLocal 'fingenius_app' } |
        ConvertTo-Json | dotnet user-secrets set --project src/FinGenius.Api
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

## Verificación

```powershell
dotnet format --verify-no-changes
dotnet build
dotnet test
```

Las pruebas de identidad comparten un contenedor `postgres:16`. Para ejecutarlas por separado usa `dotnet test --filter "Categoria=Docker"`. Para las pruebas que funcionan sin Docker usa `dotnet test --filter "Categoria!=Docker"`.

Azure Pipelines ejecuta estas comprobaciones y publica los resultados de xUnit. Si usas Azure Repos, asocia el pipeline a la política de validación de compilación de las ramas de destino para activar las comprobaciones en PR. [Configuración en Azure Repos](https://learn.microsoft.com/azure/devops/repos/git/branch-policies#build-validation)
