namespace ProcureMind.Application.Common;

/// <summary>
/// Minimal storage abstraction for generated documents. Phase 4 (uploads) will reuse it.
/// </summary>
public interface IFileStorage
{
    Task StoreAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    bool Exists(string key);
}