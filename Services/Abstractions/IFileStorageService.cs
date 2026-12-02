using ClubGear.Models;
using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Abstractions;

/// <summary>
/// CORE-02. Stores, finds, reads and deletes files uploaded through generic plugin pages. The host
/// validates and names every file; reads and deletes always go to the backend recorded on the row.
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// Validates <paramref name="content"/> against the host limits (narrowed, never widened, by
    /// <paramref name="rules"/>) and stores it for <paramref name="ownerModuleId"/>. A rejected file
    /// is a result with an <see cref="FileStoreResult.Error"/>, not an exception.
    /// </summary>
    Task<FileStoreResult> StoreAsync(
        string ownerModuleId,
        string pageKey,
        string clientFileName,
        Stream content,
        FileStoreRules? rules = null,
        string? uploaderUserId = null,
        CancellationToken cancellationToken = default);

    Task<StoredFile?> FindAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>
    /// Display data for the <paramref name="references"/> that <paramref name="ownerModuleId"/>
    /// owns, keyed by reference, in one query. Unknown and foreign references are absent.
    /// </summary>
    Task<IReadOnlyDictionary<string, PluginFileReference>> GetDisplayInfoAsync(
        string ownerModuleId,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The bytes of <paramref name="file"/> from its recorded backend, or <c>null</c> when that
    /// backend holds nothing under the reference.
    /// </summary>
    /// <exception cref="FileStorageBackendUnavailableException">The recorded backend is not available.</exception>
    Task<Stream?> OpenReadAsync(StoredFile file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the file when <paramref name="ownerModuleId"/> owns it. Returns <c>false</c>, and
    /// changes nothing, for an unknown reference or one owned by another module.
    /// </summary>
    /// <exception cref="FileStorageBackendUnavailableException">The recorded backend is not available.</exception>
    Task<bool> DeleteAsync(string ownerModuleId, string reference, string? actor, CancellationToken cancellationToken = default);

    /// <summary>
    /// Explicit plugin data deletion: removes every file <paramref name="ownerModuleId"/> owns. A
    /// byte deletion that fails (for example the recorded backend is gone) is counted and logged;
    /// the row is still removed. Not audited per file: the caller writes one entry.
    /// </summary>
    Task<FileBulkDeleteResult> DeleteAllForModuleAsync(string ownerModuleId, CancellationToken cancellationToken = default);
}

/// <summary><paramref name="Deleted"/> rows removed; <paramref name="Failed"/> of them whose bytes could not be deleted.</summary>
public sealed record FileBulkDeleteResult(int Deleted, int Failed);

/// <summary>Per-field narrowing of the host limits. Neither value can widen them.</summary>
public sealed record FileStoreRules(long? MaxBytesPerFile = null, IReadOnlyCollection<string>? AllowedContentTypes = null);

public sealed record FileStoreResult(PluginFileReference? File, string? Error)
{
    public static FileStoreResult Rejected(string error) => new(null, error);
}

/// <summary>
/// The backend recorded for a file is gone (for example its plugin was removed or deactivated).
/// There is no fallback to another backend.
/// </summary>
public sealed class FileStorageBackendUnavailableException(string backend)
    : InvalidOperationException($"Der Dateispeicher '{backend}' ist nicht verfuegbar.")
{
    public string Backend { get; } = backend;
}
