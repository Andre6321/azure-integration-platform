using Integration.Observability;
using Integration.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderProcessor.Messaging;
using OrderProcessor.Processing;
using OrderProcessor.Services;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration(config => config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false))
    .ConfigureServices(services =>
    {
        services.AddIntegrationObservability();

        services.AddSingleton<IEventPublisher, EventGridEventPublisher>();
        services.AddBlobArchiver();
        services.AddSingleton<IOrderProcessingService, OrderProcessingService>();
        services.AddSingleton<IServiceBusMessageHandler, ServiceBusMessageHandler>();
    })
    .ConfigureLogging((context, logging) => logging.AddIntegrationLogging(context.Configuration))
    .Build();

host.Run();
