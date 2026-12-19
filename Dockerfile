# Construye las tres imágenes: --target api, --target worker y --target migrador.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS compilacion
WORKDIR /codigo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY .config/ .config/
COPY src/ src/
RUN dotnet tool restore \
    && dotnet publish src/FinGenius.Api -c Release -o /salida/api \
    && dotnet publish src/FinGenius.Worker -c Release -o /salida/worker
# Generar el script no abre ninguna conexión, pero la fábrica exige una cadena.
RUN FINGENIUS_CONEXION_MIGRADOR='Host=sin-conexion' dotnet ef migrations script --idempotent \
    --project src/FinGenius.Infrastructure -o /salida/migraciones.sql

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra AS api
WORKDIR /app
COPY --from=compilacion /salida/api .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FinGenius.Api.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra AS worker
WORKDIR /app
COPY --from=compilacion /salida/worker .
USER $APP_UID
ENTRYPOINT ["dotnet", "FinGenius.Worker.dll"]

# Crea los roles con el administrador y aplica las migraciones con el migrador.
FROM postgres:16 AS migrador
COPY db/init/01-roles.sh infra/migrar.sh /migracion/
COPY --from=compilacion /salida/migraciones.sql /migracion/
# La imagen de PostgreSQL no trae autoridades de certificación y hacen falta para verificar el servidor.
COPY --from=compilacion /etc/ssl/certs/ca-certificates.crt /etc/ssl/certs/
USER postgres
ENTRYPOINT ["sh", "/migracion/migrar.sh"]
