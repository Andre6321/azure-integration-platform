using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Integration.Contracts;
using Integration.Observability;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using OrderProcessor.Processing;

namespace OrderProcessor.Messaging;

public interface IServiceBusMessageHandler
{
    Task HandleAsync(ServiceBusReceivedMessage message, ServiceBusMessageActions actions, CancellationToken cancellationToken);
}

/// <summary>
/// Owns Service Bus settlement so failures are routed deliberately rather than
/// auto-completed. The decision mirrors the failure type:
/// <list type="bullet">
///   <item>unreadable message: dead-letter (replay will never succeed)</item>
///   <item>transient downstream failure: abandon (Service Bus redelivers, then dead-letters after max delivery count)</item>
///   <item>anything else: dead-letter with a defensive code</item>
/// </list>
/// Every failure is logged with a stable error code so the KQL alerts can match it,
/// and dead-letter reasons/descriptions are stamped for triage.
/// </summary>
public sealed class ServiceBusMessageHandler : IServiceBusMessageHandler
{
    private const int MaxDescriptionLength = 1024;

    private readonly IOrderProcessingService _processing;
    private readonly ILogger<ServiceBusMessageHandler> _logger;

    public ServiceBusMessageHandler(IOrderProcessingService processing, ILogger<ServiceBusMessageHandler> logger)
    {
        _processing = processing;
        _logger = logger;
    }

    public async Task HandleAsync(ServiceBusReceivedMessage message, ServiceBusMessageActions actions, CancellationToken cancellationToken)
    {
        Order? order;
        try
        {
            order = JsonSerializer.Deserialize<Order>(message.Body.ToString());
        }
        catch (Exception ex)
        {
            order = null;
            _logger.LogError(ex, "{Code} Message {MessageId} could not be parsed as an order", ErrorCodes.UnreadableMessage, message.MessageId);
        }

        if (order is null)
        {
            await actions.DeadLetterMessageAsync(
                message,
                deadLetterReason: ErrorCodes.UnreadableMessage,
                deadLetterErrorDescription: "Message body was not a valid Order.",
                cancellationToken: cancellationToken);
            return;
        }

        // Correlation context stamped by the publisher (context_-prefixed application
        // properties, e.g. the caller's correlation id) flows into this side's log scope,
        // so a single id traces the order across the queue in Application Insights.
        var context = new Dictionary<string, object?>
        {
            ["orderId"] = order.OrderId,
            ["customerId"] = order.CustomerId,
            ["messageId"] = message.MessageId
        };
        foreach (var property in message.ApplicationProperties)
        {
            if (property.Key.StartsWith(LoggingConstants.ContextPrefix, StringComparison.Ordinal))
            {
                context[property.Key[LoggingConstants.ContextPrefix.Length..]] = property.Value?.ToString();
            }
        }

        using (_logger.BeginContextScope(context))
        {
            try
            {
                await _processing.ProcessAsync(order, cancellationToken);
                await actions.CompleteMessageAsync(message, cancellationToken);
            }
            catch (TransientProcessingException ex)
            {
                _logger.LogError(ex, "{Code} Transient failure; abandoning for retry: {Message}", ErrorCodes.OrderProcessingFailed, ex.Message);
                await actions.AbandonMessageAsync(message, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Code} Unexpected failure; dead-lettering: {Message}", ErrorCodes.UnexpectedError, ex.Message);
                await actions.DeadLetterMessageAsync(
                    message,
                    deadLetterReason: ErrorCodes.UnexpectedError,
                    deadLetterErrorDescription: Truncate(ex.Message, MaxDescriptionLength),
                    cancellationToken: cancellationToken);
            }
        }
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
