namespace Integration.Contracts;

/// <summary>
/// The canonical order contract shared across the integration boundary.
/// Kept in its own assembly so the API and the processor agree on shape.
/// </summary>
public sealed record Order
{
    public string OrderId { get; init; } = string.Empty;

    public string CustomerId { get; init; } = string.Empty;

    public IReadOnlyList<OrderLine> Lines { get; init; } = Array.Empty<OrderLine>();

    public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Order total, derived from the lines so it cannot drift.</summary>
    public decimal Total => Lines.Sum(line => line.UnitPrice * line.Quantity);
}

public sealed record OrderLine
{
    public string Sku { get; init; } = string.Empty;

    public int Quantity { get; init; }

    public decimal UnitPrice { get; init; }
}
