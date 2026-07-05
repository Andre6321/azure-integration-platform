using Integration.Observability;
using Integration.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderApi.Services;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureAppConfiguration(config => config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false))
    .ConfigureServices(services =>
    {
        services.AddIntegrationObservability();

        services.AddSingleton<IOrderValidator, OrderValidator>();
        services.AddSingleton<IOrderTransformer, PartnerOrderTransformer>();
        services.AddSingleton<IOrderPublisher, ServiceBusOrderPublisher>();
        services.AddBlobArchiver();
    })
    .ConfigureLogging((context, logging) => logging.AddIntegrationLogging(context.Configuration))
    .Build();

host.Run();
