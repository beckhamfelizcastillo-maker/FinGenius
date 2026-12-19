// Infraestructura de FinGenius en Azure. Pasos de uso y costos en infra/README.md.
targetScope = 'resourceGroup'

@allowed(['staging', 'produccion'])
param entorno string
param ubicacion string = 'eastus2'

@description('En el primer despliegue debe ser false: las imágenes se suben al registro que se crea aquí.')
param desplegarAplicaciones bool = false
@description('Etiqueta de las imágenes api, worker y migrador.')
param etiquetaImagen string = ''

@secure()
param claveAdministradorBd string
@secure()
param claveMigradorBd string
@secure()
param claveAppBd string
@secure()
param claveTrabajosBd string
@secure()
@description('HMAC de los códigos: base64 de 32 bytes o más.')
param claveCodigos string

@description('Origen público de la web, con https y sin barra final.')
param origenWeb string
param correoHost string
param correoPuerto int = 587
param correoRemitente string
param correoUsuario string
@secure()
param correoContrasena string

var sufijo = take(uniqueString(resourceGroup().id, entorno), 8)
var nombre = 'fingenius-${entorno}'
var baseDatos = 'fingenius'
var administradorBd = 'fgadmin'
var esProduccion = entorno == 'produccion'

// Roles integrados de Azure.
var rolAcrPull = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var rolLeerSecretos = '4633458b-17de-408a-b874-0445c86b69e6'
var rolCifrarClaves = 'e147488a-f6f5-4113-8e2d-b22465e65bf6'
var rolEscribirBlobs = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource registros 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${nombre}-logs'
  location: ubicacion
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: 1 }
  }
}

resource red 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: '${nombre}-red'
  location: ubicacion
  properties: {
    addressSpace: { addressPrefixes: ['10.20.0.0/16'] }
    subnets: [
      {
        name: 'aplicaciones'
        properties: {
          addressPrefix: '10.20.0.0/24'
          delegations: [{ name: 'aca', properties: { serviceName: 'Microsoft.App/environments' } }]
        }
      }
      {
        name: 'datos'
        properties: {
          addressPrefix: '10.20.1.0/28'
          delegations: [{ name: 'pg', properties: { serviceName: 'Microsoft.DBforPostgreSQL/flexibleServers' } }]
        }
      }
    ]
  }

  resource subredAplicaciones 'subnets' existing = { name: 'aplicaciones' }
  resource subredDatos 'subnets' existing = { name: 'datos' }
}

resource dnsBd 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: '${nombre}.private.postgres.database.azure.com'
  location: 'global'

  resource enlace 'virtualNetworkLinks' = {
    name: 'red'
    location: 'global'
    properties: {
      registrationEnabled: false
      virtualNetwork: { id: red.id }
    }
  }
}

// Sin acceso público: solo se llega desde la red virtual.
resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${nombre}-bd-${sufijo}'
  location: ubicacion
  sku: { name: 'Standard_B1ms', tier: 'Burstable' }
  properties: {
    version: '16'
    administratorLogin: administradorBd
    administratorLoginPassword: claveAdministradorBd
    storage: { storageSizeGB: 32, autoGrow: 'Disabled' }
    backup: { backupRetentionDays: esProduccion ? 14 : 7, geoRedundantBackup: 'Disabled' }
    highAvailability: { mode: 'Disabled' }
    network: {
      delegatedSubnetResourceId: red::subredDatos.id
      privateDnsZoneArmResourceId: dnsBd.id
    }
  }
  dependsOn: [dnsBd::enlace]

  resource bd 'databases' = {
    name: baseDatos
    properties: { charset: 'UTF8', collation: 'en_US.utf8' }
  }
}

resource registro 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'fingenius${entorno}${sufijo}'
  location: ubicacion
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource identidadApi 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${nombre}-api'
  location: ubicacion
}

resource identidadWorker 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${nombre}-worker'
  location: ubicacion
}

resource identidadMigrador 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${nombre}-migrador'
  location: ubicacion
}

resource almacen 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'fgclaves${sufijo}'
  location: ubicacion
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }

  resource blobs 'blobServices' = {
    name: 'default'
    properties: {
      isVersioningEnabled: true
      deleteRetentionPolicy: { enabled: true, days: 30 }
    }

    // Llavero de Data Protection: si se pierde, nadie puede usar su TOTP.
    resource llavero 'containers' = { name: 'llavero' }
  }
}

resource boveda 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'fg-${sufijo}'
  location: ubicacion
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    enablePurgeProtection: true
  }

  resource claveLlavero 'keys' = {
    name: 'llavero'
    properties: { kty: 'RSA', keySize: 3072, keyOps: ['wrapKey', 'unwrapKey'] }
  }

  resource secretoAdministrador 'secrets' = {
    name: 'bd-administrador'
    properties: { value: claveAdministradorBd }
  }
  resource secretoMigrador 'secrets' = {
    name: 'bd-migrador'
    properties: { value: claveMigradorBd }
  }
  resource secretoApp 'secrets' = {
    name: 'bd-app'
    properties: { value: claveAppBd }
  }
  resource secretoTrabajos 'secrets' = {
    name: 'bd-trabajos'
    properties: { value: claveTrabajosBd }
  }
  resource conexionApp 'secrets' = {
    name: 'conexion-app'
    properties: {
      value: 'Host=${postgres.properties.fullyQualifiedDomainName};Database=${baseDatos};Username=fingenius_app;Password="${claveAppBd}";SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Maximum Pool Size=10'
    }
  }
  resource conexionTrabajos 'secrets' = {
    name: 'conexion-trabajos'
    properties: {
      value: 'Host=${postgres.properties.fullyQualifiedDomainName};Database=${baseDatos};Username=fingenius_trabajos;Password="${claveTrabajosBd}";SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Maximum Pool Size=10'
    }
  }
  resource secretoCodigos 'secrets' = {
    name: 'clave-codigos'
    properties: { value: claveCodigos }
  }
  resource secretoCorreo 'secrets' = {
    name: 'correo-contrasena'
    properties: { value: correoContrasena }
  }
}

// Cada proceso lee solo sus secretos.
var secretosApi = ['conexion-app', 'conexion-trabajos', 'clave-codigos']
var secretosWorker = ['conexion-app', 'conexion-trabajos', 'clave-codigos', 'correo-contrasena']
var secretosMigrador = ['bd-administrador', 'bd-migrador', 'bd-app', 'bd-trabajos']

module permisosApi 'permisos-secretos.bicep' = {
  name: 'permisos-api'
  params: { boveda: boveda.name, secretos: secretosApi, principal: identidadApi.properties.principalId, rol: rolLeerSecretos }
  dependsOn: [boveda::conexionApp, boveda::conexionTrabajos, boveda::secretoCodigos]
}

module permisosWorker 'permisos-secretos.bicep' = {
  name: 'permisos-worker'
  params: { boveda: boveda.name, secretos: secretosWorker, principal: identidadWorker.properties.principalId, rol: rolLeerSecretos }
  dependsOn: [boveda::conexionApp, boveda::conexionTrabajos, boveda::secretoCodigos, boveda::secretoCorreo]
}

module permisosMigrador 'permisos-secretos.bicep' = {
  name: 'permisos-migrador'
  params: { boveda: boveda.name, secretos: secretosMigrador, principal: identidadMigrador.properties.principalId, rol: rolLeerSecretos }
  dependsOn: [boveda::secretoAdministrador, boveda::secretoMigrador, boveda::secretoApp, boveda::secretoTrabajos]
}

var principales = [
  identidadApi.properties.principalId
  identidadWorker.properties.principalId
  identidadMigrador.properties.principalId
]

resource descargarImagenes 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for (id, i) in ['api', 'worker', 'migrador']: {
    name: guid(registro.id, id, rolAcrPull)
    scope: registro
    properties: {
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolAcrPull)
      principalId: principales[i]
      principalType: 'ServicePrincipal'
    }
  }
]

resource usarLlavero 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(almacen.id, 'api', rolEscribirBlobs)
  scope: almacen::blobs::llavero
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolEscribirBlobs)
    principalId: identidadApi.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource cifrarLlavero 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(boveda.id, 'api', rolCifrarClaves)
  scope: boveda::claveLlavero
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolCifrarClaves)
    principalId: identidadApi.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource ambiente 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${nombre}-ambiente'
  location: ubicacion
  properties: {
    vnetConfiguration: { infrastructureSubnetId: red::subredAplicaciones.id }
    workloadProfiles: [{ name: 'Consumption', workloadProfileType: 'Consumption' }]
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: registros.properties.customerId
        sharedKey: registros.listKeys().primarySharedKey
      }
    }
  }
}

var urlSecretos = '${boveda.properties.vaultUri}secrets/'
var entornoComun = [
  { name: 'ConnectionStrings__FinGenius', secretRef: 'conexion-app' }
  { name: 'ConnectionStrings__Trabajos', secretRef: 'conexion-trabajos' }
  { name: 'Identidad__ClaveCodigos', secretRef: 'clave-codigos' }
  { name: 'Identidad__OrigenWeb', value: origenWeb }
]

resource api 'Microsoft.App/containerApps@2024-03-01' = if (desplegarAplicaciones) {
  name: '${nombre}-api'
  location: ubicacion
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidadApi.id}': {} } }
  properties: {
    environmentId: ambiente.id
    workloadProfileName: 'Consumption'
    configuration: {
      ingress: { external: true, targetPort: 8080, allowInsecure: false }
      registries: [{ server: registro.properties.loginServer, identity: identidadApi.id }]
      secrets: [for s in secretosApi: { name: s, keyVaultUrl: '${urlSecretos}${s}', identity: identidadApi.id }]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: '${registro.properties.loginServer}/api:${etiquetaImagen}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: concat(entornoComun, [
            // La API solo recibe tráfico del proxy de Container Apps, que informa la IP real del cliente.
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            { name: 'AZURE_CLIENT_ID', value: identidadApi.properties.clientId }
            { name: 'DataProtection__Blob', value: '${almacen.properties.primaryEndpoints.blob}llavero/llavero.xml' }
            { name: 'DataProtection__Clave', value: boveda::claveLlavero.properties.keyUri }
          ])
          probes: [
            { type: 'Liveness', httpGet: { path: '/api/salud', port: 8080 }, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/api/salud', port: 8080 }, periodSeconds: 10 }
          ]
        }
      ]
      scale: { minReplicas: esProduccion ? 1 : 0, maxReplicas: esProduccion ? 3 : 1 }
    }
  }
  dependsOn: [permisosApi, descargarImagenes, usarLlavero, cifrarLlavero]
}

// Siempre activo: si bajara a cero, los correos en cola no saldrían.
resource worker 'Microsoft.App/containerApps@2024-03-01' = if (desplegarAplicaciones) {
  name: '${nombre}-worker'
  location: ubicacion
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidadWorker.id}': {} } }
  properties: {
    environmentId: ambiente.id
    workloadProfileName: 'Consumption'
    configuration: {
      registries: [{ server: registro.properties.loginServer, identity: identidadWorker.id }]
      secrets: [for s in secretosWorker: { name: s, keyVaultUrl: '${urlSecretos}${s}', identity: identidadWorker.id }]
    }
    template: {
      containers: [
        {
          name: 'worker'
          image: '${registro.properties.loginServer}/worker:${etiquetaImagen}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: concat(entornoComun, [
            { name: 'Correo__Host', value: correoHost }
            { name: 'Correo__Puerto', value: string(correoPuerto) }
            { name: 'Correo__Remitente', value: correoRemitente }
            { name: 'Correo__Seguridad', value: 'StartTls' }
            { name: 'Correo__Usuario', value: correoUsuario }
            { name: 'Correo__Contrasena', secretRef: 'correo-contrasena' }
          ])
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
  dependsOn: [permisosWorker, descargarImagenes]
}

// Se inicia a mano o desde el pipeline antes de actualizar la API y el Worker.
resource migrador 'Microsoft.App/jobs@2024-03-01' = if (desplegarAplicaciones) {
  name: '${nombre}-migrador'
  location: ubicacion
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidadMigrador.id}': {} } }
  properties: {
    environmentId: ambiente.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      replicaTimeout: 600
      replicaRetryLimit: 0
      registries: [{ server: registro.properties.loginServer, identity: identidadMigrador.id }]
      secrets: [for s in secretosMigrador: { name: s, keyVaultUrl: '${urlSecretos}${s}', identity: identidadMigrador.id }]
    }
    template: {
      containers: [
        {
          name: 'migrador'
          image: '${registro.properties.loginServer}/migrador:${etiquetaImagen}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'PGHOST', value: postgres.properties.fullyQualifiedDomainName }
            { name: 'PGSSLMODE', value: 'verify-full' }
            { name: 'PGSSLROOTCERT', value: '/etc/ssl/certs/ca-certificates.crt' }
            { name: 'POSTGRES_USER', value: administradorBd }
            { name: 'POSTGRES_DB', value: baseDatos }
            { name: 'POSTGRES_PASSWORD', secretRef: 'bd-administrador' }
            { name: 'FINGENIUS_MIGRADOR_PASSWORD', secretRef: 'bd-migrador' }
            { name: 'FINGENIUS_APP_PASSWORD', secretRef: 'bd-app' }
            { name: 'FINGENIUS_TRABAJOS_PASSWORD', secretRef: 'bd-trabajos' }
          ]
        }
      ]
    }
  }
  dependsOn: [permisosMigrador, descargarImagenes]
}

output registroImagenes string = registro.properties.loginServer
output urlApi string = desplegarAplicaciones ? 'https://${api!.properties.configuration.ingress!.fqdn}' : ''
