using System.Text.Json;
using Integration.Contracts;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using OrderProcessor.Services;

namespace OrderProcessor.Functions;

/// <summary>
/// The asynchronous half of the pipeline. Triggered by Service Bus, it processes
/// the order and raises an OrderProcessed event on Event Grid for any downstream
/// subscriber to consume. The Service Bus retry and dead-letter behaviour gives
/// the integration its resilience without any custom retry code here.
/// </summary>
public class ProcessOrderFunction
{
    private readonly IEventPublisher _eventPublisher;
    private readonly ILogger<ProcessOrderFunction> _logger;

    public ProcessOrderFunction(IEventPublisher eventPublisher, ILogger<ProcessOrderFunction> logger)
    {
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    [Function("ProcessOrder")]
    public async Task Run(
        [ServiceBusTrigger("%ServiceBus:OrdersQueue%", Connection = "ServiceBus")] string messageBody,
        CancellationToken cancellationToken)
    {
        var order = JsonSerializer.Deserialize<Order>(messageBody)
            ?? throw new InvalidOperationException("Message body was not a valid Order.");

        _logger.LogInformation(
            "Processing order {OrderId} for customer {CustomerId}, total {Total:C}",
            order.OrderId,
            order.CustomerId,
            order.Total);

        // A real engagement would enrich, persist, or call a downstream ERP here.
        var processed = new OrderProcessedEvent
        {
            OrderId = order.OrderId,
            CustomerId = order.CustomerId,
            Total = order.Total,
            Status = "Processed"
        };

        await _eventPublisher.PublishAsync(processed, cancellationToken);
        _logger.LogInformation("Published OrderProcessed event for {OrderId}", order.OrderId);
    }
}
