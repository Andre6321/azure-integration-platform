targetScope = 'resourceGroup'

// ---------------------------------------------------------------------------
// Order Integration Platform - root deployment.
// Composes small, single-purpose modules in the spirit of Azure Verified
// Modules: each resource type lives in its own file, wired together here.
// Messaging, storage and secrets all use managed identity, so no keys or
// connection strings are deployed for the application's own dependencies.
// ---------------------------------------------------------------------------

@description('Short base name used as a prefix for resources (3-11 chars).')
@minLength(3)
@maxLength(11)
param namePrefix string

@description('Environment short name.')
@allowed([
  'dev'
  'tst'
  'prd'
])
param environment string = 'dev'

@description('Azure region. Defaults to the resource group location.')
param location string = resourceGroup().location

var suffix = '${namePrefix}-${environment}'
var tags = {
  workload: 'order-integration'
  environment: environment
  managedBy: 'bicep'
}

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: {
    suffix: suffix
    location: location
    tags: tags
  }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    namePrefix: namePrefix
    environment: environment
    location: location
    tags: tags
  }
}

module serviceBus 'modules/servicebus.bicep' = {
  name: 'serviceBus'
  params: {
    suffix: suffix
    location: location
    tags: tags
  }
}

module eventGrid 'modules/eventgrid.bicep' = {
  name: 'eventGrid'
  params: {
    suffix: suffix
    location: location
    tags: tags
  }
}

@description('Value stored in Key Vault and consumed by the processor as a Key Vault reference.')
@secure()
param processingTier string

module keyVault 'modules/keyvault.bicep' = {
  name: 'keyVault'
  params: {
    suffix: suffix
    location: location
    tags: tags
    processingTierValue: processingTier
  }
}

module orderApi 'modules/functionApp.bicep' = {
  name: 'orderApi'
  params: {
    appName: 'orderapi-${suffix}'
    location: location
    tags: tags
    storageAccountName: storage.outputs.accountName
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    appSettings: [
      {
        name: 'ServiceBus__fullyQualifiedNamespace'
        value: serviceBus.outputs.fullyQualifiedNamespace
      }
      {
        name: 'ServiceBus:OrdersQueue'
        value: serviceBus.outputs.ordersQueueName
      }
      {
        name: 'Storage:BlobEndpoint'
        value: storage.outputs.blobEndpoint
      }
    ]
  }
}

module orderProcessor 'modules/functionApp.bicep' = {
  name: 'orderProcessor'
  params: {
    appName: 'orderproc-${suffix}'
    location: location
    tags: tags
    storageAccountName: storage.outputs.accountName
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    appSettings: [
      {
        name: 'ServiceBus__fullyQualifiedNamespace'
        value: serviceBus.outputs.fullyQualifiedNamespace
      }
      {
        name: 'ServiceBus:OrdersQueue'
        value: serviceBus.outputs.ordersQueueName
      }
      {
        name: 'Storage:BlobEndpoint'
        value: storage.outputs.blobEndpoint
      }
      {
        name: 'EventGrid:TopicEndpoint'
        value: eventGrid.outputs.topicEndpoint
      }
      {
        // Configuration delivered as a Key Vault reference: the runtime resolves
        // the secret at startup using the app's managed identity.
        name: 'Processing:Tier'
        value: '@Microsoft.KeyVault(SecretUri=${keyVault.outputs.processingTierSecretUri})'
      }
    ]
  }
}

module notificationHandler 'modules/functionApp.bicep' = {
  name: 'notificationHandler'
  params: {
    appName: 'ordernotify-${suffix}'
    location: location
    tags: tags
    storageAccountName: storage.outputs.accountName
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    appSettings: [
      {
        name: 'Storage:BlobEndpoint'
        value: storage.outputs.blobEndpoint
      }
    ]
  }
}

// API Management gateway in front of the Order API.
module apim 'modules/apim.bicep' = {
  name: 'apim'
  params: {
    suffix: suffix
    location: location
    tags: tags
    orderApiHostName: orderApi.outputs.defaultHostName
  }
}

// Low-code routing path for order summaries.
module logicApp 'modules/logicapp.bicep' = {
  name: 'logicApp'
  params: {
    suffix: suffix
    location: location
    tags: tags
  }
}

// Subscribe the Notification Handler to the OrderProcessed events.
module eventSubscription 'modules/eventSubscription.bicep' = {
  name: 'eventSubscription'
  params: {
    topicName: eventGrid.outputs.name
    functionAppName: notificationHandler.outputs.name
    functionName: 'HandleOrderProcessed'
  }
}

// Least-privilege data-plane RBAC for every managed identity.
module rbac 'modules/rbac.bicep' = {
  name: 'rbac'
  params: {
    serviceBusName: serviceBus.outputs.name
    eventGridTopicName: eventGrid.outputs.name
    storageAccountName: storage.outputs.accountName
    keyVaultName: keyVault.outputs.name
    orderApiPrincipalId: orderApi.outputs.principalId
    orderProcessorPrincipalId: orderProcessor.outputs.principalId
    notificationPrincipalId: notificationHandler.outputs.principalId
  }
}

output orderApiHostName string = orderApi.outputs.defaultHostName
output apimGatewayUrl string = apim.outputs.gatewayUrl
output serviceBusNamespace string = serviceBus.outputs.fullyQualifiedNamespace
output eventGridTopicEndpoint string = eventGrid.outputs.topicEndpoint
output blobEndpoint string = storage.outputs.blobEndpoint
output keyVaultUri string = keyVault.outputs.uri
output logicAppName string = logicApp.outputs.name
