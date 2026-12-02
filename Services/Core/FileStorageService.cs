using System.Security.Cryptography;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Services.Core;

/// <summary>
/// CORE-02. See <see cref="IFileStorageService"/>. Logs and audits references, sizes and types,
/// never file names or contents.
/// </summary>
public sealed class FileStorageService : IFileStorageService
{
    private const int MaxDisplayNameLength = 150;

    private readonly ApplicationDbContext _dbContext;
    private readonly LocalFileStorageBackend _localBackend;
    private readonly IPluginProviderRegistry _providerRegistry;
    private readonly IPluginContributionActivator _contributionActivator;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<FileStorageService> _logger;

    public FileStorageService(
        ApplicationDbContext dbContext,
        LocalFileStorageBackend localBackend,
        IPluginProviderRegistry providerRegistry,
        IPluginContributionActivator contributionActivator,
        IAuditLogService auditLogService,
        ILogger<FileStorageService> logger)
    {
        _dbContext = dbContext;
        _localBackend = localBackend;
        _providerRegistry = providerRegistry;
        _contributionActivator = contributionActivator;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<FileStoreResult> StoreAsync(
        string ownerModuleId,
        string pageKey,
        string clientFileName,
        Stream content,
        FileStoreRules? rules = null,
        string? uploaderUserId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerModuleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentNullException.ThrowIfNull(content);

        var displayName = StripToFileName(clientFileName);
        var extension = Path.GetExtension(displayName);
        var contentType = FileStorageLimits.ContentTypeForExtension(extension);
        if (contentType is null || !IsAllowedBy(rules, contentType))
        {
            return FileStoreResult.Rejected("Dieser Dateityp ist nicht erlaubt.");
        }

        var maxBytes = Math.Min(rules?.MaxBytesPerFile ?? FileStorageLimits.MaxFileBytes, FileStorageLimits.MaxFileBytes);

        // ponytail: one file buffered in memory (at most MaxFileBytes) to check size and content
        // before anything is written; stream through a temp file if the cap rises.
        using var buffer = new MemoryStream();
        await CopyAtMostAsync(content, buffer, maxBytes + 1, cancellationToken);
        if (buffer.Length == 0)
        {
            return FileStoreResult.Rejected("Die Datei ist leer.");
        }

        if (buffer.Length > maxBytes)
        {
            return FileStoreResult.Rejected("Die Datei ist zu gross.");
        }

        if (!FileStorageLimits.ContentMatches(contentType, buffer.GetBuffer().AsSpan(0, (int)buffer.Length)))
        {
            return FileStoreResult.Rejected("Der Inhalt passt nicht zum Dateityp.");
        }

        var stem = Path.GetFileNameWithoutExtension(displayName).Trim();
        if (string.IsNullOrWhiteSpace(stem))
        {
            displayName = "datei" + extension.ToLowerInvariant();
        }
        else if (displayName.Length > MaxDisplayNameLength)
        {
            displayName = stem[..Math.Min(stem.Length, MaxDisplayNameLength - extension.Length)] + extension;
        }

        var reference = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        // CORE-14: new files go to the administrator-selected provider, or to the core default.
        using (var lease = _providerRegistry.Resolve<IPluginBlobStorageProvider>(PluginCapabilityKeys.StorageBlob))
        {
            var backend = lease.Instance ?? _localBackend;
            var backendName = lease.Instance is null ? LocalFileStorageBackend.BackendName : lease.ModuleId;

            buffer.Position = 0;
            try
            {
                await backend.WriteAsync(reference, buffer, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Datei {Reference} konnte im Speicher '{Backend}' nicht abgelegt werden.", reference, backendName);
                return FileStoreResult.Rejected("Die Datei konnte nicht gespeichert werden.");
            }

            _dbContext.StoredFiles.Add(new StoredFile
            {
                Reference = reference,
                OwnerModuleId = ownerModuleId,
                PageKey = pageKey,
                FileName = displayName,
                ContentType = contentType,
                SizeBytes = buffer.Length,
                Backend = backendName,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = uploaderUserId,
            });

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // No row means nobody can ever reach these bytes; do not leave them behind.
                await backend.DeleteAsync(reference, CancellationToken.None);
                throw;
            }
        }

        await _auditLogService.LogAsync(
            new AuditLogRecord(
                "file.stored",
                Actor: uploaderUserId,
                Source: $"plugin:{ownerModuleId}",
                TargetType: nameof(StoredFile),
                TargetId: reference,
                Metadata: new { pageKey, contentType, sizeBytes = buffer.Length }),
            cancellationToken);

        return new FileStoreResult(new PluginFileReference(reference, displayName, contentType, buffer.Length), null);
    }

    public Task<StoredFile?> FindAsync(string reference, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return Task.FromResult<StoredFile?>(null);
        }

        return _dbContext.StoredFiles.AsNoTracking()
            .FirstOrDefaultAsync(file => file.Reference == reference, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, PluginFileReference>> GetDisplayInfoAsync(
        string ownerModuleId,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default)
    {
        var wanted = references.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.Ordinal).ToList();
        if (string.IsNullOrWhiteSpace(ownerModuleId) || wanted.Count == 0)
        {
            return new Dictionary<string, PluginFileReference>();
        }

        var files = await _dbContext.StoredFiles.AsNoTracking()
            .Where(file => wanted.Contains(file.Reference))
            .Select(file => new { file.OwnerModuleId, Info = new PluginFileReference(file.Reference, file.FileName, file.ContentType, file.SizeBytes) })
            .ToListAsync(cancellationToken);

        // Owner compared like DeleteAsync does, after the one query.
        return files
            .Where(file => string.Equals(file.OwnerModuleId, ownerModuleId, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(file => file.Info.Reference, file => file.Info, StringComparer.Ordinal);
    }

    public async Task<Stream?> OpenReadAsync(StoredFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (IsLocal(file.Backend))
        {
            return await _localBackend.OpenReadAsync(file.Reference, cancellationToken);
        }

        using var lease = RentRecordedBackend(file.Backend);
        await using var stream = await lease.Instance!.OpenReadAsync(file.Reference, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        // ponytail: a plugin backend's stream is copied out before its lease ends, so it never
        // outlives the plugin scope; hand the lease to the response if files get large.
        var copy = new MemoryStream();
        await stream.CopyToAsync(copy, cancellationToken);
        copy.Position = 0;
        return copy;
    }

    public async Task<bool> DeleteAsync(string ownerModuleId, string reference, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerModuleId);

        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var file = await _dbContext.StoredFiles.FirstOrDefaultAsync(f => f.Reference == reference, cancellationToken);
        if (file is null || !string.Equals(file.OwnerModuleId, ownerModuleId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        await DeleteBytesAsync(file, cancellationToken);

        _dbContext.StoredFiles.Remove(file);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(
            new AuditLogRecord(
                "file.deleted",
                Actor: string.IsNullOrWhiteSpace(actor) ? "system" : actor,
                Source: $"plugin:{file.OwnerModuleId}",
                TargetType: nameof(StoredFile),
                TargetId: file.Reference,
                Metadata: new { file.PageKey, file.ContentType, file.SizeBytes }),
            cancellationToken);

        return true;
    }

    public async Task<FileBulkDeleteResult> DeleteAllForModuleAsync(string ownerModuleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerModuleId);

        // Owner compared case-insensitively, like DeleteAsync (module ids are ASCII).
        var owner = ownerModuleId.ToLowerInvariant();
        var files = await _dbContext.StoredFiles
            .Where(file => file.OwnerModuleId.ToLower() == owner)
            .ToListAsync(cancellationToken);

        var failed = 0;
        foreach (var file in files)
        {
            try
            {
                await DeleteBytesAsync(file, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                _logger.LogWarning(exception, "Datei {Reference} konnte im Speicher '{Backend}' nicht geloescht werden; der Eintrag wird trotzdem entfernt.", file.Reference, file.Backend);
            }
        }

        _dbContext.StoredFiles.RemoveRange(files);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new FileBulkDeleteResult(files.Count, failed);
    }

    private async Task DeleteBytesAsync(StoredFile file, CancellationToken cancellationToken)
    {
        if (IsLocal(file.Backend))
        {
            await _localBackend.DeleteAsync(file.Reference, cancellationToken);
            return;
        }

        using var lease = RentRecordedBackend(file.Backend);
        await lease.Instance!.DeleteAsync(file.Reference, cancellationToken);
    }

    private static bool IsLocal(string backend)
        => string.Equals(backend, LocalFileStorageBackend.BackendName, StringComparison.Ordinal);

    /// <summary>
    /// The provider of the plugin that holds the bytes, whether or not it is still the selected one.
    /// No fallback: bytes are only ever where the row says they are.
    /// </summary>
    private PluginContributionLease<IPluginBlobStorageProvider> RentRecordedBackend(string backend)
    {
        var registration = _providerRegistry.GetRegistrations(PluginCapabilityKeys.StorageBlob)
            .FirstOrDefault(r => string.Equals(r.ModuleId, backend, StringComparison.OrdinalIgnoreCase));
        if (registration is not null)
        {
            var lease = _contributionActivator.Rent<IPluginBlobStorageProvider>(registration.ModuleId, registration.ProviderType);
            if (lease.Instance is not null)
            {
                return lease;
            }

            lease.Dispose();
        }

        _logger.LogError("Der fuer eine Datei eingetragene Speicher '{Backend}' ist nicht verfuegbar.", backend);
        throw new FileStorageBackendUnavailableException(backend);
    }

    private static bool IsAllowedBy(FileStoreRules? rules, string contentType)
        => rules?.AllowedContentTypes is not { Count: > 0 } allowed
           || allowed.Contains(contentType, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The last path segment of the client's name, without control characters. It is display data
    /// only: storage paths use the reference.
    /// </summary>
    private static string StripToFileName(string? clientFileName)
    {
        var name = clientFileName ?? string.Empty;
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        return new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
    }

    private static async Task CopyAtMostAsync(Stream source, Stream destination, long limit, CancellationToken cancellationToken)
    {
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while (total < limit
               && (read = await source.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, limit - total)), cancellationToken)) > 0)
        {
            await destination.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
            total += read;
        }
    }
}
