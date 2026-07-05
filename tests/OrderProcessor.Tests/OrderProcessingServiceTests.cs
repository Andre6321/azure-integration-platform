using FluentAssertions;
using Integration.Contracts;
using Integration.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OrderProcessor.Processing;
using OrderProcessor.Services;
using Xunit;

namespace OrderProcessor.Tests;

public class OrderProcessingServiceTests
{
    private static Order SampleOrder() => new()
    {
        OrderId = "ORD-9001",
        CustomerId = "CUST-42",
        Lines = new[] { new OrderLine { Sku = "SKU-1", Quantity = 1, UnitPrice = 500m } }
    };

    private static OrderProcessingService CreateService(FakeBlobArchiver archiver, FakeEventPublisher publisher)
    {
        var configuration = new ConfigurationBuilder().Build();
        return new OrderProcessingService(publisher, archiver, configuration, NullLogger<OrderProcessingService>.Instance);
    }

    [Fact]
    public async Task ProcessAsync_FirstDelivery_ArchivesAndPublishes()
    {
        var archiver = new FakeBlobArchiver { Exists = false };
        var publisher = new FakeEventPublisher();
        var service = CreateService(archiver, publisher);

        var result = await service.ProcessAsync(SampleOrder(), CancellationToken.None);

        archiver.Archived.Should().ContainSingle();
        publisher.Published.Should().ContainSingle();
        result.Status.Should().Be("Processed");
    }

    [Fact]
    public async Task ProcessAsync_DuplicateDelivery_SkipsWithoutRepublishing()
    {
        var archiver = new FakeBlobArchiver { Exists = true };
        var publisher = new FakeEventPublisher();
        var service = CreateService(archiver, publisher);

        var result = await service.ProcessAsync(SampleOrder(), CancellationToken.None);

        archiver.Archived.Should().BeEmpty();
        publisher.Published.Should().BeEmpty();
        result.Status.Should().Be("DuplicateSkipped");
    }

    [Fact]
    public async Task ProcessAsync_HighValueOrder_ClassifiedHighValue()
    {
        var archiver = new FakeBlobArchiver { Exists = false };
        var publisher = new FakeEventPublisher();
        var service = CreateService(archiver, publisher);

        var order = SampleOrder() with
        {
            Lines = new[] { new OrderLine { Sku = "SKU-1", Quantity = 2, UnitPrice = 800m } }
        };

        var result = await service.ProcessAsync(order, CancellationToken.None);

        result.Status.Should().Be("ProcessedHighValue");
    }

    private sealed class FakeBlobArchiver : IBlobArchiver
    {
        public bool Exists { get; set; }

        public List<string> Archived { get; } = new();

        public Task ArchiveAsync(string containerName, string blobName, object payload, CancellationToken cancellationToken = default)
        {
            Archived.Add($"{containerName}/{blobName}");
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string containerName, string blobName, CancellationToken cancellationToken = default)
            => Task.FromResult(Exists);
    }

    private sealed class FakeEventPublisher : IEventPublisher
    {
        public List<OrderProcessedEvent> Published { get; } = new();

        public Task PublishAsync(OrderProcessedEvent processed, CancellationToken cancellationToken = default)
        {
            Published.Add(processed);
            return Task.CompletedTask;
        }
    }
}
