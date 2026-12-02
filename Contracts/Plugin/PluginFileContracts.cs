using System.Text.Json;

namespace ClubGear.Plugin.Contracts;

/// <summary>
/// Contract 1.17.0 (CORE-02). What a plugin may do with the files stored for it. The facade is
/// bound to the plugin's own module id: a reference owned by another module is never touched.
/// </summary>
public interface IPluginFileFacade
{
    /// <summary>
    /// Deletes a file this plugin owns, bytes first, then the host's record. Returns <c>false</c>
    /// when the reference is unknown or belongs to another module, and changes nothing then.
    /// </summary>
    Task<bool> DeleteAsync(string reference, CancellationToken cancellationToken = default);
}

internal sealed class NoPluginFiles : IPluginFileFacade
{
    public static readonly NoPluginFiles Instance = new();

    public Task<bool> DeleteAsync(string reference, CancellationToken cancellationToken = default)
        => Task.FromResult(false);
}

/// <summary>
/// Contract 1.17.0 (CORE-02). The provider interface for <see cref="PluginCapabilityKeys.StorageBlob"/>.
/// The host keeps metadata, validation and authorization; a provider only stores opaque bytes
/// under a host-generated key.
/// </summary>
public interface IPluginBlobStorageProvider
{
    Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>The stored bytes, or <c>null</c> when nothing is stored under <paramref name="key"/>.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Removes the bytes. A key with nothing stored under it is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// Contract 1.17.0 (CORE-02). Limits a plugin declares for a <see cref="PluginSchemaFieldType.File"/>
/// field. The host enforces them, and each can only narrow its own limit: at most 10 files per field,
/// 10 MB per file, and its own type allowlist.
/// </summary>
public sealed record PluginFileFieldOptions
{
    /// <summary>Most files the field accepts. Values below 1 count as 1.</summary>
    public int MaxFiles { get; init; } = 1;

    public long? MaxBytesPerFile { get; init; }

    /// <summary>Content types the field accepts, for example <c>image/jpeg</c>. <c>null</c> or empty: the host allowlist.</summary>
    public IReadOnlyList<string>? AllowedContentTypes { get; init; }
}

/// <summary>
/// Contract 1.17.0 (CORE-02). A stored file as a plugin sees it: an opaque host reference plus
/// display data. A plugin never receives bytes or a storage path.
/// </summary>
public sealed record PluginFileReference(string Reference, string FileName, string ContentType, long SizeBytes)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads the argument value the host sets for a File field. Returns an empty list for a
    /// missing or malformed value, so a plugin never has to guess at the encoding.
    /// </summary>
    public static IReadOnlyList<PluginFileReference> ParseArgument(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<PluginFileReference>();
        }

        try
        {
            return JsonSerializer.Deserialize<PluginFileReference[]>(value, JsonOptions)?
                .Where(file => file is not null && !string.IsNullOrWhiteSpace(file.Reference))
                .ToArray()
                ?? Array.Empty<PluginFileReference>();
        }
        catch (JsonException)
        {
            return Array.Empty<PluginFileReference>();
        }
    }

    /// <summary>The argument value of a File field: a JSON array of references.</summary>
    public static string ToArgument(IReadOnlyList<PluginFileReference> references)
    {
        ArgumentNullException.ThrowIfNull(references);
        return JsonSerializer.Serialize(references, JsonOptions);
    }
}
