# Azure Integration Platform

A small but production-shaped reference implementation of an **event-driven
integration** on Azure, built with C#/.NET isolated Azure Functions, Service Bus,
Event Grid, managed-identity security, Bicep infrastructure as code, and an Azure
DevOps pipeline.

It models a common real-world pattern: accept an order over HTTP, level the load
through a queue, process it asynchronously, and publish a domain event for any
number of downstream subscribers.

```
HTTP  ─►  Order API  ─►  Service Bus  ─►  Order Processor  ─►  Event Grid  ─►  subscribers
        (validate)        (queue)          (process)            (fan-out)
```

See [docs/architecture.md](docs/architecture.md) for the full diagram and the
reasoning behind each decision.

## What it demonstrates

- **Azure integration services**: Functions (HTTP and Service Bus triggers),
  Service Bus queue with dead-lettering, Event Grid custom topic.
- **Secure by default**: local auth disabled on Service Bus and Event Grid; each
  Function App uses its **system-assigned managed identity** with least-privilege
  RBAC (Data Sender / Receiver). No secrets in code or config.
- **Infrastructure as code**: modular Bicep in the spirit of Azure Verified
  Modules, one file per concern, composed in `infra/main.bicep`.
- **CI/CD**: a three-stage Azure DevOps pipeline (build + test, deploy infra,
  deploy apps) in `pipelines/azure-pipelines.yml`.
- **Tested**: unit tests for the validation logic, runnable with `dotnet test`.

## Repository layout

```
shared/Integration.Contracts   Shared Order / OrderProcessedEvent contracts
src/OrderApi                    HTTP-triggered Function: validate + enqueue
src/OrderProcessor             Service Bus-triggered Function: process + publish
tests/OrderApi.Tests           xUnit tests for the validator
infra                          Bicep (main + modules + parameters)
pipelines                      Azure DevOps multi-stage pipeline
docs                           Architecture notes + sample requests
```

## Build and test locally

Requires the .NET 8 SDK (or newer).

```bash
dotnet build
dotnet test
```

To run the Functions locally you also need the Azure Functions Core Tools and the
Azure Storage emulator (Azurite). Copy each `local.settings.example.json` to
`local.settings.json`, fill in your namespace and topic, then:

```bash
cd src/OrderApi && func start
# in another terminal
cd src/OrderProcessor && func start
```

Sample requests are in [docs/sample-order.http](docs/sample-order.http).

## Deploy to Azure

```bash
az group create -n rg-order-integration-dev -l australiaeast

az deployment group create \
  --resource-group rg-order-integration-dev \
  --template-file infra/main.bicep \
  --parameters infra/main.parameters.json
```

Then publish the two Function Apps (the pipeline does this automatically on a push
to `main`).

## Notes

This is a portfolio / reference project, deliberately scoped to stay readable while
still showing the patterns that matter in enterprise integration: asynchronous
messaging, event-driven fan-out, identity-based security, IaC and automated
delivery. It is intentionally easy to extend, for example by adding an APIM facade
in front of the API or a second Event Grid subscriber.
