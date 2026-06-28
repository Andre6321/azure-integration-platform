using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Integration.Observability;

/// <summary>
/// Wires Application Insights so the platform's logs and alerts behave correctly:
/// adaptive sampling never drops Requests or Exceptions (configured in host.json),
/// business context flows in as custom dimensions via logger scopes, and
/// Information-level logs actually reach Application Insights.
/// </summary>
public static class ObservabilityExtensions
{
    private const string ApplicationInsightsLoggerProvider =
        "Microsoft.Extensions.Logging.ApplicationInsights.ApplicationInsightsLoggerProvider";

    public static IServiceCollection AddIntegrationObservability(this IServiceCollection services)
    {
        // Sampling is owned by the Functions host (see host.json, which excludes Request
        // and Exception from sampling) so exception-count alerts stay accurate.
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        return services;
    }

    public static ILoggingBuilder AddIntegrationLogging(this ILoggingBuilder logging, IConfiguration configuration)
    {
        // IncludeScopes makes ILogger scopes flow into App Insights as custom dimensions.
        logging.AddApplicationInsights(options => options.IncludeScopes = true);
        logging.AddConfiguration(configuration.GetSection("Logging"));
        logging.RemoveApplicationInsightsLoggerFilter();
        return logging;
    }

    /// <summary>
    /// Removes the App Insights logger provider's default Warning+ filter. Without this,
    /// Information and Trace logs are dropped before they reach Application Insights, and
    /// the error-code KQL alerts never match.
    /// </summary>
    public static ILoggingBuilder RemoveApplicationInsightsLoggerFilter(this ILoggingBuilder logging)
    {
        logging.Services.Configure<LoggerFilterOptions>(options =>
        {
            var defaultRule = options.Rules.FirstOrDefault(rule =>
                rule.ProviderName == ApplicationInsightsLoggerProvider);

            if (defaultRule is not null)
            {
                options.Rules.Remove(defaultRule);
            }
        });

        return logging;
    }
}
