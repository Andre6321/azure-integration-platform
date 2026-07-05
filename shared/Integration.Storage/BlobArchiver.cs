using System.Text.Json;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Integration.Storage;

/// <summary>
/// Blob Storage implementation of <see cref="IBlobArchiver"/>. Authenticates with
/// managed identity (DefaultAzureCredential), so no storage keys are held in code
/// or configuration. The Function App identity is granted "Storage Blob Data
/// Contributor" on the account.
/// </summary>
public sealed class BlobArchiver : IBlobArchiver
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly BlobServiceClient _client;
    private readonly ILogger<BlobArchiver> _logger;

    public BlobArchiver(IConfiguration configuration, ILogger<BlobArchiver> logger)
    {
        _logger = logger;

        var blobEndpoint = configuration["Storage:BlobEndpoint"]
            ?? configuration["Storage__blobEndpoint"]
            ?? throw new InvalidOperationException("Storage:BlobEndpoint is not configured.");

        _client = new BlobServiceClient(new Uri(blobEndpoint), new DefaultAzureCredential());
    }

    public async Task ArchiveAsync(string containerName, string blobName, object payload, CancellationToken cancellationToken = default)
    {
        var container = _client.GetBlobContainerClient(containerName);
        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blob = container.GetBlobClient(blobName);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, SerializerOptions);

        using var stream = new MemoryStream(bytes);
        await blob.UploadAsync(stream, overwrite: true, cancellationToken);

        _logger.LogDebug("Archived {Blob} to container {Container}", blobName, containerName);
    }

    public async Task<bool> ExistsAsync(string containerName, string blobName, CancellationToken cancellationToken = default)
    {
        var container = _client.GetBlobContainerClient(containerName);
        if (!await container.ExistsAsync(cancellationToken))
        {
            return false;
        }

        var response = await container.GetBlobClient(blobName).ExistsAsync(cancellationToken);
        return response.Value;
    }
}
