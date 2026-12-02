using System.ComponentModel.DataAnnotations;

namespace ClubGear.Models;

/// <summary>
/// CORE-02. Metadata of one file uploaded through a generic plugin page. The bytes live in the
/// backend named by <see cref="Backend"/> under <see cref="Reference"/>; no part of the client's
/// file name reaches the storage path. <see cref="OwnerModuleId"/> is a generic owner key (the
/// precedent is <see cref="PluginPageColumnPreference.ModuleId"/>), not a plugin field on a core
/// table: only the owning module may delete the file.
/// </summary>
public class StoredFile
{
    public int Id { get; set; }

    /// <summary>32 lowercase hex characters from 16 random bytes; the only handle anyone gets.</summary>
    [Required]
    [MaxLength(32)]
    public string Reference { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string OwnerModuleId { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string PageKey { get; set; } = string.Empty;

    /// <summary>Sanitized display name. Shown to users, never used as a path.</summary>
    [Required]
    [MaxLength(150)]
    public string FileName { get; set; } = string.Empty;

    /// <summary>Derived by the host from extension and content, never the client's claim.</summary>
    [Required]
    [MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    /// <summary><c>local</c>, or the module id of the <c>storage.blob</c> provider that holds the bytes.</summary>
    [Required]
    [MaxLength(200)]
    public string Backend { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }
}
