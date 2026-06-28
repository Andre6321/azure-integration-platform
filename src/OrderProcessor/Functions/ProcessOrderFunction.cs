using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using OrderProcessor.Messaging;

namespace OrderProcessor.Functions;

/// <summary>
/// Thin Service Bus trigger. Settlement is turned off here (AutoCompleteMessages = false)
/// and delegated to <see cref="IServiceBusMessageHandler"/>, which decides whether to
/// complete, abandon, or dead-letter the message and logs the outcome with an error code.
/// </summary>
public class ProcessOrderFunction
{
    private readonly IServiceBusMessageHandler _handler;

    public ProcessOrderFunction(IServiceBusMessageHandler handler) => _handler = handler;

    [Function("ProcessOrder")]
    public Task Run(
        [ServiceBusTrigger("%ServiceBus:OrdersQueue%", Connection = "ServiceBus", AutoCompleteMessages = false)]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions actions,
        CancellationToken cancellationToken)
        => _handler.HandleAsync(message, actions, cancellationToken);
}
