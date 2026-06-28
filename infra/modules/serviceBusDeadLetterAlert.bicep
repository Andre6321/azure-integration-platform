@description('Alert rule name.')
param name string

@description('Service Bus namespace resource ID.')
param serviceBusId string

@description('Action Group resource ID to notify.')
param actionGroupId string

@description('Alert severity (0 = critical .. 4 = verbose).')
@allowed([ 0, 1, 2, 3, 4 ])
param severity int = 1

@description('DeadletteredMessages threshold at which the alert fires.')
param threshold int = 1

@allowed([ 'PT1M', 'PT5M', 'PT15M', 'PT30M', 'PT1H', 'PT6H', 'PT12H', 'P1D' ])
param windowSize string = 'PT30M'

@allowed([ 'PT1M', 'PT5M', 'PT15M', 'PT30M', 'PT1H' ])
param evaluationFrequency string = 'PT15M'

resource alert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: name
  location: 'global'
  properties: {
    description: 'Dead-lettered messages on the Service Bus namespace reached the threshold.'
    severity: severity
    enabled: true
    scopes: [ serviceBusId ]
    evaluationFrequency: evaluationFrequency
    windowSize: windowSize
    targetResourceType: 'Microsoft.ServiceBus/namespaces'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'DeadLetteredMessages'
          metricName: 'DeadletteredMessages'
          metricNamespace: 'Microsoft.ServiceBus/namespaces'
          operator: 'GreaterThanOrEqual'
          threshold: threshold
          timeAggregation: 'Total'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    autoMitigate: true
    actions: [
      {
        actionGroupId: actionGroupId
      }
    ]
  }
}
