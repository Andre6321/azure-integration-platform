targetScope = 'resourceGroup'

// ---------------------------------------------------------------------------
// Order Integration Platform - root deployment.
// Composes small, single-purpose modules in the spirit of Azure Verified
// Modules: each resource type lives in its own file, wired together here.
// Messaging uses managed identity end to end, so no secrets are deployed.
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
        name: 'EventGrid:TopicEndpoint'
        value: eventGrid.outputs.topicEndpoint
      }
    ]
  }
}

// Least-privilege data-plane RBAC for each app's managed identity.
module rbac 'modules/rbac.bicep' = {
  name: 'rbac'
  params: {
    serviceBusName: serviceBus.outputs.name
    eventGridTopicName: eventGrid.outputs.name
    orderApiPrincipalId: orderApi.outputs.principalId
    orderProcessorPrincipalId: orderProcessor.outputs.principalId
  }
}

output orderApiHostName string = orderApi.outputs.defaultHostName
output orderProcessorName string = orderProcessor.outputs.name
output serviceBusNamespace string = serviceBus.outputs.fullyQualifiedNamespace
output eventGridTopicEndpoint string = eventGrid.outputs.topicEndpoint
