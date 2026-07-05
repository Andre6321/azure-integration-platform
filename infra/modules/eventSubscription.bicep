@description('Event Grid topic name to subscribe to.')
param topicName string

@description('Function App that hosts the handler.')
param functionAppName string

@description('Name of the function (the [Function] name) that handles the event.')
param functionName string

@description('Storage account that receives undeliverable events.')
param deadLetterStorageAccountName string

@description('Blob container for undeliverable events.')
param deadLetterContainerName string = 'eventgrid-deadletters'

resource topic 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: topicName
}

resource functionApp 'Microsoft.Web/sites@2023-12-01' existing = {
  name: functionAppName
}

resource deadLetterStorage 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: deadLetterStorageAccountName
}

resource subscription 'Microsoft.EventGrid/topics/eventSubscriptions@2022-06-15' = {
  parent: topic
  name: 'order-processed-to-notification'
  properties: {
    destination: {
      endpointType: 'AzureFunction'
      properties: {
        resourceId: '${functionApp.id}/functions/${functionName}'
        maxEventsPerBatch: 1
      }
    }
    filter: {
      includedEventTypes: [
        'Integration.OrderProcessed'
      ]
    }
    eventDeliverySchema: 'EventGridSchema'
    // Bounded retries with a dead-letter destination: an event that cannot be
    // delivered within 24 hours lands in blob storage for triage instead of
    // being silently dropped.
    retryPolicy: {
      maxDeliveryAttempts: 10
      eventTimeToLiveInMinutes: 1440
    }
    deadLetterDestination: {
      endpointType: 'StorageBlob'
      properties: {
        resourceId: deadLetterStorage.id
        blobContainerName: deadLetterContainerName
      }
    }
  }
}
