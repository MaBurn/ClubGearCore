using ClubGear.Services.Core;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Slice 7 (CORE-41 time): host times are shown in Europe/Berlin, independent of the server zone.
/// These tests fail when the runtime has no tzdata, which is the point: production needs it.
/// </summary>
public sealed class ClubTimeTests
{
    [Fact]
    public void Zone_IsEuropeBerlin_AndResolvesFromTheSystemTimeZoneDatabase()
    {
        Assert.Equal("Europe/Berlin", ClubTime.ZoneId);
        Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(ClubTime.ZoneId));
    }

    [Theory]
    // Spring forward 2026-03-29: 01:00 UTC is 03:00 CEST, one minute earlier is 01:59 CET.
    [InlineData("2026-03-29T00:59:00", "29.03.2026 01:59")]
    [InlineData("2026-03-29T01:00:00", "29.03.2026 03:00")]
    // Fall back 2026-10-25: 00:59 UTC is 02:59 CEST, 01:00 UTC is 02:00 CET.
    [InlineData("2026-10-25T00:59:00", "25.10.2026 02:59")]
    [InlineData("2026-10-25T01:00:00", "25.10.2026 02:00")]
    [InlineData("2026-01-15T23:30:00", "16.01.2026 00:30")]
    public void Format_ConvertsUtcInstants_AcrossBothDstEdges(string utc, string expected)
    {
        var instant = DateTime.SpecifyKind(DateTime.Parse(utc, System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);

        Assert.Equal(expected, ClubTime.Format(instant, "dd.MM.yyyy HH:mm"));
        Assert.Equal(expected, ClubTime.Format(new DateTimeOffset(instant), "dd.MM.yyyy HH:mm"));
    }

    [Fact]
    public void Format_TreatsUnspecifiedAsUtc_AndNullAsNull()
    {
        var unspecified = new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal("01.07.2026 12:00", ClubTime.Format(unspecified, "dd.MM.yyyy HH:mm"));
        Assert.Null(ClubTime.Format((DateTime?)null, "dd.MM.yyyy"));
        Assert.Null(ClubTime.Format((DateTimeOffset?)null, "dd.MM.yyyy"));
    }

    [Fact]
    public void Format_DateTimeOffset_UsesTheInstant_NotItsOffset()
    {
        var offsetValue = new DateTimeOffset(2026, 7, 1, 8, 0, 0, TimeSpan.FromHours(-4));

        Assert.Equal("01.07.2026 14:00", ClubTime.Format(offsetValue, "dd.MM.yyyy HH:mm"));
    }

    [Theory]
    [InlineData("2026-03-29", "29.03.2026", "2026-03-29")]
    [InlineData("2026-07-01T10:00:00Z", "01.07.2026 12:00", "2026-07-01T10:00:00Z")]
    [InlineData("2026-07-01T10:00", "01.07.2026 12:00", "2026-07-01T10:00:00Z")]
    [InlineData("2026-07-01 10:00:00", "01.07.2026 12:00", "2026-07-01T10:00:00Z")]
    [InlineData("2026-07-01T10:00:00+02:00", "01.07.2026 10:00", "2026-07-01T08:00:00Z")]
    [InlineData("2026-12-31T23:30:00Z", "01.01.2027 00:30", "2026-12-31T23:30:00Z")]
    public void FormatDateCell_FormatsIsoDatesAndDateTimes(string cell, string text, string machine)
    {
        var result = ClubTime.FormatDateCell(cell);

        Assert.Equal(text, result.Text);
        Assert.Equal(machine, result.DateTime);
    }

    [Theory]
    [InlineData("31.12.2026")]
    [InlineData("bald")]
    [InlineData("2026-13-45")]
    [InlineData("<b>2026-01-01</b>")]
    [InlineData("  ")]
    [InlineData("")]
    public void FormatDateCell_ReturnsAnythingElseVerbatim(string cell)
    {
        var result = ClubTime.FormatDateCell(cell);

        Assert.Equal(cell, result.Text);
        Assert.Null(result.DateTime);
    }

    [Fact]
    public void FormatDateCell_Null_IsEmpty()
    {
        Assert.Equal((string.Empty, (string?)null), ClubTime.FormatDateCell(null));
    }

    [Fact]
    public void NoViewUsesTheServerZone()
    {
        var views = Path.Combine(ProjectRoot(), "Views");
        var offenders = Directory.EnumerateFiles(views, "*.cshtml", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("ToLocalTime(", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(views, path))
            .ToList();

        Assert.Empty(offenders);
    }

    private static string ProjectRoot()
    {
        for (var current = new DirectoryInfo(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "ClubGear.csproj")))
            {
                return current.FullName;
            }
        }

        throw new InvalidOperationException("Projektwurzel mit ClubGear.csproj wurde nicht gefunden.");
    }
}
