// Permite a una identidad leer solo los secretos indicados, no toda la bóveda.
param boveda string
param secretos string[]
param principal string
param rol string

resource almacenSecretos 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: boveda

  resource secreto 'secrets' existing = [for s in secretos: { name: s }]
}

resource leer 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for (s, i) in secretos: {
    name: guid(almacenSecretos.id, s, principal, rol)
    scope: almacenSecretos::secreto[i]
    properties: {
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rol)
      principalId: principal
      principalType: 'ServicePrincipal'
    }
  }
]
