using Integration.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using OrderApi.Services;

namespace OrderApi.Functions;

/// <summary>
/// Public entry point of the platform. Accepts an order over HTTP, validates it,
/// and hands it to Service Bus. The HTTP caller gets a fast 202; the heavy lifting
/// happens asynchronously in the processor. This is the classic "queue based load
/// levelling" integration pattern.
/// </summary>
public class SubmitOrderFunction
{
    private readonly IOrderValidator _validator;
    private readonly IOrderPublisher _publisher;
    private readonly ILogger<SubmitOrderFunction> _logger;

    public SubmitOrderFunction(
        IOrderValidator validator,
        IOrderPublisher publisher,
        ILogger<SubmitOrderFunction> logger)
    {
        _validator = validator;
        _publisher = publisher;
        _logger = logger;
    }

    [Function("SubmitOrder")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "orders")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        Order? order;
        try
        {
            order = await request.ReadFromJsonAsync<Order>(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Order payload could not be deserialised");
            return new BadRequestObjectResult(new { error = "Invalid JSON payload" });
        }

        if (order is null)
        {
            return new BadRequestObjectResult(new { error = "Empty payload" });
        }

        var validation = _validator.Validate(order);
        if (!validation.IsValid)
        {
            _logger.LogInformation(
                "Order {OrderId} rejected: {Errors}",
                order.OrderId,
                string.Join("; ", validation.Errors));

            return new BadRequestObjectResult(new { error = "Validation failed", details = validation.Errors });
        }

        await _publisher.PublishAsync(order, cancellationToken);
        _logger.LogInformation("Order {OrderId} accepted and queued for processing", order.OrderId);

        return new AcceptedResult(string.Empty, new { order.OrderId, status = "Accepted" });
    }
}
