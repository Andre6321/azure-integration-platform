using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Integration.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace OrderApi.Services;

/// <summary>
/// Sends validated orders to Service Bus. Authentication is via managed identity
/// (DefaultAzureCredential), so there is no connection string or secret in code
/// or configuration. In Azure the Function App's identity is granted the
/// "Azure Service Bus Data Sender" role; locally it falls back to developer creds.
/// </summary>
public sealed class ServiceBusOrderPublisher : IOrderPublisher, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusSender _sender;
    private readonly ILogger<ServiceBusOrderPublisher> _logger;

    public ServiceBusOrderPublisher(IConfiguration configuration, ILogger<ServiceBusOrderPublisher> logger)
    {
        _logger = logger;

        var fullyQualifiedNamespace = configuration["ServiceBus:FullyQualifiedNamespace"]
            ?? configuration["ServiceBus__fullyQualifiedNamespace"]
            ?? throw new InvalidOperationException("ServiceBus namespace is not configured.");

        var queueName = configuration["ServiceBus:OrdersQueue"] ?? "orders";

        _client = new ServiceBusClient(fullyQualifiedNamespace, new DefaultAzureCredential());
        _sender = _client.CreateSender(queueName);
    }

    public async Task PublishAsync(Order order, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(order);

        var message = new ServiceBusMessage(body)
        {
            ContentType = "application/json",
            MessageId = order.OrderId,
            Subject = "OrderSubmitted"
        };

        await _sender.SendMessageAsync(message, cancellationToken);
        _logger.LogDebug("Published order {OrderId} to Service Bus", order.OrderId);
    }

    public async ValueTask DisposeAsync()
    {
        await _sender.DisposeAsync();
        await _client.DisposeAsync();
    }
}
