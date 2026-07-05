using Integration.Contracts;

namespace OrderApi.Services;

public interface IOrderPublisher
{
    /// <summary>
    /// Publishes the order to Service Bus, stamping the correlation id onto the
    /// message so downstream consumers log under the same correlation context.
    /// </summary>
    Task PublishAsync(Order order, string correlationId, CancellationToken cancellationToken = default);
}
