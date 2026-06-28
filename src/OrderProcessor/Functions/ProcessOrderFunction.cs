using System.Text.Json;
using Integration.Contracts;
using Integration.Storage;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OrderProcessor.Services;

namespace OrderProcessor.Functions;

/// <summary>
/// The asynchronous half of the pipeline. Triggered by Service Bus, it processes
/// the order, archives the processed result to Blob Storage, and raises an
/// OrderProcessed event on Event Grid for any downstream subscriber. The Service
/// Bus retry and dead-letter behaviour gives the integration its resilience
/// without any custom retry code here.
/// </summary>
public class ProcessOrderFunction
{
    private const string ProcessedContainer = "processed-orders";
    private const decimal HighValueThreshold = 1000m;

    private readonly IEventPublisher _eventPublisher;
    private readonly IBlobArchiver _archiver;
    private readonly TelemetryClient _telemetry;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProcessOrderFunction> _logger;

    public ProcessOrderFunction(
        IEventPublisher eventPublisher,
        IBlobArchiver archiver,
        TelemetryClient telemetry,
        IConfiguration configuration,
        ILogger<ProcessOrderFunction> logger)
    {
        _eventPublisher = eventPublisher;
        _archiver = archiver;
        _telemetry = telemetry;
        _configuration = configuration;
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

        // A downstream rule resolved from Key Vault-backed configuration. This shows
        // configuration flowing in from Key Vault references without the secret ever
        // appearing in code or the repository.
        var processingTier = _configuration["Processing:Tier"] ?? "standard";

        var processed = new OrderProcessedEvent
        {
            OrderId = order.OrderId,
            CustomerId = order.CustomerId,
            Total = order.Total,
            Status = order.Total >= HighValueThreshold ? "ProcessedHighValue" : "Processed"
        };

        await _archiver.ArchiveAsync(ProcessedContainer, $"{order.OrderId}.json", processed, cancellationToken);
        await _eventPublisher.PublishAsync(processed, cancellationToken);

        var telemetryEvent = new EventTelemetry("OrderProcessed");
        telemetryEvent.Properties["orderId"] = order.OrderId;
        telemetryEvent.Properties["status"] = processed.Status;
        telemetryEvent.Properties["processingTier"] = processingTier;
        telemetryEvent.Properties["orderTotal"] = order.Total.ToString("0.00");
        _telemetry.TrackEvent(telemetryEvent);

        _logger.LogInformation("Published OrderProcessed event for {OrderId}", order.OrderId);
    }
}
