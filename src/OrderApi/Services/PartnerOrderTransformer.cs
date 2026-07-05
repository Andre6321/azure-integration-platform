using System.Globalization;
using Integration.Contracts;

namespace OrderApi.Services;

public interface IOrderTransformer
{
    TransformationResult Transform(PartnerOrder partnerOrder);
}

/// <summary>Result of transforming a partner order: the canonical order, or the reasons it could not be mapped.</summary>
public sealed record TransformationResult(Order? Order, IReadOnlyList<string> Errors)
{
    public bool IsSuccess => Order is not null;

    public static TransformationResult Success(Order order) => new(order, Array.Empty<string>());

    public static TransformationResult Failure(IReadOnlyList<string> errors) => new(null, errors);
}

/// <summary>
/// Anti-corruption layer for the partner order format. Maps the partner's shape
/// (snake_case, nested customer, prices in cents, quantities as strings) onto the
/// canonical <see cref="Order"/>, accumulating every mapping problem rather than
/// stopping at the first, so the partner gets one complete, actionable response.
/// </summary>
public sealed class PartnerOrderTransformer : IOrderTransformer
{
    public TransformationResult Transform(PartnerOrder partnerOrder)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(partnerOrder.OrderRef))
        {
            errors.Add("order_ref is required.");
        }

        if (partnerOrder.Customer is null || string.IsNullOrWhiteSpace(partnerOrder.Customer.CustomerCode))
        {
            errors.Add("customer.customer_code is required.");
        }

        var lines = new List<OrderLine>();
        for (var i = 0; i < partnerOrder.Lines.Count; i++)
        {
            var line = partnerOrder.Lines[i];
            var label = $"lines[{i}]";

            if (string.IsNullOrWhiteSpace(line.SkuCode))
            {
                errors.Add($"{label}.sku_code is required.");
            }

            if (!int.TryParse(line.Qty, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity))
            {
                errors.Add($"{label}.qty '{line.Qty}' is not a valid whole number.");
                continue;
            }

            if (line.UnitPriceCents < 0)
            {
                errors.Add($"{label}.unit_price_cents cannot be negative.");
                continue;
            }

            lines.Add(new OrderLine
            {
                Sku = line.SkuCode,
                Quantity = quantity,
                UnitPrice = line.UnitPriceCents / 100m
            });
        }

        var createdUtc = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(partnerOrder.SubmittedAt))
        {
            if (DateTimeOffset.TryParse(partnerOrder.SubmittedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var submitted))
            {
                createdUtc = submitted;
            }
            else
            {
                errors.Add($"submitted_at '{partnerOrder.SubmittedAt}' is not a valid timestamp.");
            }
        }

        if (errors.Count > 0)
        {
            return TransformationResult.Failure(errors);
        }

        return TransformationResult.Success(new Order
        {
            OrderId = partnerOrder.OrderRef,
            CustomerId = partnerOrder.Customer!.CustomerCode,
            Lines = lines,
            CreatedUtc = createdUtc
        });
    }
}
