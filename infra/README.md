# Despliegue en Azure

> **Sin validar.** Nadie ha compilado ni desplegado esta plantilla todavía. Antes de usarla ejecuta
> `az bicep build` y `az deployment group what-if`. Lo que sí se probó está al final.

`main.bicep` crea en East US 2, con los planes más pequeños: Container Apps (API, Worker y un trabajo que migra la
base), PostgreSQL 16 sin acceso público, Key Vault, registro de imágenes, almacén del llavero de Data Protection y
registros. El contenedor web lo agrega el responsable de pantallas. Application Insights queda pendiente: por ahora los
registros en JSON llegan a Log Analytics.

**Cuesta créditos aunque nadie use la app.** PostgreSQL, el registro de imágenes y el Worker cobran de forma continua.
Consulta el precio en la calculadora de Azure y crea una alerta de presupuesto antes de empezar. El Worker no baja a cero
porque los correos en cola no saldrían.

## Pasos

Necesitas permiso de propietario en el grupo de recursos, ya que la plantilla asigna roles. Las contraseñas van en un
archivo de parámetros **fuera del repositorio** o en variables secretas del pipeline. No uses comillas ni punto y coma en
ellas: forman parte de cadenas de conexión.

1. Crear el grupo y la base, sin aplicaciones (`desplegarAplicaciones=false`):

```powershell
az group create --name fingenius-staging --location eastus2
```

```powershell
az deployment group what-if --resource-group fingenius-staging --template-file infra/main.bicep --parameters '@C:\ruta\privada\staging.json'
```

2. Subir las tres imágenes con una etiqueta única, por ejemplo el commit. Repite con `worker` y `migrador`:

```powershell
az acr build --registry NOMBRE_REGISTRO --image api:ETIQUETA --target api .
```

3. Repetir el despliegue con `desplegarAplicaciones=true` y `etiquetaImagen=ETIQUETA`.
4. Ejecutar el migrador y comprobar que termina bien:

```powershell
az containerapp job start --name fingenius-staging-migrador --resource-group fingenius-staging
```

En el primer despliegue, la API y el Worker crean a la vez las tablas de Hangfire y uno de los dos puede registrar un error
que se resuelve solo al reintentar.

En actualizaciones, ejecuta el migrador con la imagen nueva antes de actualizar la API y el Worker.

## Decisiones

- Cada proceso tiene su identidad y lee solo sus secretos. La API no puede leer la clave del correo ni la del migrador.
- Cambiar una contraseña en los parámetros **no** la cambia en PostgreSQL si el rol ya existe: hay que hacer `ALTER ROLE`.
- No borres el llavero ni su clave: sin ellos nadie podría usar su segundo factor.
- El correo usa SMTP con TLS. Azure Communication Services lo admite, con un dominio verificado.
- Al añadir la web, el proxy de entrada debe enviar `/api/*` directamente a la API. Si el tráfico pasa antes por Next.js,
  todas las personas comparten una IP y el mismo límite de solicitudes.

## Probado

- `db/init/01-roles.sh` con un administrador sin superusuario en PostgreSQL 16, como en Azure, y ejecutado dos veces.
- Las tres imágenes juntas contra PostgreSQL 16: migración repetible, API respondiendo y Worker conectado, sin usuario root.
- Registro, acceso, recuperación, bloqueo y desbloqueo con esas imágenes, la cola real y un buzón local.
