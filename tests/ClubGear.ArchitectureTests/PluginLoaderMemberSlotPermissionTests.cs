using ClubGear.ArchitectureTests.Fixtures;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Plugins.Installation;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Contract 1.18.0. A member slot's RequiredPermission has to be a permission the manifest declares,
/// otherwise the host check could never be satisfied and would only look like protection.
/// </summary>
public sealed class PluginLoaderMemberSlotPermissionTests
{
    [Fact]
    public async Task Loader_Rejects_AMemberSlotWhoseRequiredPermissionIsNotDeclared()
    {
        var result = await LoadAsync(typeof(UndeclaredSlotPermissionModule));

        Assert.False(result.Success);
        Assert.Contains("plugin.slot.undeclared", result.Error);
        Assert.Contains("'slot.secret.read'", result.Error);
    }

    [Fact]
    public async Task Loader_Accepts_AMemberSlotWhoseRequiredPermissionIsDeclared()
    {
        var result = await LoadAsync(typeof(DeclaredSlotPermissionModule));

        Assert.True(result.Success, result.Error);
        var provider = Assert.Single(result.LoadedPlugin!.Runtime.MemberProviders);
        Assert.Equal("slot.secret.read", provider.RequiredPermission);
    }

    // Grants are compared exactly, so a key differing only in case could never be satisfied; and a
    // blank key must not pass as "no check".
    [Theory]
    [InlineData(typeof(CaseMismatchSlotPermissionModule))]
    [InlineData(typeof(BlankSlotPermissionModule))]
    public async Task Loader_Rejects_ACaseMismatchedOrBlankRequiredPermission(Type moduleType)
    {
        var result = await LoadAsync(moduleType);

        Assert.False(result.Success);
        Assert.Contains("Mitglieds-Slot", result.Error);
    }

    [Fact]
    public void Version_IsAtLeast_1_18_0_And_TheFloor_StaysAt_1_13_0()
    {
        Assert.True(ContractVersion.Current >= new Version(1, 18, 0));
        Assert.Equal(new Version(1, 13, 0), ContractVersion.MinimumSupported);
        Assert.Null(new PluginMemberProviderContribution(PluginMemberSlotKind.DetailCard, "T").RequiredPermission);
    }

    private static async Task<PluginLoadResult> LoadAsync(Type moduleType)
    {
        var packageStore = new FileSystemPluginPackageStore(
            Path.Combine(Path.GetTempPath(), "clubgear-plugin-slot-permission-tests", Guid.NewGuid().ToString("N")));
        var module = (IPluginModule)Activator.CreateInstance(moduleType)!;
        var record = await PluginTestPackageBuilder.CreateStoredPluginRecordAsync(
            packageStore,
            module.Manifest.ModuleId,
            module.Manifest.DisplayName,
            moduleType.FullName!);

        return await new PluginLoader(packageStore, NullLogger<PluginLoader>.Instance).LoadAsync(record);
    }

    public sealed class SlotPermissionDetailCardProvider
    {
        public SlotPermissionDetailCardProvider(IPluginHostContext hostContext)
        {
            HostContext = hostContext;
        }

        public IPluginHostContext HostContext { get; }
    }

    public sealed class UndeclaredSlotPermissionModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = SlotManifest("plugin.slot.undeclared", ["members.read"]);

        public void RegisterContributions(IPluginContributionSink sink) => RegisterSlot(sink, "slot.secret.read");
    }

    public sealed class DeclaredSlotPermissionModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = SlotManifest("plugin.slot.declared", ["members.read", "slot.secret.read"]);

        public void RegisterContributions(IPluginContributionSink sink) => RegisterSlot(sink, "slot.secret.read");
    }

    public sealed class CaseMismatchSlotPermissionModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = SlotManifest("plugin.slot.case", ["slot.secret.read"]);

        public void RegisterContributions(IPluginContributionSink sink) => RegisterSlot(sink, "Slot.Secret.Read");
    }

    public sealed class BlankSlotPermissionModule : IPluginModule
    {
        public PluginManifest Manifest { get; } = SlotManifest("plugin.slot.blank", ["members.read"]);

        public void RegisterContributions(IPluginContributionSink sink) => RegisterSlot(sink, " ");
    }

    private static PluginManifest SlotManifest(string key, string[] permissions) => new(
        key,
        "Slot Permission Test Plugin",
        new Version(1, 0, 0),
        "Tests",
        "MIT",
        key switch
        {
            "plugin.slot.declared" => typeof(DeclaredSlotPermissionModule).FullName!,
            "plugin.slot.case" => typeof(CaseMismatchSlotPermissionModule).FullName!,
            "plugin.slot.blank" => typeof(BlankSlotPermissionModule).FullName!,
            _ => typeof(UndeclaredSlotPermissionModule).FullName!,
        },
        ">=1.13.0",
        permissions,
        ["member.detail"]);

    private static void RegisterSlot(IPluginContributionSink sink, string requiredPermission)
        => sink.AddMemberProvider(new PluginMemberProviderContribution(
            PluginMemberSlotKind.DetailCard,
            typeof(SlotPermissionDetailCardProvider).FullName!)
        {
            RequiredPermission = requiredPermission
        });
}
