@description('Alert rule name.')
param name string

@description('Location. Must match the Application Insights / Log Analytics region.')
param location string = resourceGroup().location

@description('Tags applied to the resource.')
param tags object

@description('Resource ID of the Application Insights component the query runs against.')
param scopeResourceId string

@description('Action Group resource ID to notify.')
param actionGroupId string

@description('Alert severity (0 = critical .. 4 = verbose).')
@allowed([ 0, 1, 2, 3, 4 ])
param severity int

@description('KQL query whose result count drives the alert.')
param query string

@description('Result-count threshold at which the alert fires (operator is GreaterThanOrEqual).')
param threshold int = 1

@description('Description shown in the portal.')
param alertDescription string = 'Log-query alert.'

@allowed([ 'PT5M', 'PT10M', 'PT15M', 'PT30M', 'PT1H' ])
param windowSize string = 'PT15M'

@allowed([ 'PT5M', 'PT10M', 'PT15M', 'PT30M', 'PT1H' ])
param evaluationFrequency string = 'PT15M'

resource alert 'Microsoft.Insights/scheduledQueryRules@2022-06-15' = {
  name: name
  location: location
  tags: tags
  kind: 'LogAlert'
  properties: {
    description: alertDescription
    severity: severity
    enabled: true
    scopes: [ scopeResourceId ]
    evaluationFrequency: evaluationFrequency
    windowSize: windowSize
    criteria: {
      allOf: [
        {
          query: query
          timeAggregation: 'Count'
          operator: 'GreaterThanOrEqual'
          threshold: threshold
          failingPeriods: {
            numberOfEvaluationPeriods: 1
            minFailingPeriodsToAlert: 1
          }
        }
      ]
    }
    autoMitigate: false
    actions: {
      actionGroups: [ actionGroupId ]
    }
  }
}
