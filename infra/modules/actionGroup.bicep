@description('Action Group resource name.')
param name string

@description('Short name shown in notifications (max 12 chars).')
@maxLength(12)
param shortName string

@description('Tags applied to the resource.')
param tags object

@description('Optional email address to notify. Leave empty to create the group with no receivers.')
param emailReceiver string = ''

resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: name
  location: 'global'
  tags: tags
  properties: {
    groupShortName: shortName
    enabled: true
    emailReceivers: empty(emailReceiver) ? [] : [
      {
        name: 'primary'
        emailAddress: emailReceiver
        useCommonAlertSchema: true
      }
    ]
  }
}

output id string = actionGroup.id
output name string = actionGroup.name
