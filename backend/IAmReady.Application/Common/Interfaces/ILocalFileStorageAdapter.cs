namespace IAmReady.Application.Common.Interfaces;

public sealed record StoredFileResult(
    string StorageKey,
    string SanitizedFileName,
    long SizeBytes,
    string ResolvedContentType);

public interface ILocalFileStorageAdapter
{
    Task<StoredFileResult> SaveFileAsync(
        Stream content,
        string originalFileName,
        string subFolder,
        IReadOnlyCollection<string> allowedExtensions,
        long maxBytes,
        string? declaredContentType = null,
        CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);

    Task DeleteIfExistsAsync(string storageKey, CancellationToken ct = default);
}
