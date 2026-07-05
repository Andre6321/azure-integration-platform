# Architecture

## Flow

```
                         ┌──────────────┐
   HTTP POST  ─────────► │     APIM     │   subscription + rate limiting +
   /orders               └──────┬───────┘   correlation id + function key
   /partner-orders              ▼
                       ┌──────────────────┐  transform    ┌──────────────────┐
                       │   Order API      │─────────────► │ PartnerOrder     │
                       │ (HTTP Functions) │  (partner     │ Transformer      │
                       └───┬───────────┬──┘   route)      │ (anti-corruption)│
              archive raw  │           │                  └──────────────────┘
                  ▼        │           │ ServiceBusMessage (managed identity,
        ┌───────────────┐  │           ▼  MessageId = order id, context_* props)
        │ Blob:         │  │   ┌──────────────────┐
        │ received-     │  │   │  Service Bus     │  queue: orders
        │ orders        │  │   │  (dup detection) │  (retry + DLQ)
        └───────────────┘  │   └────────┬─────────┘
                           │            │ ServiceBusTrigger (manual settlement)
                           │            ▼
                           │   ┌──────────────────┐  idempotency   ┌───────────────┐
        Key Vault ────────────►│  Order Processor │──────────────► │ Blob:         │
        (Processing:Tier   │   │  (SB Function)   │  check + write │ processed-    │
         via KV reference) │   └────────┬─────────┘                │ orders        │
                           │            │ publish OrderProcessed   └───────────────┘
                           │            ▼
                           │   ┌──────────────────┐   undeliverable ┌───────────────┐
                           │   │   Event Grid     │───────────────► │ Blob:         │
                           │   └────────┬─────────┘  (10 attempts,  │ eventgrid-    │
                           │            │             24h TTL)      │ deadletters   │
                           │            ▼                           └───────────────┘
                           │   ┌──────────────────┐   archive    ┌───────────────┐
                           │   │ Notification     │────────────► │ Blob:         │
                           │   │ Handler (EG Fn)  │              │ notifications │
                           │   └──────────────────┘              └───────────────┘
                           │
                           │   ┌──────────────────┐
                           └──►│  Logic App       │  low-code routing path
                               │ (high-value)     │  (manual-review / auto-approve)
                               └──────────────────┘

   Every component emits logs to Application Insights + Log Analytics, correlated by
   a single correlation id that flows from the gateway through the queue.
```

## Why it is shaped this way

- **Anti-corruption layer.** Partners submit their own format (snake_case, nested
  customer, prices in cents, string quantities) to `/partner-orders`. A dedicated
  transformer maps it onto the canonical `Order` at the boundary, accumulating every
  mapping error into one actionable response. Partner quirks never travel past the
  edge, and the rest of the platform only ever sees the canonical model.
- **Queue-based load levelling.** The API does the minimum (transform, validate,
  archive, enqueue) and returns `202 Accepted` fast. Spikes are absorbed by Service
  Bus rather than by the caller.
- **Duplicate handling, twice.** Service Bus duplicate detection (MessageId = order
  id, 10-minute window) drops broker-level duplicates; the processor also checks the
  processed-orders container before doing work, so a redelivered message is skipped
  and the OrderProcessed event is never published twice. At-least-once delivery plus
  idempotent processing gives effectively-once behaviour.
- **Resilience without custom code.** Service Bus handles retries, lock renewal and
  dead-lettering (`maxDeliveryCount: 5`). The Event Grid subscription has bounded
  retries (10 attempts over 24 hours) and dead-letters undeliverable events into
  blob storage instead of dropping them.
- **End-to-end correlation.** The gateway forwards or generates `x-correlation-id`;
  the API logs under it and stamps it onto the Service Bus message as a `context_`
  application property; the processor lifts every `context_` property into its own
  log scope. One id traces an order across the whole pipeline in App Insights.
- **Audit at every stage.** Each stage writes a JSON record to its own blob container
  (`received-orders`, `processed-orders`, `notifications`), giving a durable,
  queryable trail. Blob and container soft delete (7 days) protect the trail.
- **Identity, not secrets.** Service Bus, Event Grid, Blob Storage and Key Vault all
  use managed identity with least-privilege RBAC (`rbac.bicep`). The one unavoidable
  key, the Function host key APIM needs, is resolved at deployment time into a secret
  APIM named value and never appears in code, config or policy XML.
- **Configuration through Key Vault.** The processor reads `Processing:Tier` from a
  Key Vault reference, resolved at runtime by its managed identity.
- **Observability.** Stable error codes (`OIVAL0003` transformation failed,
  `OIPRC0001` processing failed, ...) matched by KQL alerts, plus a Service Bus
  dead-letter metric alert. Information logs reach App Insights because the default
  Warning+ logger filter is removed at startup.

## Mapping to the Azure integration toolkit

| Concern                 | Service / pattern                               |
|-------------------------|--------------------------------------------------|
| Managed API facade      | Azure API Management (Consumption)               |
| Format translation      | Anti-corruption transformer (canonical data model)|
| Synchronous ingress     | Azure Functions (HTTP, isolated .NET)            |
| Asynchronous transport  | Azure Service Bus (queue + DLQ + dup detection)  |
| Background processing   | Azure Functions (Service Bus trigger, manual settlement) |
| Effectively-once        | Broker dedupe + idempotent processing            |
| Event distribution      | Azure Event Grid (custom topic + retry + DLQ)    |
| Event handling          | Azure Functions (Event Grid trigger)             |
| Low-code orchestration  | Azure Logic Apps (Consumption)                   |
| Audit / document store  | Azure Blob Storage (+ soft delete)               |
| Secrets / config        | Azure Key Vault (references, RBAC)               |
| Identity                | Managed identity + least-privilege Azure RBAC    |
| Correlation             | x-correlation-id → Service Bus context_* → scopes |
| Observability           | Application Insights + Log Analytics + alerts    |
| Infrastructure          | Bicep (modular, AVM-style)                       |
| Delivery                | Azure DevOps multi-stage pipeline                |

## Production hardening (documented, deliberately not implemented here)

This is a reference implementation on Consumption tiers, chosen so it deploys cheaply
and quickly. Taking it to production would add:

- **Network isolation.** Private endpoints for Service Bus, Storage and Key Vault,
  VNet integration for the Function Apps, and public network access disabled. This
  requires Premium (Elastic Premium Functions, Premium Service Bus, Standard+ APIM),
  which is why it is out of scope for the demo.
- **Function App access restriction.** Lock the Function Apps to accept traffic only
  from the APIM gateway (IP restrictions or, with Premium, private endpoints), so the
  gateway cannot be bypassed.
- **Identity-based host storage.** Replace the Functions host `AzureWebJobsStorage`
  connection string with identity-based connections, removing the last account key.
- **Key Vault purge protection** and customer-managed keys where compliance requires.
- **Zone redundancy and DR.** Zone-redundant Service Bus Premium, paired-region
  storage (GZRS), and an active-passive deployment stamp for regional failover.
- **APIM products, quotas and client certificates** for real partner onboarding,
  replacing the single subscription-key model.
