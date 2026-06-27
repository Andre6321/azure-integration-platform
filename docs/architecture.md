# Architecture

## Flow

```
   HTTP POST /api/orders
          │
          ▼
 ┌──────────────────┐    validate     ┌──────────────────┐
 │   Order API      │───────────────► │  OrderValidator  │
 │ (HTTP-triggered  │                 └──────────────────┘
 │  Function, C#)   │
 └────────┬─────────┘
          │ ServiceBusMessage (managed identity, Data Sender)
          ▼
 ┌──────────────────┐
 │  Service Bus     │   queue: orders   (retry + dead-letter built in)
 │  (Standard)      │
 └────────┬─────────┘
          │ ServiceBusTrigger (managed identity, Data Receiver)
          ▼
 ┌──────────────────┐   publish event   ┌──────────────────┐
 │  Order Processor │─────────────────► │   Event Grid     │
 │ (SB-triggered    │  (Data Sender)    │   custom topic   │
 │  Function, C#)   │                   └────────┬─────────┘
 └──────────────────┘                            │
                                                  ▼
                                   fulfilment / billing / analytics
                                   (subscribers added independently)

 All components emit telemetry to Application Insights + Log Analytics.
```

## Why it is shaped this way

- **Queue-based load levelling.** The API does the minimum (validate, enqueue) and
  returns `202 Accepted` fast. Spikes are absorbed by Service Bus rather than by the
  caller, and the processor consumes at its own pace.
- **Resilience without custom code.** Service Bus handles retries, lock renewal and
  dead-lettering (`maxDeliveryCount: 5`). Poison messages land in the dead-letter
  queue instead of blocking the pipeline.
- **Event-driven fan-out.** The processor raises an `OrderProcessed` event on Event
  Grid. New downstream consumers subscribe to the topic without any change to the
  processor, which keeps the integration loosely coupled.
- **Identity, not secrets.** Service Bus and Event Grid have local auth disabled.
  Each Function App authenticates with its system-assigned managed identity, granted
  the least-privilege data role (Sender / Receiver) in `rbac.bicep`. There are no
  connection strings or keys in code, config or the repo.
- **Shared contract.** `Integration.Contracts` is the single definition of `Order`
  and `OrderProcessedEvent`, referenced by both Functions so they cannot drift.

## Mapping to the Azure integration toolkit

| Concern              | Service                              |
|----------------------|--------------------------------------|
| Synchronous ingress  | Azure Functions (HTTP, isolated .NET)|
| Asynchronous transport | Azure Service Bus (queue)          |
| Background processing | Azure Functions (Service Bus trigger)|
| Event distribution   | Azure Event Grid (custom topic)      |
| Secrets / identity    | Managed identity + Azure RBAC       |
| Observability        | Application Insights + Log Analytics |
| Infrastructure        | Bicep (modular, AVM-style)          |
| Delivery             | Azure DevOps multi-stage pipeline    |
