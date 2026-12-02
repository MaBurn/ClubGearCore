using ClubGear.ArchitectureTests.Fixtures;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Plugins.Installation;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-04. The loader applies the plugin.json kind rules to the code manifest, and the code may
/// not declare a kind, default channel or permission beyond what install stored from plugin.json.
/// </summary>
public sealed class PluginLoaderNotificationKindTests
{
    [Fact]
    public async Task Loader_Rejects_Module_WithInvalidCodeDeclaredKind()
    {
        var result = await LoadAsync("plugin.kinds.invalid", typeof(InvalidKindPluginModule));

        Assert.False(result.Success);
        Assert.Contains("Benachrichtigungsarten", result.Error);
        Assert.Contains("Bad Key", result.Error);
    }

    private const string InstalledValidKinds =
        """[{"Key":"rental.status-changed","DisplayName":"Statusaenderung","DefaultChannels":["email","inapp"]}]""";

    [Fact]
    public async Task Loader_Accepts_Module_WithValidCodeDeclaredKind()
    {
        var result = await LoadAsync("plugin.kinds.valid", typeof(ValidKindPluginModule), InstalledValidKinds);

        Assert.True(result.Success, result.Error);
    }

    [Fact]
    public async Task Loader_Rejects_Module_WhoseCodeKind_WasNotStoredAtInstall()
    {
        var result = await LoadAsync("plugin.kinds.valid", typeof(ValidKindPluginModule), "[]");

        Assert.False(result.Success);
        Assert.Contains("rental.status-changed", result.Error);
        Assert.Contains("plugin.json", result.Error);
    }

    [Fact]
    public async Task Loader_Rejects_Module_WhoseCodeKind_AddsADefaultChannel()
    {
        var result = await LoadAsync(
            "plugin.kinds.valid",
            typeof(ValidKindPluginModule),
            """[{"Key":"rental.status-changed","DisplayName":"Statusaenderung","DefaultChannels":["inapp"]}]""");

        Assert.False(result.Success);
        Assert.Contains("rental.status-changed", result.Error);
    }

    [Fact]
    public async Task Loader_Rejects_CodeKinds_WhenStoredKinds_AreUnreadable()
    {
        var result = await LoadAsync("plugin.kinds.valid", typeof(ValidKindPluginModule), "{not json");

        Assert.False(result.Success);
        Assert.Contains("rental.status-changed", result.Error);
    }

    [Fact]
    public async Task Loader_Rejects_Module_WhoseCodePermission_WasNotStoredAtInstall()
    {
        var result = await LoadAsync(
            "plugin.kinds.valid", typeof(ValidKindPluginModule), InstalledValidKinds, installedPermissionsJson: "[]");

        Assert.False(result.Success);
        Assert.Contains("members.read", result.Error);
        Assert.Contains("plugin.json", result.Error);
    }

    [Fact]
    public async Task Loader_Accepts_Module_WhoseStoredPermissions_CoverTheCode_IgnoringCase()
    {
        var result = await LoadAsync(
            "plugin.kinds.valid", typeof(ValidKindPluginModule), InstalledValidKinds,
            installedPermissionsJson: """["MEMBERS.READ","extra.read"]""");

        Assert.True(result.Success, result.Error);
    }

    private static async Task<PluginLoadResult> LoadAsync(
        string moduleId, Type moduleType, string? installedKindsJson = null, string? installedPermissionsJson = null)
    {
        var packageStore = new FileSystemPluginPackageStore(
            Path.Combine(Path.GetTempPath(), "clubgear-plugin-kind-tests", Guid.NewGuid().ToString("N")));
        var record = await PluginTestPackageBuilder.CreateStoredPluginRecordAsync(
            packageStore, moduleId, "Kind Test Plugin", moduleType.FullName!);
        if (installedKindsJson is not null)
        {
            record.NotificationKindsJson = installedKindsJson;
        }

        if (installedPermissionsJson is not null)
        {
            record.PermissionsJson = installedPermissionsJson;
        }

        return await new PluginLoader(packageStore, NullLogger<PluginLoader>.Instance).LoadAsync(record);
    }

    private static PluginManifest CreateManifest(string moduleId, Type moduleType, params PluginNotificationKind[] kinds)
        => new PluginManifest(
            moduleId,
            "Kind Test Plugin",
            new Version(1, 0, 0),
            "Tests",
            "MIT",
            moduleType.FullName!,
            ">=1.13.0",
            ["members.read"],
            ["member.detail"]) with { NotificationKinds = kinds };

    public sealed class InvalidKindPluginModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = CreateManifest(
            "plugin.kinds.invalid",
            typeof(InvalidKindPluginModule),
            new PluginNotificationKind("Bad Key", "Kaputt", []));

        public void RegisterContributions(IPluginContributionSink sink)
        {
        }
    }

    public sealed class ValidKindPluginModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = CreateManifest(
            "plugin.kinds.valid",
            typeof(ValidKindPluginModule),
            new PluginNotificationKind("rental.status-changed", "Statusaenderung", [PluginNotificationChannels.Email, "inapp"]));

        public void RegisterContributions(IPluginContributionSink sink)
        {
        }
    }
}
