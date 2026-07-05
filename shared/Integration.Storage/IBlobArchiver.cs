namespace Integration.Storage;

/// <summary>
/// Writes an audit copy of a payload to Blob Storage. Each stage of the pipeline
/// archives what it saw, giving a durable, queryable trail of every order. The
/// archive also doubles as an idempotency record: a stage can check whether it has
/// already handled a given key before doing the work again.
/// </summary>
public interface IBlobArchiver
{
    Task ArchiveAsync(string containerName, string blobName, object payload, CancellationToken cancellationToken = default);

    /// <summary>Returns true when the blob already exists, i.e. this key has been handled before.</summary>
    Task<bool> ExistsAsync(string containerName, string blobName, CancellationToken cancellationToken = default);
}
