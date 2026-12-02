using System.Text;

namespace ClubGear.Services.Core;

/// <summary>
/// CORE-02. Host limits for uploaded files. Constants, not configuration: a plugin field can only
/// narrow them. The type of a file is derived from its extension and confirmed by its content; the
/// client's declared Content-Type is never used. SVG, HTML and every other active format are absent
/// on purpose.
/// </summary>
public static class FileStorageLimits
{
    public const long MaxFileBytes = 10L * 1024 * 1024;

    public const long MaxRequestBytes = 25L * 1024 * 1024;

    public const int MaxFilesPerField = 10;

    private static readonly Dictionary<string, string> ContentTypesByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".md"] = "text/markdown",
    };

    public static IReadOnlySet<string> AllowedContentTypes { get; } =
        ContentTypesByExtension.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The host content type for <paramref name="extension"/>, or <c>null</c> when it is not allowed.</summary>
    public static string? ContentTypeForExtension(string extension)
        => ContentTypesByExtension.TryGetValue(extension, out var contentType) ? contentType : null;

    /// <summary>Whether <paramref name="content"/> really is <paramref name="contentType"/>.</summary>
    public static bool ContentMatches(string contentType, ReadOnlySpan<byte> content) => contentType switch
    {
        "image/jpeg" => content.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }),
        "image/png" => content.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        "image/gif" => content.StartsWith("GIF87a"u8) || content.StartsWith("GIF89a"u8),
        "image/webp" => content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8),
        "application/pdf" => content.StartsWith("%PDF-"u8),
        "text/plain" or "text/markdown" => IsUtf8TextWithoutNul(content),
        _ => false,
    };

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static bool IsUtf8TextWithoutNul(ReadOnlySpan<byte> content)
    {
        if (content.Contains((byte)0))
        {
            return false;
        }

        try
        {
            StrictUtf8.GetCharCount(content);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
