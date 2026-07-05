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

// Function App names are deterministic, so they can be referenced at start of
// deployment (for example inside alert-query for-loops) without a module output.
var orderApiName = 'orderapi-${suffix}'
var orderProcessorName = 'orderproc-${suffix}'
var notificationHandlerName = 'ordernotify-${suffix}'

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

@description('Optional email address for alert notifications. Leave empty to deploy the Action Group with no receivers.')
param alertEmail string = ''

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
    appName: orderApiName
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
    appName: orderProcessorName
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
    appName: notificationHandlerName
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

// API Management gateway in front of the Order API. Depends on the app existing so
// the function key named value can be resolved at deployment time.
module apim 'modules/apim.bicep' = {
  name: 'apim'
  params: {
    suffix: suffix
    location: location
    tags: tags
    functionAppName: orderApi.outputs.name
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

// Subscribe the Notification Handler to the OrderProcessed events, with bounded
// retries and dead-lettering into blob storage.
module eventSubscription 'modules/eventSubscription.bicep' = {
  name: 'eventSubscription'
  params: {
    topicName: eventGrid.outputs.name
    functionAppName: notificationHandler.outputs.name
    functionName: 'HandleOrderProcessed'
    deadLetterStorageAccountName: storage.outputs.accountName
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

// ---------------------------------------------------------------------------
// Alerting: an Action Group, error-code log-query alerts, and a Service Bus
// dead-letter metric alert. The log queries match the stable error codes that
// the application logs (see Integration.Observability.ErrorCodes).
// ---------------------------------------------------------------------------

module actionGroup 'modules/actionGroup.bicep' = {
  name: 'actionGroup'
  params: {
    name: 'ag-${suffix}'
    shortName: 'OrderIntg'
    tags: tags
    emailReceiver: alertEmail
  }
}

var alertDefinitions = [
  {
    name: 'alert-processing-failed-${suffix}'
    description: 'Order processing failures (OIPRC0001) in the Order Processor.'
    severity: 1
    threshold: 1
    query: 'traces | where message has "OIPRC0001" | where severityLevel == 3 | where cloud_RoleName == "${orderProcessorName}"'
  }
  {
    name: 'alert-order-publish-failed-${suffix}'
    description: 'Order publish failures (OICOM0001) in the Order API.'
    severity: 1
    threshold: 1
    query: 'traces | where message has "OICOM0001" | where severityLevel == 3 | where cloud_RoleName == "${orderApiName}"'
  }
  {
    name: 'alert-event-publish-failed-${suffix}'
    description: 'Event publish failures (OICOM0002).'
    severity: 1
    threshold: 1
    query: 'traces | where message has "OICOM0002" | where severityLevel == 3'
  }
  {
    name: 'alert-processor-exceptions-${suffix}'
    description: 'Any exception raised by the Order Processor.'
    severity: 2
    threshold: 1
    query: 'exceptions | where cloud_RoleName == "${orderProcessorName}"'
  }
]

module logQueryAlerts 'modules/logQueryAlert.bicep' = [for definition in alertDefinitions: {
  name: 'lqa-${definition.name}'
  params: {
    name: definition.name
    location: location
    tags: tags
    scopeResourceId: monitoring.outputs.appInsightsId
    actionGroupId: actionGroup.outputs.id
    severity: definition.severity
    query: definition.query
    threshold: definition.threshold
    alertDescription: definition.description
  }
}]

module deadLetterAlert 'modules/serviceBusDeadLetterAlert.bicep' = {
  name: 'deadLetterAlert'
  params: {
    name: 'alert-sb-deadletter-${suffix}'
    serviceBusId: serviceBus.outputs.id
    actionGroupId: actionGroup.outputs.id
    severity: 1
    threshold: 1
  }
}

output orderApiHostName string = orderApi.outputs.defaultHostName
output apimGatewayUrl string = apim.outputs.gatewayUrl
output serviceBusNamespace string = serviceBus.outputs.fullyQualifiedNamespace
output eventGridTopicEndpoint string = eventGrid.outputs.topicEndpoint
output blobEndpoint string = storage.outputs.blobEndpoint
output keyVaultUri string = keyVault.outputs.uri
output logicAppName string = logicApp.outputs.name
