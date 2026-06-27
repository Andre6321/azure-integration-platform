using Integration.Contracts;

namespace OrderApi.Services;

public interface IOrderPublisher
{
    Task PublishAsync(Order order, CancellationToken cancellationToken = default);
}
