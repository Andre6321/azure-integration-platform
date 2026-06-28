using Microsoft.Extensions.DependencyInjection;

namespace Integration.Storage;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the Blob Storage archiver for use across the Functions.</summary>
    public static IServiceCollection AddBlobArchiver(this IServiceCollection services)
    {
        services.AddSingleton<IBlobArchiver, BlobArchiver>();
        return services;
    }
}
