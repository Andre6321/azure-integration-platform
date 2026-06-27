using Integration.Contracts;

namespace OrderApi.Services;

/// <summary>
/// Guards the integration boundary. Anything that fails here is rejected at the
/// edge with a clear 400, so malformed messages never reach the queue.
/// </summary>
public sealed class OrderValidator : IOrderValidator
{
    public OrderValidationResult Validate(Order order)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(order.OrderId))
        {
            errors.Add("OrderId is required.");
        }

        if (string.IsNullOrWhiteSpace(order.CustomerId))
        {
            errors.Add("CustomerId is required.");
        }

        if (order.Lines is null || order.Lines.Count == 0)
        {
            errors.Add("At least one order line is required.");
        }
        else
        {
            for (var i = 0; i < order.Lines.Count; i++)
            {
                var line = order.Lines[i];
                var label = $"Line {i + 1}";

                if (string.IsNullOrWhiteSpace(line.Sku))
                {
                    errors.Add($"{label}: Sku is required.");
                }

                if (line.Quantity <= 0)
                {
                    errors.Add($"{label}: Quantity must be greater than zero.");
                }

                if (line.UnitPrice < 0)
                {
                    errors.Add($"{label}: UnitPrice cannot be negative.");
                }
            }
        }

        return errors.Count == 0
            ? OrderValidationResult.Success()
            : OrderValidationResult.Failure(errors);
    }
}
