using FluentAssertions;
using Integration.Contracts;
using OrderApi.Services;
using Xunit;

namespace OrderApi.Tests;

public class PartnerOrderTransformerTests
{
    private readonly PartnerOrderTransformer _transformer = new();

    private static PartnerOrder ValidPartnerOrder() => new()
    {
        OrderRef = "PO-2001",
        Customer = new PartnerCustomer { CustomerCode = "CUST-77", DisplayName = "Acme Pty Ltd" },
        Lines = new[]
        {
            new PartnerOrderLine { SkuCode = "SKU-1", Qty = "2", UnitPriceCents = 1995 },
            new PartnerOrderLine { SkuCode = "SKU-2", Qty = "1", UnitPriceCents = 4900 }
        },
        SubmittedAt = "2026-07-01T09:30:00Z"
    };

    [Fact]
    public void Transform_ValidPartnerOrder_MapsToCanonicalOrder()
    {
        var result = _transformer.Transform(ValidPartnerOrder());

        result.IsSuccess.Should().BeTrue();
        result.Order!.OrderId.Should().Be("PO-2001");
        result.Order.CustomerId.Should().Be("CUST-77");
        result.Order.Lines.Should().HaveCount(2);
    }

    [Fact]
    public void Transform_ConvertsCentsToDollars()
    {
        var result = _transformer.Transform(ValidPartnerOrder());

        result.Order!.Lines[0].UnitPrice.Should().Be(19.95m);
        result.Order.Lines[1].UnitPrice.Should().Be(49.00m);
        result.Order.Total.Should().Be(2 * 19.95m + 49.00m);
    }

    [Fact]
    public void Transform_ParsesQuantityStrings()
    {
        var result = _transformer.Transform(ValidPartnerOrder());

        result.Order!.Lines[0].Quantity.Should().Be(2);
    }

    [Fact]
    public void Transform_NonNumericQuantity_Fails()
    {
        var partnerOrder = ValidPartnerOrder() with
        {
            Lines = new[] { new PartnerOrderLine { SkuCode = "SKU-1", Qty = "two", UnitPriceCents = 100 } }
        };

        var result = _transformer.Transform(partnerOrder);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("qty"));
    }

    [Fact]
    public void Transform_MissingCustomer_Fails()
    {
        var partnerOrder = ValidPartnerOrder() with { Customer = null };

        var result = _transformer.Transform(partnerOrder);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("customer_code"));
    }

    [Fact]
    public void Transform_AccumulatesEveryError_NotJustTheFirst()
    {
        var partnerOrder = new PartnerOrder
        {
            OrderRef = "",
            Customer = null,
            Lines = new[] { new PartnerOrderLine { SkuCode = "", Qty = "x", UnitPriceCents = -5 } },
            SubmittedAt = "not-a-date"
        };

        var result = _transformer.Transform(partnerOrder);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCountGreaterThanOrEqualTo(4);
    }

    [Fact]
    public void Transform_UsesSubmittedAtAsCreatedUtc()
    {
        var result = _transformer.Transform(ValidPartnerOrder());

        result.Order!.CreatedUtc.Should().Be(DateTimeOffset.Parse("2026-07-01T09:30:00Z"));
    }
}
