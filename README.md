# Azure Integration Platform

A production-shaped reference implementation of an **event-driven integration** on
Azure, built with C#/.NET isolated Azure Functions, API Management, Service Bus,
Event Grid, Logic Apps, Blob Storage, Key Vault, managed-identity security, Bicep
infrastructure as code, and an Azure DevOps pipeline.

It models a common real-world pattern: accept an order through a managed API, level
the load through a queue, process it asynchronously, archive each stage for audit,
and publish a domain event that a downstream handler reacts to.

```
APIM ─► Order API ─► Service Bus ─► Order Processor ─► Event Grid ─► Notification Handler
        (validate,      (queue)        (process,                       (record +
         archive,                       archive,                        notify)
         publish)                       publish)
```

See [docs/architecture.md](docs/architecture.md) for the full diagram and the
reasoning behind each decision.

## What it demonstrates

- **Azure integration services end to end**: API Management in front of HTTP
  Functions, a Service Bus queue with dead-lettering, an Event Grid custom topic
  with a filtered Azure Function subscription, and a Consumption Logic App for a
  low-code routing path.
- **Transformation at the boundary (anti-corruption layer)**: partners submit their
  own format (snake_case, nested customer, prices in cents) to `/partner-orders`; a
  dedicated transformer maps it onto the canonical model, accumulating every mapping
  error into one response, so partner quirks never leak into the platform.
- **Effectively-once processing**: Service Bus duplicate detection (MessageId = order
  id) plus an idempotency check in the processor, so redelivered messages are skipped
  and downstream events are never published twice.
- **End-to-end correlation**: `x-correlation-id` is forwarded or generated at the
  gateway, stamped onto the Service Bus message, and lifted into the consumer's log
  scope, so one id traces an order across the pipeline in App Insights.
- **Blob Storage as an audit trail**: every stage writes a JSON record to its own
  container (`received-orders`, `processed-orders`, `notifications`), protected by
  blob and container soft delete. Undeliverable Event Grid events dead-letter into
  `eventgrid-deadletters` instead of being dropped.
- **Secure by default**: Service Bus, Event Grid, Blob Storage and Key Vault all use
  each app's **system-assigned managed identity** with least-privilege RBAC. No
  secrets or connection strings for the app's dependencies live in code or config.
  The gateway authenticates to the backend with a Function key resolved at deployment
  time into a secret APIM named value, and backend-revealing headers are stripped
  from responses. Production hardening (private endpoints, VNet, access restrictions)
  is documented in [docs/architecture.md](docs/architecture.md).
- **Configuration through Key Vault**: the processor reads a setting delivered as a
  Key Vault reference, resolved at runtime by its managed identity.
- **Observability and alerting**: correlation by business context (custom dimensions),
  stable error codes matched by KQL alerts, deliberate dead-letter classification, and
  Bicep-deployed log-query and Service Bus dead-letter alerts. See
  [docs/logging-and-alerts.md](docs/logging-and-alerts.md).
- **Infrastructure as code**: modular Bicep in the spirit of Azure Verified Modules,
  one file per concern, composed in `infra/main.bicep` and validated with `bicep build`.
- **CI/CD**: a three-stage Azure DevOps pipeline (build + test, deploy infra, deploy
  apps) in `pipelines/azure-pipelines.yml`.
- **Tested**: unit tests for the validation logic, runnable with `dotnet test`.

## Repository layout

```
shared/Integration.Contracts   Shared Order / OrderProcessedEvent contracts
shared/Integration.Storage     Blob archiver used by every function
shared/Integration.Observability  Logging setup, error codes, correlation scopes
src/OrderApi                    HTTP Function: validate, archive, enqueue
src/OrderProcessor             Service Bus Function: process, archive, publish event
src/NotificationHandler        Event Grid Function: record + notify
tests/OrderApi.Tests           xUnit tests for the validator
infra                          Bicep (main + modules + parameters)
logic-apps                     Logic App workflow definition
pipelines                      Azure DevOps multi-stage pipeline
docs                           Architecture notes + sample requests
```

## Build and test locally

Requires the .NET 8 SDK (or newer).

```bash
dotnet build
dotnet test
```

To validate the infrastructure (requires the Bicep CLI):

```bash
bicep build infra/main.bicep
```

To run the Functions locally you also need the Azure Functions Core Tools and the
Azure Storage emulator (Azurite). Copy each `local.settings.example.json` to
`local.settings.json` and fill in your namespace, topic and blob endpoint. Sample
requests are in [docs/sample-order.http](docs/sample-order.http).

## Deploy to Azure

```bash
az group create -n rg-order-integration-dev -l australiaeast

az deployment group create \
  --resource-group rg-order-integration-dev \
  --template-file infra/main.bicep \
  --parameters infra/main.parameters.json
```

The Azure DevOps pipeline performs the same deployment and then publishes the three
Function Apps on a push to `main`.

## Notes

This is a portfolio / reference project, scoped to stay readable while exercising the
services and patterns that matter in enterprise integration: a managed API facade,
asynchronous messaging, event-driven fan-out, low-code orchestration, identity-based
security, durable audit, infrastructure as code and automated delivery.
