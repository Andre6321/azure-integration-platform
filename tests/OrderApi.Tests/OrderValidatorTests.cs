using FluentAssertions;
using Integration.Contracts;
using OrderApi.Services;
using Xunit;

namespace OrderApi.Tests;

public class OrderValidatorTests
{
    private readonly OrderValidator _validator = new();

    private static Order ValidOrder() => new()
    {
        OrderId = "ORD-1001",
        CustomerId = "CUST-42",
        Lines = new[]
        {
            new OrderLine { Sku = "SKU-1", Quantity = 2, UnitPrice = 19.95m }
        }
    };

    [Fact]
    public void Validate_ValidOrder_ReturnsSuccess()
    {
        var result = _validator.Validate(ValidOrder());

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_MissingOrderId_Fails()
    {
        var order = ValidOrder() with { OrderId = "" };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("OrderId"));
    }

    [Fact]
    public void Validate_NoLines_Fails()
    {
        var order = ValidOrder() with { Lines = Array.Empty<OrderLine>() };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("order line"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_NonPositiveQuantity_Fails(int quantity)
    {
        var order = ValidOrder() with
        {
            Lines = new[] { new OrderLine { Sku = "SKU-1", Quantity = quantity, UnitPrice = 1m } }
        };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("Quantity"));
    }

    [Fact]
    public void Validate_WhitespaceOrderId_Fails()
    {
        var order = ValidOrder() with { OrderId = "   " };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("OrderId"));
    }

    [Fact]
    public void Validate_NegativeUnitPrice_Fails()
    {
        var order = ValidOrder() with
        {
            Lines = new[] { new OrderLine { Sku = "SKU-1", Quantity = 1, UnitPrice = -5m } }
        };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("UnitPrice"));
    }

    [Fact]
    public void Validate_ReportsEveryProblem_NotJustTheFirst()
    {
        var order = new Order
        {
            OrderId = "",
            CustomerId = "",
            Lines = Array.Empty<OrderLine>()
        };

        var result = _validator.Validate(order);

        result.Errors.Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void Validate_SecondLineInvalid_IdentifiesThatLine()
    {
        var order = ValidOrder() with
        {
            Lines = new[]
            {
                new OrderLine { Sku = "SKU-1", Quantity = 1, UnitPrice = 10m },
                new OrderLine { Sku = "", Quantity = 1, UnitPrice = 10m }
            }
        };

        var result = _validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("Line 2"));
    }

    [Fact]
    public void Total_IsDerivedFromLines()
    {
        var order = ValidOrder() with
        {
            Lines = new[]
            {
                new OrderLine { Sku = "A", Quantity = 2, UnitPrice = 10m },
                new OrderLine { Sku = "B", Quantity = 1, UnitPrice = 5.50m }
            }
        };

        order.Total.Should().Be(25.50m);
    }
}
