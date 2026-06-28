@description('Resource name suffix, e.g. myapp-dev.')
param suffix string

@description('Azure region.')
param location string

@description('Tags applied to every resource.')
param tags object

// A Consumption Logic App that provides a low-code routing path for order
// summaries: high-value orders are flagged for manual review, the rest are
// auto-approved. The workflow definition is kept as its own JSON file so it can
// be edited in the Logic Apps designer and version-controlled alongside the code.
resource workflow 'Microsoft.Logic/workflows@2019-05-01' = {
  name: 'logic-order-routing-${suffix}'
  location: location
  tags: tags
  properties: {
    state: 'Enabled'
    definition: loadJsonContent('../../logic-apps/high-value-routing.workflow.json')
  }
}

output name string = workflow.name
