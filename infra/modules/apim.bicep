@description('Resource name suffix, e.g. myapp-dev.')
param suffix string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the Order API Function App (used for backend URL and key lookup).')
param functionAppName string

@description('Publisher details required by API Management.')
param publisherEmail string = 'platform@example.com'
param publisherName string = 'Order Integration Platform'

resource functionApp 'Microsoft.Web/sites@2023-12-01' existing = {
  name: functionAppName
}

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

// The Function App requires a function key (AuthorizationLevel.Function). The key is
// resolved at deployment time and held as a secret named value, so the gateway can
// authenticate to the backend without the key ever appearing in the policy XML.
resource functionKeyNamedValue 'Microsoft.ApiManagement/service/namedValues@2023-05-01-preview' = {
  parent: apim
  name: 'order-api-function-key'
  properties: {
    displayName: 'order-api-function-key'
    secret: true
    value: listKeys('${functionApp.id}/host/default', '2023-12-01').functionKeys.default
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
    serviceUrl: 'https://${functionApp.properties.defaultHostName}/api'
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

resource submitPartnerOperation 'Microsoft.ApiManagement/service/apis/operations@2023-05-01-preview' = {
  parent: ordersApi
  name: 'submit-partner-order'
  properties: {
    displayName: 'Submit Partner Order'
    method: 'POST'
    urlTemplate: '/partner-orders'
    responses: [
      {
        statusCode: 202
        description: 'Accepted'
      }
    ]
  }
}

// Gateway policy applied to every operation on the API:
// - rate limiting per subscription
// - a correlation id is forwarded (or generated) so requests trace end to end
// - the backend function key is attached from the secret named value
// - backend-revealing headers are stripped from responses
resource apiPolicy 'Microsoft.ApiManagement/service/apis/policies@2023-05-01-preview' = {
  parent: ordersApi
  name: 'policy'
  dependsOn: [
    functionKeyNamedValue
  ]
  properties: {
    format: 'xml'
    value: '''
<policies>
  <inbound>
    <base />
    <rate-limit calls="60" renewal-period="60" />
    <set-header name="x-correlation-id" exists-action="skip">
      <value>@(Guid.NewGuid().ToString())</value>
    </set-header>
    <set-header name="x-functions-key" exists-action="override">
      <value>{{order-api-function-key}}</value>
    </set-header>
  </inbound>
  <backend>
    <base />
  </backend>
  <outbound>
    <base />
    <set-header name="X-Powered-By" exists-action="delete" />
    <set-header name="X-AspNet-Version" exists-action="delete" />
  </outbound>
  <on-error>
    <base />
  </on-error>
</policies>
'''
  }
}

output name string = apim.name
output gatewayUrl string = apim.properties.gatewayUrl
