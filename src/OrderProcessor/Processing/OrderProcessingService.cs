using Integration.Contracts;
using Integration.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OrderProcessor.Messaging;
using OrderProcessor.Services;

namespace OrderProcessor.Processing;

public interface IOrderProcessingService
{
    Task<OrderProcessedEvent> ProcessAsync(Order order, CancellationToken cancellationToken);
}

/// <summary>
/// The business processing for an order: classify it, archive the processed result,
/// and publish the OrderProcessed event. Downstream failures (storage, Event Grid) are
/// surfaced as <see cref="TransientProcessingException"/> so the caller can abandon the
/// message for retry rather than dead-letter it.
/// </summary>
public sealed class OrderProcessingService : IOrderProcessingService
{
    private const string ProcessedContainer = "processed-orders";

    private readonly IEventPublisher _eventPublisher;
    private readonly IBlobArchiver _archiver;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderProcessingService> _logger;

    public OrderProcessingService(
        IEventPublisher eventPublisher,
        IBlobArchiver archiver,
        IConfiguration configuration,
        ILogger<OrderProcessingService> logger)
    {
        _eventPublisher = eventPublisher;
        _archiver = archiver;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<OrderProcessedEvent> ProcessAsync(Order order, CancellationToken cancellationToken)
    {
        // Idempotency: Service Bus is at-least-once, and broker duplicate detection only
        // covers a time window. If this order was already processed, skip the work and,
        // critically, do not publish the OrderProcessed event a second time.
        var blobName = $"{order.OrderId}.json";
        if (await _archiver.ExistsAsync(ProcessedContainer, blobName, cancellationToken))
        {
            _logger.LogInformation("Order {OrderId} already processed; duplicate delivery skipped", order.OrderId);
            return new OrderProcessedEvent
            {
                OrderId = order.OrderId,
                CustomerId = order.CustomerId,
                Total = order.Total,
                Status = "DuplicateSkipped"
            };
        }

        // Configuration delivered from Key Vault as a reference, resolved by managed identity.
        var processingTier = _configuration["Processing:Tier"] ?? "standard";

        var processed = new OrderProcessedEvent
        {
            OrderId = order.OrderId,
            CustomerId = order.CustomerId,
            Total = order.Total,
            Status = OrderClassifier.Classify(order.Total)
        };

        try
        {
            await _archiver.ArchiveAsync(ProcessedContainer, blobName, processed, cancellationToken);
            await _eventPublisher.PublishAsync(processed, cancellationToken);
        }
        catch (Exception ex)
        {
            throw new TransientProcessingException("Failed to archive or publish the processed order.", ex);
        }

        _logger.LogInformation(
            "Order processed with status {Status} on tier {Tier}, total {Total:C}",
            processed.Status,
            processingTier,
            order.Total);

        return processed;
    }
}
