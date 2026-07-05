namespace Integration.Observability;

/// <summary>
/// Stable error codes embedded verbatim in <c>LogError</c> messages. Alert queries
/// match on these strings (for example <c>traces | where message has "OIxxxx"</c>),
/// so they are a contract between the code and the monitoring stack and must not
/// change casually.
/// </summary>
public static class ErrorCodes
{
    /// <summary>Order failed validation at the API edge.</summary>
    public const string ValidationFailed = "OIVAL0001";

    /// <summary>A Service Bus message could not be parsed into an order.</summary>
    public const string UnreadableMessage = "OIVAL0002";

    /// <summary>A partner-format order could not be transformed into the canonical model.</summary>
    public const string TransformationFailed = "OIVAL0003";

    /// <summary>The order could not be enqueued to Service Bus.</summary>
    public const string OrderPublishFailed = "OICOM0001";

    /// <summary>The OrderProcessed event could not be published to Event Grid.</summary>
    public const string EventPublishFailed = "OICOM0002";

    /// <summary>Order processing failed for an unexpected reason.</summary>
    public const string OrderProcessingFailed = "OIPRC0001";

    /// <summary>The notification handler failed to record a notification.</summary>
    public const string NotificationFailed = "OINOT0001";

    /// <summary>Defensive catch-all for anything not otherwise classified.</summary>
    public const string UnexpectedError = "OIGEN9999";
}
