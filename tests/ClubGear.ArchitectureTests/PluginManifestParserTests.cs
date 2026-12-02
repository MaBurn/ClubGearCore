using ClubGear.Plugin.Contracts;
using ClubGear.Services.Plugins.Manifest;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginManifestParserTests
{
    private readonly PluginManifestParser _sut = new();

    [Fact]
        public void Parse_ReturnsValidResult_ForCanonicalPluginJsonManifest()
    {
        var json =
            """
            {
                            "key": "clubgear.members.analytics",
                            "name": "Members Analytics",
                            "version": "1.2.0",
                            "author": "ClubGear",
                            "license": "Proprietary",
                            "category": "member-profile",
                            "entryPoint": "Members.Analytics.PluginModule",
                            "requiredCoreVersion": ">=1.0.0",
                            "permissions": ["Plugin_Analytics_View"],
                            "extensionPoints": ["member.detail", "member.edit"]
            }
            """;

        var result = _sut.Parse(json);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Empty(result.Errors);
                Assert.Equal("clubgear.members.analytics", result.Manifest!.Key);
                Assert.Equal("Members Analytics", result.Manifest.Name);
                Assert.Equal(new Version(1, 2, 0), result.Manifest.Version);
                Assert.Equal("ClubGear", result.Manifest.Author);
                Assert.Equal("Proprietary", result.Manifest.License);
                Assert.Equal("Members.Analytics.PluginModule", result.Manifest.EntryPoint);
                Assert.Equal(">=1.0.0", result.Manifest.RequiredCoreVersion);
                Assert.Contains("Plugin_Analytics_View", result.Manifest.Permissions);
                Assert.Contains("member.detail", result.Manifest.ExtensionPoints);
                Assert.Equal("member-profile", result.Manifest.Category);
    }

    [Fact]
        public void Parse_ReturnsValidResult_ForLegacyManifestAlias()
        {
                var json =
                        """
                        {
                            "moduleId": "clubgear.members.analytics",
                            "displayName": "Members Analytics",
                            "pluginVersion": "1.2.0",
                            "requiredContractVersion": "1.0.0",
                            "entryPointType": "Members.Analytics.PluginModule"
                        }
                        """;

                var result = _sut.Parse(json);

                Assert.True(result.IsValid);
                Assert.NotNull(result.Manifest);
                Assert.Equal("clubgear.members.analytics", result.Manifest!.Key);
                Assert.Equal("Members Analytics", result.Manifest.Name);
                Assert.Equal("Unknown", result.Manifest.Author);
                Assert.Equal("Unspecified", result.Manifest.License);
                Assert.Equal("1.0.0", result.Manifest.RequiredCoreVersion);
                Assert.Empty(result.Manifest.Permissions);
                Assert.Empty(result.Manifest.ExtensionPoints);
                Assert.Equal("General", result.Manifest.Category);
        }

        [Fact]
        public void Parse_ReturnsInvalidResult_ForSchemaViolations()
    {
        var json =
            """
            {
                            "name": "Members Analytics",
                            "version": "not-a-version",
                            "author": "ClubGear",
                            "license": "Proprietary",
                            "entryPoint": "Members.Analytics.PluginModule",
                            "requiredCoreVersion": "^1.0.0",
                            "permissions": ["Plugin_Analytics_View"],
                            "extensionPoints": ["member.detail"]
            }
            """;

        var result = _sut.Parse(json);

        Assert.False(result.IsValid);
        Assert.Null(result.Manifest);
        Assert.Contains(result.Errors, error => error.Contains("key"));
        Assert.Contains(result.Errors, error => error.Contains("version"));
        Assert.Contains(result.Errors, error => error.Contains("requiredCoreVersion"));
    }

    [Fact]
    public void Parse_ReturnsInvalidResult_ForUnknownExtensionPoint()
    {
        var json =
            """
            {
                "key": "clubgear.test.plugin",
                "name": "Test Plugin",
                "version": "1.0.0",
                "author": "ClubGear",
                "license": "Proprietary",
                "category": "member-profile",
                "entryPoint": "Test.PluginModule",
                "requiredCoreVersion": ">=1.0.0",
                "permissions": [],
                "extensionPoints": ["member.detail", "unknown.slot"]
            }
            """;

        var result = _sut.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unknown.slot"));
    }

    [Fact]
    public void Parse_ReturnsInvalidResult_ForAllUnknownExtensionPoints()
    {
        var json =
            """
            {
                "key": "clubgear.test.plugin",
                "name": "Test Plugin",
                "version": "1.0.0",
                "author": "ClubGear",
                "license": "Proprietary",
                "category": "member-profile",
                "entryPoint": "Test.PluginModule",
                "requiredCoreVersion": ">=1.0.0",
                "permissions": [],
                "extensionPoints": ["vendor.custom", "other.fake"]
            }
            """;

        var result = _sut.Parse(json);

        Assert.False(result.IsValid);
        Assert.True(result.Errors.Count >= 2);
    }

    [Fact]
    public void Parse_ReturnsValidResult_ForAllKnownExtensionPoints()
    {
        var json =
            """
            {
                "key": "clubgear.test.plugin",
                "name": "Test Plugin",
                "version": "1.0.0",
                "author": "ClubGear",
                "license": "Proprietary",
                "category": "member-profile",
                "entryPoint": "Test.PluginModule",
                "requiredCoreVersion": ">=1.0.0",
                "permissions": [],
                "extensionPoints": [
                    "member.detail",
                    "member.edit",
                    "member.badge",
                    "member.action",
                    "selfservice.profile",
                    "admin.functions",
                    "runtime.route",
                    "nav.main",
                    "page.generic",
                    "audit.sink",
                    "identity.provider"
                ]
            }
            """;

        var result = _sut.Parse(json);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Equal(PluginExtensionPoints.All.Count, result.Manifest!.ExtensionPoints.Count);
        Assert.Equal(
            PluginExtensionPoints.All.OrderBy(value => value),
            result.Manifest.ExtensionPoints.OrderBy(value => value));
    }

    [Fact]
    public void Parse_ReturnsValidResult_ForEmptyExtensionPoints()
    {
        var json =
            """
            {
                "key": "clubgear.test.plugin",
                "name": "Test Plugin",
                "version": "1.0.0",
                "author": "ClubGear",
                "license": "Proprietary",
                "category": "member-profile",
                "entryPoint": "Test.PluginModule",
                "requiredCoreVersion": ">=1.0.0",
                "permissions": []
            }
            """;

        var result = _sut.Parse(json);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Empty(result.Manifest!.ExtensionPoints);
    }

    // ── CORE-04 notification kinds ──────────────────────────────────────────

    private static string ManifestWithKinds(string kindsJson)
        => $$"""
            {
              "key": "clubgear.rental",
              "name": "Rental",
              "version": "1.0.0",
              "entryPoint": "Rental.PluginModule",
              "requiredCoreVersion": ">=1.13.0",
              "notificationKinds": {{kindsJson}}
            }
            """;

    [Fact]
    public void Parse_ReadsNotificationKinds_AndDropsInboxFromDefaults()
    {
        var result = _sut.Parse(ManifestWithKinds(
            """
            [
              { "key": "rental.status-changed", "displayName": "Statusaenderung einer Ausleihe", "defaultChannels": ["email", "inapp"] },
              { "key": "rental.reminder", "displayName": "Erinnerung" }
            ]
            """));

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Collection(result.Manifest!.NotificationKinds,
            kind =>
            {
                Assert.Equal("rental.status-changed", kind.Key);
                Assert.Equal("Statusaenderung einer Ausleihe", kind.DisplayName);
                Assert.Equal(["email"], kind.DefaultChannels);
            },
            kind =>
            {
                Assert.Equal("rental.reminder", kind.Key);
                Assert.Empty(kind.DefaultChannels);
            });
    }

    [Fact]
    public void Parse_MissingNotificationKinds_MeansNone()
    {
        var result = _sut.Parse(
            """
            { "key": "k", "name": "n", "version": "1.0.0", "entryPoint": "E", "requiredCoreVersion": ">=1.13.0" }
            """);

        Assert.True(result.IsValid);
        Assert.Empty(result.Manifest!.NotificationKinds);
    }

    [Theory]
    [InlineData("Rental.Status")]
    [InlineData("-rental")]
    [InlineData("rental status")]
    [InlineData("")]
    public void Parse_RejectsInvalidKindKey(string key)
    {
        var result = _sut.Parse(ManifestWithKinds($$"""[{ "key": "{{key}}", "displayName": "X" }]"""));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Schlüssel", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_RejectsKeyWithTrailingNewline()
    {
        // JSON escape \n: .NET's "$" would accept a trailing newline, "\z" does not.
        var result = _sut.Parse(ManifestWithKinds("""[{ "key": "rental\n", "displayName": "X" }]"""));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Parse_RejectsDuplicateKindKey_IgnoringCase_AndCollectsEveryError()
    {
        var result = _sut.Parse(ManifestWithKinds(
            """
            [
              { "key": "rental.due", "displayName": "A" },
              { "key": "rental.due", "displayName": "" },
              { "key": "rental.other", "displayName": "B", "defaultChannels": ["bad channel"] }
            ]
            """));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("mehrfach", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("Anzeigenamen", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("bad channel", StringComparison.Ordinal));

        var errors = new List<string>();
        PluginNotificationKindRules.Normalize(
            [new PluginNotificationKind("rental.due", "A", []), new PluginNotificationKind("RENTAL.DUE", "B", [])],
            errors);
        Assert.Contains(errors, error => error.Contains("mehrfach", StringComparison.Ordinal));

        errors.Clear();
        PluginNotificationKindRules.Normalize(
            [new PluginNotificationKind("rental.due", "A", []), new PluginNotificationKind("rental.due", "B", [])],
            errors);
        Assert.Single(errors, error => error.Contains("mehrfach", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""["bad channel"]""")]
    [InlineData("""[":leading"]""")]
    [InlineData("""[""]""")]
    [InlineData("""[42]""")]
    [InlineData("\"email\"")]
    public void Parse_RejectsBadChannel(string channels)
    {
        var result = _sut.Parse(ManifestWithKinds($$"""[{ "key": "rental.due", "displayName": "X", "defaultChannels": {{channels}} }]"""));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Parse_AcceptsPluginChannelId_AndDisplayNameOf100Characters()
    {
        var displayName = new string('x', 100);
        var result = _sut.Parse(ManifestWithKinds($$"""[{ "key": "rental.due", "displayName": "{{displayName}}", "defaultChannels": ["clubgear.matrix:room"] }]"""));

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));

        var tooLong = _sut.Parse(ManifestWithKinds($$"""[{ "key": "rental.due", "displayName": "{{displayName}}x" }]"""));
        Assert.False(tooLong.IsValid);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("\"price\": 0,", "0")]
    [InlineData("\"price\": 12.50,", "12.50")]
    public void Parse_ReadsOptionalPrice(string priceProperty, string? expected)
    {
        var result = _sut.Parse(ManifestWithPrice(priceProperty));

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Equal(expected is null ? null : decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), result.Manifest!.Price);
    }

    [Theory]
    [InlineData("\"price\": \"12.50\",")]
    [InlineData("\"price\": -1,")]
    [InlineData("\"price\": 1e300,")]
    public void Parse_RejectsInvalidPrice(string priceProperty)
    {
        var result = _sut.Parse(ManifestWithPrice(priceProperty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("price"));
    }

    private static string ManifestWithPrice(string priceProperty) =>
        $$"""
        {
            "key": "clubgear.sample",
            "name": "Sample",
            "version": "1.0.0",
            {{priceProperty}}
            "entryPoint": "Sample.PluginModule",
            "requiredCoreVersion": ">=1.0.0"
        }
        """;

    [Fact]
    public void Parse_RejectsNonArrayNotificationKinds()
    {
        Assert.False(_sut.Parse(ManifestWithKinds("{}")).IsValid);
        Assert.False(_sut.Parse(ManifestWithKinds("[\"rental.due\"]")).IsValid);
    }
}
