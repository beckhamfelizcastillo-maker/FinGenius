# FinGenius

Base técnica de la API y el Worker en .NET 10. Ejecuta los comandos desde la raíz del repositorio en PowerShell, con el SDK 10.0.405 y Docker Compose v2 instalados.

## Arranque local

Copia la plantilla de configuración y asigna una contraseña local a `POSTGRES_PASSWORD` en el archivo `.env` antes de continuar.

```powershell
Copy-Item .env.example .env
notepad .env
```

```powershell
docker compose up -d --wait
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

## Verificación

```powershell
dotnet format --verify-no-changes
dotnet build
dotnet test
```

Azure Pipelines ejecuta estas comprobaciones y publica los resultados de xUnit. Si usas Azure Repos, asocia el pipeline a la política de validación de compilación de las ramas de destino para activar las comprobaciones en PR. [Configuración en Azure Repos](https://learn.microsoft.com/azure/devops/repos/git/branch-policies#build-validation)
