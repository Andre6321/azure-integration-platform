// Least-privilege data-plane role assignments, so the apps authenticate to
// Service Bus and Event Grid with their managed identity rather than keys.

@description('Service Bus namespace name.')
param serviceBusName string

@description('Event Grid topic name.')
param eventGridTopicName string

@description('Managed identity principal id of the Order API (Service Bus sender).')
param orderApiPrincipalId string

@description('Managed identity principal id of the Order Processor (Service Bus receiver + Event Grid sender).')
param orderProcessorPrincipalId string

// Well-known built-in role definition ids.
var serviceBusDataSender = '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
var serviceBusDataReceiver = '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
var eventGridDataSender = 'd5a91429-5739-47e2-a06b-3470a27159e7'

resource serviceBus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusName
}

resource eventGridTopic 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: eventGridTopicName
}

resource apiSender 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, orderApiPrincipalId, serviceBusDataSender)
  scope: serviceBus
  properties: {
    principalId: orderApiPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', serviceBusDataSender)
  }
}

resource processorReceiver 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, orderProcessorPrincipalId, serviceBusDataReceiver)
  scope: serviceBus
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', serviceBusDataReceiver)
  }
}

resource processorEventSender 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(eventGridTopic.id, orderProcessorPrincipalId, eventGridDataSender)
  scope: eventGridTopic
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', eventGridDataSender)
  }
}
