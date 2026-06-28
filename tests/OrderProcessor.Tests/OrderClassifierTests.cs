using FluentAssertions;
using OrderProcessor.Services;
using Xunit;

namespace OrderProcessor.Tests;

public class OrderClassifierTests
{
    [Theory]
    [InlineData(0.0, "Processed")]
    [InlineData(250.50, "Processed")]
    [InlineData(999.99, "Processed")]
    public void Classify_BelowThreshold_IsStandard(double total, string expected)
        => OrderClassifier.Classify((decimal)total).Should().Be(expected);

    [Theory]
    [InlineData(1000.0, "ProcessedHighValue")]
    [InlineData(2500.0, "ProcessedHighValue")]
    public void Classify_AtOrAboveThreshold_IsHighValue(double total, string expected)
        => OrderClassifier.Classify((decimal)total).Should().Be(expected);

    [Fact]
    public void Classify_ExactlyAtThreshold_IsHighValue()
        => OrderClassifier.Classify(OrderClassifier.HighValueThreshold).Should().Be("ProcessedHighValue");
}
