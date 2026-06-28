# Architecture

## Flow

```
                         ┌──────────────┐
   HTTP POST  ─────────► │     APIM     │   subscription + rate limiting
   /orders              └──────┬───────┘
                                ▼
                       ┌──────────────────┐   validate    ┌──────────────────┐
                       │   Order API      │─────────────► │  OrderValidator  │
                       │ (HTTP Function)  │               └──────────────────┘
                       └───┬───────────┬──┘
              archive raw  │           │ ServiceBusMessage (managed identity)
                  ▼        │           ▼
        ┌───────────────┐  │   ┌──────────────────┐
        │ Blob:         │  │   │  Service Bus     │  queue: orders (retry + DLQ)
        │ received-     │  │   └────────┬─────────┘
        │ orders        │  │            │ ServiceBusTrigger (managed identity)
        └───────────────┘  │            ▼
                           │   ┌──────────────────┐   archive    ┌───────────────┐
        Key Vault ────────────►│  Order Processor │────────────► │ Blob:         │
        (Processing:Tier   │   │  (SB Function)   │              │ processed-    │
         via KV reference) │   └────────┬─────────┘              │ orders        │
                           │            │ publish OrderProcessed └───────────────┘
                           │            ▼
                           │   ┌──────────────────┐
                           │   │   Event Grid     │  custom topic
                           │   └────────┬─────────┘
                           │            │ AzureFunction subscription (filtered)
                           │            ▼
                           │   ┌──────────────────┐   archive    ┌───────────────┐
                           │   │ Notification     │────────────► │ Blob:         │
                           │   │ Handler (EG Fn)  │              │ notifications │
                           │   └──────────────────┘              └───────────────┘
                           │
                           │   ┌──────────────────┐
                           └──►│  Logic App       │  low-code routing path
                               │ (high-value)     │  (manual-review / auto-approve)
                               └──────────────────┘

   Every component emits logs and custom events to Application Insights + Log Analytics.
```

## Why it is shaped this way

- **Queue-based load levelling.** The API does the minimum (validate, archive, enqueue)
  and returns `202 Accepted` fast. Spikes are absorbed by Service Bus rather than by the
  caller, and the processor consumes at its own pace.
- **Resilience without custom code.** Service Bus handles retries, lock renewal and
  dead-lettering (`maxDeliveryCount: 5`). Poison messages land in the dead-letter queue
  instead of blocking the pipeline.
- **Event-driven fan-out.** The processor raises an `OrderProcessed` event on Event Grid.
  The Notification Handler subscribes through a filtered Azure Function subscription, and
  further consumers can be added without changing the processor.
- **Audit at every stage.** Each stage writes a JSON record to its own blob container
  (`received-orders`, `processed-orders`, `notifications`), giving a durable, queryable
  trail of what happened to every order.
- **Identity, not secrets.** Service Bus, Event Grid, Blob Storage and Key Vault all use
  managed identity with least-privilege RBAC (`rbac.bicep`). There are no connection
  strings or keys for the application's dependencies in code, config or the repo.
- **Configuration through Key Vault.** The processor reads `Processing:Tier` from a Key
  Vault reference, resolved at runtime by its managed identity.
- **Observability.** Beyond default request logging, each function emits custom App
  Insights events (`OrderAccepted`, `OrderProcessed`, `NotificationSent`) with order
  context, so the pipeline can be followed end to end in Application Insights.

## Mapping to the Azure integration toolkit

| Concern                | Service                               |
|------------------------|---------------------------------------|
| Managed API facade     | Azure API Management (Consumption)     |
| Synchronous ingress    | Azure Functions (HTTP, isolated .NET)  |
| Asynchronous transport | Azure Service Bus (queue + DLQ)        |
| Background processing   | Azure Functions (Service Bus trigger) |
| Event distribution     | Azure Event Grid (custom topic + sub)  |
| Event handling         | Azure Functions (Event Grid trigger)   |
| Low-code orchestration | Azure Logic Apps (Consumption)         |
| Audit / document store | Azure Blob Storage                     |
| Secrets / config       | Azure Key Vault (references)           |
| Identity               | Managed identity + Azure RBAC          |
| Observability          | Application Insights + Log Analytics    |
| Infrastructure         | Bicep (modular, AVM-style)             |
| Delivery               | Azure DevOps multi-stage pipeline      |
