using Integration.Contracts;
using Integration.Observability;
using Integration.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using OrderApi.Services;

namespace OrderApi.Functions;

/// <summary>
/// Public entry point of the platform. Accepts a canonical order over HTTP,
/// validates it, archives the raw request to Blob Storage for audit, and hands it
/// to Service Bus. All logging happens inside a correlation scope, so every line
/// carries the order, customer and correlation ids as App Insights custom dimensions.
/// </summary>
public class SubmitOrderFunction
{
    private const string ReceivedContainer = "received-orders";

    private readonly IOrderValidator _validator;
    private readonly IOrderPublisher _publisher;
    private readonly IBlobArchiver _archiver;
    private readonly ILogger<SubmitOrderFunction> _logger;

    public SubmitOrderFunction(
        IOrderValidator validator,
        IOrderPublisher publisher,
        IBlobArchiver archiver,
        ILogger<SubmitOrderFunction> logger)
    {
        _validator = validator;
        _publisher = publisher;
        _archiver = archiver;
        _logger = logger;
    }

    [Function("SubmitOrder")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "orders")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        var correlationId = CorrelationId.Resolve(request);

        Order? order;
        try
        {
            order = await request.ReadFromJsonAsync<Order>(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "{Code} Order payload could not be deserialised", ErrorCodes.ValidationFailed);
            return new BadRequestObjectResult(new { error = "Invalid JSON payload", correlationId });
        }

        if (order is null)
        {
            return new BadRequestObjectResult(new { error = "Empty payload", correlationId });
        }

        using (_logger.BeginContextScope(new Dictionary<string, object?>
        {
            ["orderId"] = order.OrderId,
            ["customerId"] = order.CustomerId,
            ["correlationId"] = correlationId
        }))
        {
            var validation = _validator.Validate(order);
            if (!validation.IsValid)
            {
                _logger.LogWarning(
                    "{Code} Order rejected: {Errors}",
                    ErrorCodes.ValidationFailed,
                    string.Join("; ", validation.Errors));

                return new BadRequestObjectResult(new { error = "Validation failed", details = validation.Errors, correlationId });
            }

            try
            {
                // Durable audit trail of exactly what the platform received.
                await _archiver.ArchiveAsync(ReceivedContainer, $"{order.OrderId}.json", order, cancellationToken);
                await _publisher.PublishAsync(order, correlationId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Code} Failed to accept order: {Message}", ErrorCodes.OrderPublishFailed, ex.Message);
                return new ObjectResult(new { error = "Failed to accept order", correlationId }) { StatusCode = StatusCodes.Status500InternalServerError };
            }

            _logger.LogInformation("Order accepted and queued for processing");
            return new AcceptedResult(string.Empty, new { order.OrderId, status = "Accepted", correlationId });
        }
    }
}
