using Integration.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderApi.Services;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices(services =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        services.AddSingleton<IOrderValidator, OrderValidator>();
        services.AddSingleton<IOrderPublisher, ServiceBusOrderPublisher>();
        services.AddBlobArchiver();
    })
    .Build();

host.Run();
