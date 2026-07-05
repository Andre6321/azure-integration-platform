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
/// Partner-facing entry point. Accepts the partner's own order format, transforms
/// it into the canonical model at the boundary (anti-corruption layer), then runs
/// the same validate / archive / publish path as the canonical endpoint. Partner
/// format quirks never travel past this function.
/// </summary>
public class SubmitPartnerOrderFunction
{
    private const string ReceivedContainer = "received-orders";

    private readonly IOrderTransformer _transformer;
    private readonly IOrderValidator _validator;
    private readonly IOrderPublisher _publisher;
    private readonly IBlobArchiver _archiver;
    private readonly ILogger<SubmitPartnerOrderFunction> _logger;

    public SubmitPartnerOrderFunction(
        IOrderTransformer transformer,
        IOrderValidator validator,
        IOrderPublisher publisher,
        IBlobArchiver archiver,
        ILogger<SubmitPartnerOrderFunction> logger)
    {
        _transformer = transformer;
        _validator = validator;
        _publisher = publisher;
        _archiver = archiver;
        _logger = logger;
    }

    [Function("SubmitPartnerOrder")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "partner-orders")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        var correlationId = CorrelationId.Resolve(request);

        PartnerOrder? partnerOrder;
        try
        {
            partnerOrder = await request.ReadFromJsonAsync<PartnerOrder>(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "{Code} Partner order payload could not be deserialised", ErrorCodes.TransformationFailed);
            return new BadRequestObjectResult(new { error = "Invalid JSON payload", correlationId });
        }

        if (partnerOrder is null)
        {
            return new BadRequestObjectResult(new { error = "Empty payload", correlationId });
        }

        using (_logger.BeginContextScope(new Dictionary<string, object?>
        {
            ["orderId"] = partnerOrder.OrderRef,
            ["customerId"] = partnerOrder.Customer?.CustomerCode,
            ["correlationId"] = correlationId,
            ["source"] = "partner"
        }))
        {
            var transformation = _transformer.Transform(partnerOrder);
            if (!transformation.IsSuccess)
            {
                _logger.LogWarning(
                    "{Code} Partner order could not be transformed: {Errors}",
                    ErrorCodes.TransformationFailed,
                    string.Join("; ", transformation.Errors));

                return new BadRequestObjectResult(new { error = "Transformation failed", details = transformation.Errors, correlationId });
            }

            var order = transformation.Order!;

            var validation = _validator.Validate(order);
            if (!validation.IsValid)
            {
                _logger.LogWarning(
                    "{Code} Transformed partner order rejected: {Errors}",
                    ErrorCodes.ValidationFailed,
                    string.Join("; ", validation.Errors));

                return new BadRequestObjectResult(new { error = "Validation failed", details = validation.Errors, correlationId });
            }

            try
            {
                // Archive the original partner payload, not the transformed order, so the
                // audit trail shows exactly what the partner sent.
                await _archiver.ArchiveAsync(ReceivedContainer, $"{order.OrderId}-partner.json", partnerOrder, cancellationToken);
                await _publisher.PublishAsync(order, correlationId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Code} Failed to accept partner order: {Message}", ErrorCodes.OrderPublishFailed, ex.Message);
                return new ObjectResult(new { error = "Failed to accept order", correlationId }) { StatusCode = StatusCodes.Status500InternalServerError };
            }

            _logger.LogInformation("Partner order accepted and queued for processing");
            return new AcceptedResult(string.Empty, new { order.OrderId, status = "Accepted", correlationId });
        }
    }
}
