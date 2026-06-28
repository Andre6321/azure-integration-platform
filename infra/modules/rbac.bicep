// Least-privilege data-plane role assignments, so every app authenticates to
// Service Bus, Event Grid, Blob Storage and Key Vault with its managed identity
// rather than with keys or connection strings.

@description('Service Bus namespace name.')
param serviceBusName string

@description('Event Grid topic name.')
param eventGridTopicName string

@description('Storage account name.')
param storageAccountName string

@description('Key Vault name.')
param keyVaultName string

@description('Order API managed identity principal id (Service Bus sender, blob writer).')
param orderApiPrincipalId string

@description('Order Processor managed identity principal id (SB receiver, Event Grid sender, blob writer, secret reader).')
param orderProcessorPrincipalId string

@description('Notification Handler managed identity principal id (blob writer).')
param notificationPrincipalId string

// Well-known built-in role definition ids.
var roles = {
  serviceBusDataSender: '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
  serviceBusDataReceiver: '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
  eventGridDataSender: 'd5a91429-5739-47e2-a06b-3470a27159e7'
  storageBlobDataContributor: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
  keyVaultSecretsUser: '4633458b-17de-408a-b874-0445c86b69e6'
}

resource serviceBus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusName
}

resource eventGridTopic 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: eventGridTopicName
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: storageAccountName
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

resource apiSbSender 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, orderApiPrincipalId, roles.serviceBusDataSender)
  scope: serviceBus
  properties: {
    principalId: orderApiPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.serviceBusDataSender)
  }
}

resource processorSbReceiver 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, orderProcessorPrincipalId, roles.serviceBusDataReceiver)
  scope: serviceBus
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.serviceBusDataReceiver)
  }
}

resource processorEventSender 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(eventGridTopic.id, orderProcessorPrincipalId, roles.eventGridDataSender)
  scope: eventGridTopic
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.eventGridDataSender)
  }
}

resource apiBlobWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, orderApiPrincipalId, roles.storageBlobDataContributor)
  scope: storageAccount
  properties: {
    principalId: orderApiPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.storageBlobDataContributor)
  }
}

resource processorBlobWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, orderProcessorPrincipalId, roles.storageBlobDataContributor)
  scope: storageAccount
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.storageBlobDataContributor)
  }
}

resource notificationBlobWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, notificationPrincipalId, roles.storageBlobDataContributor)
  scope: storageAccount
  properties: {
    principalId: notificationPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.storageBlobDataContributor)
  }
}

resource processorSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, orderProcessorPrincipalId, roles.keyVaultSecretsUser)
  scope: keyVault
  properties: {
    principalId: orderProcessorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.keyVaultSecretsUser)
  }
}
