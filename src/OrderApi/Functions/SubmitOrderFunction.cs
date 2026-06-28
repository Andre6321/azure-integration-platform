using Integration.Contracts;
using Integration.Storage;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using OrderApi.Services;

namespace OrderApi.Functions;

/// <summary>
/// Public entry point of the platform. Accepts an order over HTTP, validates it,
/// archives the raw request to Blob Storage for audit, and hands it to Service Bus.
/// The HTTP caller gets a fast 202; the heavy lifting happens asynchronously in the
/// processor. This is the classic "queue based load levelling" integration pattern.
/// </summary>
public class SubmitOrderFunction
{
    private const string ReceivedContainer = "received-orders";

    private readonly IOrderValidator _validator;
    private readonly IOrderPublisher _publisher;
    private readonly IBlobArchiver _archiver;
    private readonly TelemetryClient _telemetry;
    private readonly ILogger<SubmitOrderFunction> _logger;

    public SubmitOrderFunction(
        IOrderValidator validator,
        IOrderPublisher publisher,
        IBlobArchiver archiver,
        TelemetryClient telemetry,
        ILogger<SubmitOrderFunction> logger)
    {
        _validator = validator;
        _publisher = publisher;
        _archiver = archiver;
        _telemetry = telemetry;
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

            var rejected = new EventTelemetry("OrderRejected");
            rejected.Properties["orderId"] = order.OrderId;
            rejected.Properties["reasonCount"] = validation.Errors.Count.ToString();
            _telemetry.TrackEvent(rejected);

            return new BadRequestObjectResult(new { error = "Validation failed", details = validation.Errors });
        }

        // Durable audit trail of exactly what the platform received.
        await _archiver.ArchiveAsync(ReceivedContainer, $"{order.OrderId}.json", order, cancellationToken);

        await _publisher.PublishAsync(order, cancellationToken);

        var accepted = new EventTelemetry("OrderAccepted");
        accepted.Properties["orderId"] = order.OrderId;
        accepted.Properties["customerId"] = order.CustomerId;
        accepted.Properties["orderTotal"] = order.Total.ToString("0.00");
        accepted.Properties["lineCount"] = order.Lines.Count.ToString();
        _telemetry.TrackEvent(accepted);

        _logger.LogInformation("Order {OrderId} accepted and queued for processing", order.OrderId);

        return new AcceptedResult(string.Empty, new { order.OrderId, status = "Accepted" });
    }
}
