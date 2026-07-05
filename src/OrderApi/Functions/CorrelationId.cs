using Microsoft.AspNetCore.Http;

namespace OrderApi.Functions;

/// <summary>
/// Resolves the correlation id for a request: honours a caller-supplied
/// x-correlation-id header (also set by the APIM gateway policy) and generates
/// one when absent, so every order can be traced end to end.
/// </summary>
public static class CorrelationId
{
    public const string HeaderName = "x-correlation-id";

    public static string Resolve(HttpRequest request)
    {
        var supplied = request.Headers[HeaderName].FirstOrDefault();
        return string.IsNullOrWhiteSpace(supplied) ? Guid.NewGuid().ToString() : supplied;
    }
}
