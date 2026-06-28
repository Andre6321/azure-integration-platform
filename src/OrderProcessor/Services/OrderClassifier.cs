namespace OrderProcessor.Services;

/// <summary>
/// Decides how an order should be classified once processed. Kept as a small pure
/// function so the business rule is unit-testable in isolation from the trigger.
/// </summary>
public static class OrderClassifier
{
    /// <summary>Orders at or above this value are routed for closer handling.</summary>
    public const decimal HighValueThreshold = 1000m;

    public static string Classify(decimal total)
        => total >= HighValueThreshold ? "ProcessedHighValue" : "Processed";
}
