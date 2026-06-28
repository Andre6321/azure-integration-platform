namespace Integration.Storage;

/// <summary>
/// Writes an audit copy of a payload to Blob Storage. Each stage of the pipeline
/// archives what it saw, giving a durable, queryable trail of every order.
/// </summary>
public interface IBlobArchiver
{
    Task ArchiveAsync(string containerName, string blobName, object payload, CancellationToken cancellationToken = default);
}
