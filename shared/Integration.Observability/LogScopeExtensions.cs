using Microsoft.Extensions.Logging;

namespace Integration.Observability;

public static class LogScopeExtensions
{
    /// <summary>
    /// Opens an <see cref="ILogger"/> scope carrying business correlation. Because the
    /// platform enables <c>IncludeScopes</c>, every key becomes an App Insights custom
    /// dimension (prefixed with <c>context_</c>) on all logs and exceptions written
    /// inside the scope. KQL alerts can then filter on, for example,
    /// <c>customDimensions.context_orderId</c>.
    /// </summary>
    public static IDisposable? BeginContextScope(this ILogger logger, IReadOnlyDictionary<string, object?> context)
    {
        var scope = context
            .Where(entry => entry.Value is not null)
            .ToDictionary(entry => $"{LoggingConstants.ContextPrefix}{entry.Key}", entry => entry.Value!);

        return logger.BeginScope(scope);
    }
}
