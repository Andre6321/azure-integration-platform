using System.Text.Json.Serialization;

namespace Integration.Contracts;

/// <summary>
/// The order shape an external partner submits. Deliberately different from the
/// canonical <see cref="Order"/>: snake_case naming, a nested customer object,
/// prices in integer cents, and quantities as strings. The transformer in the
/// Order API maps this into the canonical model at the boundary, so partner
/// quirks never leak into the rest of the platform (anti-corruption layer).
/// </summary>
public sealed record PartnerOrder
{
    [JsonPropertyName("order_ref")]
    public string OrderRef { get; init; } = string.Empty;

    [JsonPropertyName("customer")]
    public PartnerCustomer? Customer { get; init; }

    [JsonPropertyName("lines")]
    public IReadOnlyList<PartnerOrderLine> Lines { get; init; } = Array.Empty<PartnerOrderLine>();

    [JsonPropertyName("submitted_at")]
    public string? SubmittedAt { get; init; }
}

public sealed record PartnerCustomer
{
    [JsonPropertyName("customer_code")]
    public string CustomerCode { get; init; } = string.Empty;

    [JsonPropertyName("display_name")]
    public string? DisplayName { get; init; }
}

public sealed record PartnerOrderLine
{
    [JsonPropertyName("sku_code")]
    public string SkuCode { get; init; } = string.Empty;

    /// <summary>Quantity as sent by the partner. Arrives as a string and must be parsed.</summary>
    [JsonPropertyName("qty")]
    public string Qty { get; init; } = string.Empty;

    /// <summary>Unit price in integer cents (e.g. 1995 = $19.95).</summary>
    [JsonPropertyName("unit_price_cents")]
    public long UnitPriceCents { get; init; }
}
