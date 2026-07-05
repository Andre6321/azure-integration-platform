@description('Short base name (3-11 chars). Combined with environment to form a globally unique account name.')
param namePrefix string

@description('Environment short name.')
param environment string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Blob containers used by the integration for audit, downstream records and Event Grid dead-lettering.')
param containerNames array = [
  'received-orders'
  'processed-orders'
  'notifications'
  'eventgrid-deadletters'
]

// Storage account names must be 3-24 chars, lowercase alphanumeric and globally
// unique, so we hash the resource group id into the name.
var accountName = toLower('st${namePrefix}${environment}${uniqueString(resourceGroup().id)}')

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: take(accountName, 24)
  location: location
  tags: tags
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-01-01' = {
  parent: storageAccount
  name: 'default'
  properties: {
    // Data-protection baseline: deleted blobs and containers are recoverable for 7 days.
    deleteRetentionPolicy: {
      enabled: true
      days: 7
    }
    containerDeleteRetentionPolicy: {
      enabled: true
      days: 7
    }
  }
}

resource containers 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-01-01' = [
  for name in containerNames: {
    parent: blobService
    name: name
    properties: {
      publicAccess: 'None'
    }
  }
]

output accountName string = storageAccount.name
output accountId string = storageAccount.id
output blobEndpoint string = storageAccount.properties.primaryEndpoints.blob
