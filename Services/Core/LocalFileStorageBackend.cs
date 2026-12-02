using System.Text.RegularExpressions;
using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Core;

/// <summary>
/// CORE-02. The core default for <see cref="PluginCapabilityKeys.StorageBlob"/>: bytes on the local
/// file system under <c>{root}/{key[0..2]}/{key}</c>. Keys are host-generated hex references, so no
/// part of a client's file name ever reaches the file system.
/// </summary>
public sealed partial class LocalFileStorageBackend : IPluginBlobStorageProvider
{
    /// <summary>The value of <see cref="ClubGear.Models.StoredFile.Backend"/> for files kept here.</summary>
    public const string BackendName = "local";

    public const string DefaultRootPath = "App_Data/files";

    public LocalFileStorageBackend(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        RootPath = Path.GetFullPath(rootPath);
    }

    public string RootPath { get; }

    /// <summary>
    /// <c>FileStorage:RootPath</c> as an absolute path; relative values resolve against the
    /// content root, an empty value is <see cref="DefaultRootPath"/>.
    /// </summary>
    public static string ResolveRoot(string? configuredRootPath, string contentRootPath)
        => Path.GetFullPath(
            string.IsNullOrWhiteSpace(configuredRootPath) ? DefaultRootPath : configuredRootPath,
            contentRootPath);

    /// <summary>
    /// Whether <paramref name="path"/> is <paramref name="parentPath"/> or lies below it. Compared
    /// case-insensitively, because the default macOS and Windows file systems are.
    /// </summary>
    public static bool IsInside(string path, string? parentPath)
    {
        if (string.IsNullOrWhiteSpace(parentPath))
        {
            return false;
        }

        var child = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parentPath)) + Path.DirectorySeparatorChar;
        return child.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
    }

    public async Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var target = GetPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        // Write under a temporary name and move on success, so a reader never sees half a file.
        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(stream, cancellationToken);
            }

            File.Move(temporary, target, overwrite: false);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = GetPath(key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        File.Delete(GetPath(key));
        return Task.CompletedTask;
    }

    private string GetPath(string key)
    {
        // The contract interface is public; refuse anything but a host reference, so no key can
        // walk out of the root.
        if (key is null || !ReferencePattern().IsMatch(key))
        {
            throw new ArgumentException("Ungueltiger Dateischluessel.", nameof(key));
        }

        return Path.Combine(RootPath, key[..2], key);
    }

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex ReferencePattern();
}

/// <summary>Bound from <c>FileStorage</c>; <see cref="RootPath"/> is already resolved to an absolute path.</summary>
public sealed class FileStorageOptions
{
    public string RootPath { get; set; } = string.Empty;
}
