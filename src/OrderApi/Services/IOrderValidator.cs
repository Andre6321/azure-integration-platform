using Integration.Contracts;

namespace OrderApi.Services;

public interface IOrderValidator
{
    OrderValidationResult Validate(Order order);
}

/// <summary>Result of validating an order: valid plus an empty error list, or invalid with reasons.</summary>
public sealed record OrderValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static OrderValidationResult Success() => new(true, Array.Empty<string>());

    public static OrderValidationResult Failure(IReadOnlyList<string> errors) => new(false, errors);
}
