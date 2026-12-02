using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ClubGear.Services.Core;

/// <summary>
/// Shows host times in the club's time zone, Europe/Berlin, independent of the server's local
/// zone. The zone is a code constant, not configuration; the runtime image must ship tzdata.
/// </summary>
public static partial class ClubTime
{
    public const string ZoneId = "Europe/Berlin";

    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    /// <summary>
    /// Formats an instant in Europe/Berlin. <see cref="DateTimeKind.Unspecified"/> counts as UTC,
    /// as <see cref="DateTime.ToLocalTime"/> did before.
    /// </summary>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Format(DateTime? value, string format)
    {
        if (value is not { } instant)
        {
            return null;
        }

        var utc = instant.Kind switch
        {
            DateTimeKind.Local => instant.ToUniversalTime(),
            _ => DateTime.SpecifyKind(instant, DateTimeKind.Utc)
        };

        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone).ToString(format, CultureInfo.InvariantCulture);
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static string? Format(DateTimeOffset? value, string format)
        => value is { } instant
            ? TimeZoneInfo.ConvertTime(instant, Zone).ToString(format, CultureInfo.InvariantCulture)
            : null;

    /// <summary>
    /// Display text and <c>&lt;time datetime&gt;</c> value of a plugin date cell. An ISO 8601 date
    /// gives <c>dd.MM.yyyy</c>; an ISO date-time (a missing offset means UTC) gives Europe/Berlin
    /// <c>dd.MM.yyyy HH:mm</c>. Anything else is returned verbatim with a <c>null</c> machine value.
    /// </summary>
    public static (string Text, string? DateTime) FormatDateCell(string? cell)
    {
        if (string.IsNullOrWhiteSpace(cell))
        {
            return (cell ?? string.Empty, null);
        }

        var trimmed = cell.Trim();

        if (IsoDate().IsMatch(trimmed)
            && DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return (date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), trimmed);
        }

        if (IsoDateTime().IsMatch(trimmed)
            && DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            return (Format(instant, "dd.MM.yyyy HH:mm"),
                instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        }

        return (cell, null);
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}")]
    private static partial Regex IsoDateTime();
}
