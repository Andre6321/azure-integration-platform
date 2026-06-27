using Azure.Identity;
using Azure.Messaging.EventGrid;
using Integration.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace OrderProcessor.Services;

public interface IEventPublisher
{
    Task PublishAsync(OrderProcessedEvent processed, CancellationToken cancellationToken = default);
}

/// <summary>
/// Publishes domain events to an Event Grid custom topic using managed identity.
/// Downstream subscribers (fulfilment, billing, analytics) wire onto the topic
/// independently, so new consumers can be added without touching this code.
/// </summary>
public sealed class EventGridEventPublisher : IEventPublisher
{
    private readonly EventGridPublisherClient _client;
    private readonly ILogger<EventGridEventPublisher> _logger;

    public EventGridEventPublisher(IConfiguration configuration, ILogger<EventGridEventPublisher> logger)
    {
        _logger = logger;

        var endpoint = configuration["EventGrid:TopicEndpoint"]
            ?? throw new InvalidOperationException("EventGrid:TopicEndpoint is not configured.");

        _client = new EventGridPublisherClient(new Uri(endpoint), new DefaultAzureCredential());
    }

    public async Task PublishAsync(OrderProcessedEvent processed, CancellationToken cancellationToken = default)
    {
        var gridEvent = new EventGridEvent(
            subject: $"orders/{processed.OrderId}",
            eventType: "Integration.OrderProcessed",
            dataVersion: "1.0",
            data: processed);

        await _client.SendEventAsync(gridEvent, cancellationToken);
        _logger.LogDebug("Sent OrderProcessed event for {OrderId}", processed.OrderId);
    }
}
