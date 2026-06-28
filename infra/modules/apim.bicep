@description('Resource name suffix, e.g. myapp-dev.')
param suffix string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Default host name of the Order API Function App (without scheme).')
param orderApiHostName string

@description('Publisher details required by API Management.')
param publisherEmail string = 'platform@example.com'
param publisherName string = 'Order Integration Platform'

// Consumption tier keeps the gateway cheap and quick to provision for a demo.
resource apim 'Microsoft.ApiManagement/service@2023-05-01-preview' = {
  name: 'apim-${suffix}-${uniqueString(resourceGroup().id)}'
  location: location
  tags: tags
  sku: {
    name: 'Consumption'
    capacity: 0
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    publisherEmail: publisherEmail
    publisherName: publisherName
  }
}

resource ordersApi 'Microsoft.ApiManagement/service/apis@2023-05-01-preview' = {
  parent: apim
  name: 'orders-api'
  properties: {
    displayName: 'Orders API'
    path: 'orders'
    protocols: [
      'https'
    ]
    subscriptionRequired: true
    serviceUrl: 'https://${orderApiHostName}/api'
  }
}

resource submitOperation 'Microsoft.ApiManagement/service/apis/operations@2023-05-01-preview' = {
  parent: ordersApi
  name: 'submit-order'
  properties: {
    displayName: 'Submit Order'
    method: 'POST'
    urlTemplate: '/orders'
    responses: [
      {
        statusCode: 202
        description: 'Accepted'
      }
    ]
  }
}

// Gateway-level throttling, applied to every operation on the API.
resource apiPolicy 'Microsoft.ApiManagement/service/apis/policies@2023-05-01-preview' = {
  parent: ordersApi
  name: 'policy'
  properties: {
    format: 'xml'
    value: '<policies><inbound><base /><rate-limit calls="60" renewal-period="60" /></inbound><backend><base /></backend><outbound><base /></outbound><on-error><base /></on-error></policies>'
  }
}

output name string = apim.name
output gatewayUrl string = apim.properties.gatewayUrl
