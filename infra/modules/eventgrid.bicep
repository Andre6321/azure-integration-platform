@description('Resource name suffix, e.g. myapp-dev.')
param suffix string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

resource topic 'Microsoft.EventGrid/topics@2022-06-15' = {
  name: 'evgt-${suffix}'
  location: location
  tags: tags
  properties: {
    inputSchema: 'EventGridSchema'
    publicNetworkAccess: 'Enabled'
    disableLocalAuth: true
  }
}

output name string = topic.name
output topicEndpoint string = topic.properties.endpoint
output id string = topic.id
