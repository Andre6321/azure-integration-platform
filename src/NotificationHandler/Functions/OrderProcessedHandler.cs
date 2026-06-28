using Azure.Messaging.EventGrid;
using Integration.Contracts;
using Integration.Observability;
using Integration.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace NotificationHandler.Functions;

/// <summary>
/// The downstream end of the fan-out. Subscribes to the Event Grid topic and reacts
/// to OrderProcessed events: it records a notification in Blob Storage. New subscribers
/// like this one can be added without any change to the publisher, which is the point
/// of the event-driven design.
/// </summary>
public class OrderProcessedHandler
{
    private const string NotificationsContainer = "notifications";

    private readonly IBlobArchiver _archiver;
    private readonly ILogger<OrderProcessedHandler> _logger;

    public OrderProcessedHandler(IBlobArchiver archiver, ILogger<OrderProcessedHandler> logger)
    {
        _archiver = archiver;
        _logger = logger;
    }

    [Function("HandleOrderProcessed")]
    public async Task Run([EventGridTrigger] EventGridEvent gridEvent, CancellationToken cancellationToken)
    {
        var processed = gridEvent.Data.ToObjectFromJson<OrderProcessedEvent>();
        if (processed is null)
        {
            _logger.LogWarning(
                "{Code} Event {EventType} did not contain an OrderProcessedEvent payload",
                ErrorCodes.UnreadableMessage,
                gridEvent.EventType);
            return;
        }

        using (_logger.BeginContextScope(new Dictionary<string, object?>
        {
            ["orderId"] = processed.OrderId,
            ["customerId"] = processed.CustomerId
        }))
        {
            try
            {
                var notification = new
                {
                    processed.OrderId,
                    processed.CustomerId,
                    processed.Total,
                    processed.Status,
                    Channel = "email",
                    NotifiedUtc = gridEvent.EventTime
                };

                await _archiver.ArchiveAsync(NotificationsContainer, $"{processed.OrderId}.json", notification, cancellationToken);
                _logger.LogInformation("Notification recorded for order {OrderId}", processed.OrderId);
            }
            catch (Exception ex)
            {
                // Let the exception surface so Event Grid retries delivery.
                _logger.LogError(ex, "{Code} Failed to record notification: {Message}", ErrorCodes.NotificationFailed, ex.Message);
                throw;
            }
        }
    }
}
