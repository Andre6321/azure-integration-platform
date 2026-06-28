using Azure.Messaging.EventGrid;
using Integration.Contracts;
using Integration.Storage;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace NotificationHandler.Functions;

/// <summary>
/// The downstream end of the fan-out. Subscribes to the Event Grid topic and reacts
/// to OrderProcessed events: it records a notification in Blob Storage and emits
/// custom telemetry. New subscribers like this one can be added without any change
/// to the publisher, which is the point of the event-driven design.
/// </summary>
public class OrderProcessedHandler
{
    private const string NotificationsContainer = "notifications";

    private readonly IBlobArchiver _archiver;
    private readonly TelemetryClient _telemetry;
    private readonly ILogger<OrderProcessedHandler> _logger;

    public OrderProcessedHandler(IBlobArchiver archiver, TelemetryClient telemetry, ILogger<OrderProcessedHandler> logger)
    {
        _archiver = archiver;
        _telemetry = telemetry;
        _logger = logger;
    }

    [Function("HandleOrderProcessed")]
    public async Task Run([EventGridTrigger] EventGridEvent gridEvent, CancellationToken cancellationToken)
    {
        var processed = gridEvent.Data.ToObjectFromJson<OrderProcessedEvent>();
        if (processed is null)
        {
            _logger.LogWarning("Event {EventType} did not contain an OrderProcessedEvent payload", gridEvent.EventType);
            return;
        }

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

        _telemetry.TrackEvent("NotificationSent", new Dictionary<string, string>
        {
            ["orderId"] = processed.OrderId,
            ["status"] = processed.Status
        });

        _logger.LogInformation("Notification recorded for order {OrderId}", processed.OrderId);
    }
}
