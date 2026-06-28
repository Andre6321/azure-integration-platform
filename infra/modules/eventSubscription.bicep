@description('Event Grid topic name to subscribe to.')
param topicName string

@description('Function App that hosts the handler.')
param functionAppName string

@description('Name of the function (the [Function] name) that handles the event.')
param functionName string

resource topic 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: topicName
}

resource functionApp 'Microsoft.Web/sites@2023-12-01' existing = {
  name: functionAppName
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
  }
}
