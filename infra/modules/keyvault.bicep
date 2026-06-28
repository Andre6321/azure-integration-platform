@description('Resource name suffix, e.g. myapp-dev.')
param suffix string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Value for the processing-tier configuration secret.')
@secure()
param processingTierValue string

var vaultName = take('kv${replace(suffix, '-', '')}${uniqueString(resourceGroup().id)}', 24)

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: vaultName
  location: location
  tags: tags
  properties: {
    sku: {
      family: 'A'
      name: 'standard'
    }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
    enableSoftDelete: true
    publicNetworkAccess: 'Enabled'
  }
}

resource processingTierSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'ProcessingTier'
  properties: {
    value: processingTierValue
  }
}

output name string = vault.name
output uri string = vault.properties.vaultUri
output processingTierSecretUri string = processingTierSecret.properties.secretUri
