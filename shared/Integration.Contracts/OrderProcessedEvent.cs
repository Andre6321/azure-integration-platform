namespace Integration.Contracts;

/// <summary>
/// Published to Event Grid once an order has been processed, so downstream
/// subscribers (fulfilment, billing, analytics) can react without coupling
/// back to the processor.
/// </summary>
public sealed record OrderProcessedEvent
{
    public string OrderId { get; init; } = string.Empty;

    public string CustomerId { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public string Status { get; init; } = "Processed";

    public DateTimeOffset ProcessedUtc { get; init; } = DateTimeOffset.UtcNow;
}
