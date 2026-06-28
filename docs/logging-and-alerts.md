# Logging & Alerts

The platform follows a deliberate observability contract so that operational alerts
are accurate and every log line can be traced back to a business context.

## The contract

- **Correlation by business context.** Each function opens an `ILogger` scope
  (`BeginContextScope`) carrying the order and customer ids. Because the App Insights
  logger is configured with `IncludeScopes = true`, those values appear on every log
  and exception as custom dimensions prefixed with `context_` (for example
  `customDimensions.context_orderId`).
- **Stable error codes.** Failures are logged with fixed codes from
  `Integration.Observability.ErrorCodes` (for example `OICOM0001`, `OIPRC0001`,
  `OIGEN9999`). The code is part of the message text, so KQL alerts match it with
  `traces | where message has "OIxxxx"`.
- **Information logs actually reach App Insights.** `RemoveApplicationInsightsLoggerFilter`
  strips the provider's default Warning+ rule that would otherwise drop Information
  and Trace logs before they are recorded. This is the single most commonly missed
  step, and without it the error-code alerts never match.
- **Sampling never hides failures.** `host.json` enables adaptive sampling but excludes
  `Request` and `Exception`, so exception-count alerts stay accurate under load.
- **Deliberate dead-lettering.** The Order Processor turns off auto-complete and settles
  each message itself (`ServiceBusMessageHandler`): unreadable messages are dead-lettered,
  transient downstream failures are abandoned for retry, and anything else is dead-lettered
  with a stamped reason and error code.

## What is wired

| Concern | Implementation |
|---|---|
| AI bootstrap | `Integration.Observability.ObservabilityExtensions` (`AddIntegrationObservability`, `AddIntegrationLogging`) |
| Error codes | `Integration.Observability.ErrorCodes` |
| Correlation | `LogScopeExtensions.BeginContextScope` + `IncludeScopes` |
| Log levels | each app's `appsettings.json` and `host.json` |
| DLQ classification | `OrderProcessor.Messaging.ServiceBusMessageHandler` |
| Action Group | `infra/modules/actionGroup.bicep` |
| Error-code alerts | `infra/modules/logQueryAlert.bicep` (looped in `main.bicep`) |
| Dead-letter alert | `infra/modules/serviceBusDeadLetterAlert.bicep` |

## DLQ classification

| Failure | Action | Why |
|---|---|---|
| Message is not valid JSON / not an Order | Dead-letter (`OIVAL0002`) | Replaying will never succeed |
| Transient storage or Event Grid failure | Abandon | Service Bus redelivers, then dead-letters after max delivery count |
| Anything else | Dead-letter (`OIGEN9999`) | Defensive default with a stamped reason |

## Alerts deployed

- **Order processing failures** — `traces | where message has "OIPRC0001" | where severityLevel == 3`
- **Order publish failures** — `traces | where message has "OICOM0001" | where severityLevel == 3`
- **Event publish failures** — `traces | where message has "OICOM0002" | where severityLevel == 3`
- **Any processor exception** — `exceptions | where cloud_RoleName == "<processor app>"`
- **Service Bus dead-letter** — metric alert on `DeadletteredMessages >= 1`

Pass `alertEmail` at deployment to have the Action Group notify an address; leave it
empty to deploy the group with no receivers.

## Verifying after deployment

1. Send a known-good order and confirm Information logs appear in App Insights Logs
   (proves the logger filter was removed):
   `traces | where cloud_RoleName == "<app>" | order by timestamp desc | take 20`
2. Confirm custom dimensions are populated:
   `traces | extend orderId = tostring(customDimensions.context_orderId) | where isnotempty(orderId)`
3. Send an intentionally invalid message and confirm it lands in the dead-letter
   sub-queue and the dead-letter alert fires.
