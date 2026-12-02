using System.Runtime.Loader;
using System.Security.Claims;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using ClubGear.Services.Plugins.Runtime;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginNavEntryServiceTests
{
    private const string SamplePermissionKey = "sample.plugin.page.read";

    // ----------------------------------------------------------------
    // helpers
    // ----------------------------------------------------------------

    private static IPluginRegistryReader BuildRegistry(params RegisteredPluginRuntime[] runtimes)
    {
        var registry = new PluginRegistry();
        foreach (var rt in runtimes)
        {
            // We register a no-op module so the registry accepts the runtime.
            // The nav-entry service only calls GetRegisteredPlugins(), which
            // returns the runtime objects directly.
            registry.RegisterAsync(rt, new NoOpPluginModule(rt.ModuleId), AssemblyLoadContext.Default).GetAwaiter().GetResult();
        }

        return registry;
    }

    private static RegisteredPluginRuntime MakeRuntime(string moduleId, IReadOnlyList<PluginNavEntry> navEntries)
        => new RegisteredPluginRuntime(
            moduleId,
            moduleId,
            new Version(1, 0, 0),
            $"test:{moduleId}",
            Array.Empty<PluginRouteContribution>(),
            Array.Empty<PluginServiceContribution>(),
            Array.Empty<PluginMemberProviderContribution>(),
            Array.Empty<PluginBackgroundJobContribution>(),
            navEntries,
            Array.Empty<PluginAuditSinkContribution>(),
            Array.Empty<PluginIdentityProviderContribution>(),
            Array.Empty<PluginSelfServiceProfileProviderContribution>());

    private static ClaimsPrincipal UserWithPermissions(params string[] permissions)
    {
        var claims = permissions
            .Select(p => new Claim("permission", p))
            .ToList();
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static ClaimsPrincipal AnonymousUser()
        => new ClaimsPrincipal(new ClaimsIdentity());

    // ----------------------------------------------------------------
    // tests
    // ----------------------------------------------------------------

    [Fact]
    public async Task GetVisibleNavEntries_ReturnsEntry_WhenRequiredPermissionIsNull()
    {
        var entry = new PluginNavEntry("Open Nav", "bi-box", "/open", null, 10);
        var registry = BuildRegistry(MakeRuntime("plugin.a", new[] { entry }));
        var service = new PluginNavEntryService(registry, new StubPermissionService(_ => false));

        var result = await service.GetVisibleNavEntriesAsync(UserWithPermissions(), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Open Nav", result[0].Label);
    }

    [Fact]
    public async Task GetVisibleNavEntries_ReturnsNothing_ForAnonymousUser_EvenWithoutRequiredPermission()
    {
        // Every plugin page and route needs a signed-in user, so a nav entry is only a dead link
        // to an anonymous visitor.
        var entry = new PluginNavEntry("Open Nav", "bi-box", "/open", null, 10);
        var registry = BuildRegistry(MakeRuntime("plugin.a", new[] { entry }));
        var service = new PluginNavEntryService(registry, new StubPermissionService(_ => true));

        var result = await service.GetVisibleNavEntriesAsync(AnonymousUser(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetVisibleNavEntries_FiltersEntry_WhenPermissionNotHeld()
    {
        var entry = new PluginNavEntry("Secret Nav", "bi-lock", "/secret", "secret.read", 10);
        var registry = BuildRegistry(MakeRuntime("plugin.b", new[] { entry }));
        var service = new PluginNavEntryService(registry, new StubPermissionService(_ => false));

        var result = await service.GetVisibleNavEntriesAsync(UserWithPermissions(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetVisibleNavEntries_IncludesEntry_WhenPermissionIsHeld()
    {
        var entry = new PluginNavEntry("Members Nav", "bi-people", "/members", "members.read", 10);
        var registry = BuildRegistry(MakeRuntime("plugin.c", new[] { entry }));
        var service = new PluginNavEntryService(
            registry,
            new StubPermissionService(key => key == "members.read"));

        var result = await service.GetVisibleNavEntriesAsync(
            UserWithPermissions("members.read"), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Members Nav", result[0].Label);
    }

    [Fact]
    public async Task GetVisibleNavEntries_ReturnsSortedBySortOrderThenLabel()
    {
        var entries = new[]
        {
            new PluginNavEntry("Zebra", "bi-z", "/z", null, 20),
            new PluginNavEntry("Alpha", "bi-a", "/a", null, 20),
            new PluginNavEntry("First", "bi-f", "/f", null, 10),
        };
        var registry = BuildRegistry(MakeRuntime("plugin.d", entries));
        var service = new PluginNavEntryService(registry, new StubPermissionService(_ => false));

        var result = await service.GetVisibleNavEntriesAsync(UserWithPermissions(), CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.Equal("First", result[0].Label);   // SortOrder 10
        Assert.Equal("Alpha", result[1].Label);   // SortOrder 20, Label "Alpha" < "Zebra"
        Assert.Equal("Zebra", result[2].Label);   // SortOrder 20, Label "Zebra"
    }

    [Fact]
    public async Task GetVisibleNavEntries_IncludesEntry_WhenPermissionServiceGrantsItsPermission()
    {
        var entry = new PluginNavEntry(
            "Sample", "bi-box", "/sample", SamplePermissionKey, 10);
        var registry = BuildRegistry(MakeRuntime("sample.plugin", new[] { entry }));
        var service = new PluginNavEntryService(
            registry,
            new StubPermissionService(key => key == SamplePermissionKey));

        var result = await service.GetVisibleNavEntriesAsync(UserWithPermissions(), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Sample", result[0].Label);
    }

    [Fact]
    public async Task GetVisibleNavEntries_ExcludesEntry_WhenPermissionServiceDeniesItsPermission()
    {
        var entry = new PluginNavEntry(
            "Sample", "bi-box", "/sample", SamplePermissionKey, 10);
        var registry = BuildRegistry(MakeRuntime("sample.plugin", new[] { entry }));
        var service = new PluginNavEntryService(registry, new StubPermissionService(_ => false));

        var result = await service.GetVisibleNavEntriesAsync(UserWithPermissions(), CancellationToken.None);

        Assert.Empty(result);
    }

    // ----------------------------------------------------------------
    // NavigationLayoutService: position, groups and order of the main navigation
    // ----------------------------------------------------------------

    private static NavigationLayoutService LayoutService(InMemorySystemConfig? config = null, params PluginNavEntry[] pluginEntries)
        => new(config ?? new InMemorySystemConfig(), BuildRegistry(MakeRuntime("plugin.inv", pluginEntries)));

    private static NavigationItem Link(string key, string label) => new(key, label, Href: "/" + label);

    private static IEnumerable<string> Keys(IEnumerable<NavigationNode> nodes) => nodes.Select(n => n.Key);

    [Fact]
    public async Task Layout_WithoutSavedState_KeepsTheGivenOrder_AndPositionIsTop()
    {
        var service = LayoutService();

        var nodes = await service.ArrangeAsync([Link("b", "B"), Link("a", "A")]);

        Assert.Equal(new[] { "b", "a" }, Keys(nodes));
        Assert.Equal(NavigationPosition.Top, await service.GetPositionAsync());
    }

    [Theory]
    [InlineData("Left", NavigationPosition.Left)]
    [InlineData("right", NavigationPosition.Right)]
    [InlineData("42", NavigationPosition.Top)]
    [InlineData("sideways", NavigationPosition.Top)]
    public async Task Position_ReadsTheSavedValue_AndFallsBackToTop(string saved, NavigationPosition expected)
    {
        var config = new InMemorySystemConfig();
        await config.UpsertAsync("Navigation", "Position", saved, "");

        Assert.Equal(expected, await LayoutService(config).GetPositionAsync());
    }

    [Fact]
    public async Task Position_RoundTrips()
    {
        var service = LayoutService();

        await service.SetPositionAsync(NavigationPosition.Right);

        Assert.Equal(NavigationPosition.Right, await service.GetPositionAsync());
    }

    [Fact]
    public async Task Group_HoldsItsChildren_AndGroupWithoutVisibleChildIsDropped()
    {
        var service = LayoutService();
        await service.AddGroupAsync("Fahrzeuge", "bi-truck");
        var group = (await service.GetAdminTreeAsync()).Single(n => n.IsCustomGroup);
        await service.SetParentAsync(NavigationKeys.Members, group.Key);

        var visible = await service.ArrangeAsync([Link(NavigationKeys.Home, "Home"), Link(NavigationKeys.Members, "Mitglieder")]);
        var otherUser = await service.ArrangeAsync([Link(NavigationKeys.Home, "Home")]);

        Assert.Equal(new[] { NavigationKeys.Home, group.Key }, Keys(visible));
        var node = visible[1];
        Assert.Null(node.Href);
        Assert.True(node.IsGroup);
        Assert.Equal("Fahrzeuge", node.Label);
        Assert.Equal("bi-truck", node.Icon);
        Assert.Equal(new[] { NavigationKeys.Members }, Keys(node.Children));
        Assert.Equal(new[] { NavigationKeys.Home }, Keys(otherUser));
    }

    [Fact]
    public async Task Groups_MayNestUpToThreeLevels_ButNotDeeper_AndNeverIntoThemselves()
    {
        var service = LayoutService();
        await service.AddGroupAsync("A", null);
        await service.AddGroupAsync("B", null);
        await service.AddGroupAsync("C", null);
        var groups = (await service.GetAdminTreeAsync()).Where(n => n.IsCustomGroup).Select(n => n.Key).ToList();
        var (a, b, c) = (groups[0], groups[1], groups[2]);

        Assert.True(await service.SetParentAsync(b, a));                                       // A > B
        Assert.True(await service.SetParentAsync(NavigationKeys.Home, b));                     // A > B > Home (3 levels)
        Assert.False(await service.SetParentAsync(c, b));                                      // A > B > C > Home would be 4
        Assert.False(await service.SetParentAsync(a, a));                                      // into itself
        Assert.False(await service.SetParentAsync(a, b));                                      // into its own child
        Assert.False(await service.SetParentAsync(NavigationKeys.Admin, b));                   // a dropdown adds a level
        Assert.False(await service.SetParentAsync("entry:/missing", a));                       // unknown node
        Assert.False(await service.SetParentAsync(NavigationKeys.Members, NavigationKeys.Home)); // only groups hold children
    }

    [Fact]
    public async Task DeleteGroup_MovesItsChildrenUpToItsParent()
    {
        var service = LayoutService();
        await service.AddGroupAsync("Outer", null);
        await service.AddGroupAsync("Inner", null);
        var groups = (await service.GetAdminTreeAsync()).Where(n => n.IsCustomGroup).Select(n => n.Key).ToList();
        await service.SetParentAsync(groups[1], groups[0]);
        await service.SetParentAsync(NavigationKeys.Members, groups[1]);

        await service.DeleteGroupAsync(groups[1]);

        var tree = await service.GetAdminTreeAsync();
        Assert.DoesNotContain(tree, n => n.Key == groups[1]);
        Assert.Equal(groups[0], tree.Single(n => n.Key == NavigationKeys.Members).ParentKey);
    }

    [Fact]
    public async Task Move_SwapsWithTheSiblingOnly_AndIgnoresTheEnds()
    {
        var service = LayoutService();
        await service.AddGroupAsync("G", null);
        var group = (await service.GetAdminTreeAsync()).Single(n => n.IsCustomGroup).Key;
        await service.SetParentAsync(NavigationKeys.Inbox, group);
        await service.SetParentAsync(NavigationKeys.Members, group);

        await service.MoveAsync(NavigationKeys.Members, -1);
        await service.MoveAsync(NavigationKeys.Members, -1);   // already first in the group
        await service.MoveAsync("nope", 1);

        var order = (await service.GetAdminTreeAsync()).Select(n => n.Key).ToList();
        Assert.True(order.IndexOf(NavigationKeys.Members) < order.IndexOf(NavigationKeys.Inbox));
        Assert.Equal(order.IndexOf(group) + 1, order.IndexOf(NavigationKeys.Members));
        var admin = await service.GetAdminTreeAsync();
        Assert.True(admin.Single(n => n.Key == NavigationKeys.Members).IsFirstSibling);
        Assert.True(admin.Single(n => n.Key == NavigationKeys.Inbox).IsLastSibling);
    }

    [Fact]
    public async Task NewItems_ComeAfterTheSavedOnes_AndAUserSubsetKeepsTheSavedOrder()
    {
        var service = LayoutService();
        await service.MoveAsync(NavigationKeys.Members, -1);   // Members before Home

        var nodes = await service.ArrangeAsync([Link("entry:/new", "New"), Link(NavigationKeys.Home, "Home"), Link(NavigationKeys.Members, "Mitglieder")]);

        Assert.Equal(new[] { NavigationKeys.Members, NavigationKeys.Home, "entry:/new" }, Keys(nodes));
    }

    [Fact]
    public async Task GroupedPluginEntries_AreOneAdminNode_AndExternalRoutesAreIgnored()
    {
        var service = LayoutService(null,
            new PluginNavEntry("Lager", "bi-box", "/lager", null, 10) { GroupKey = "inventar", GroupLabel = "Inventar" },
            new PluginNavEntry("Kategorien", "bi-tag", "/kat", null, 20) { GroupKey = "inventar", GroupLabel = "Inventar" },
            new PluginNavEntry("Extern", "bi-x", "https://evil.example", null, 5));

        var tree = await service.GetAdminTreeAsync();

        Assert.Equal(
            new[] { NavigationKeys.Home, NavigationKeys.Members, NavigationKeys.Inbox, "group:inventar", NavigationKeys.Admin },
            tree.Select(n => n.Key));
        Assert.Equal("Inventar", tree.Single(n => n.Key == "group:inventar").Label);
    }

    [Fact]
    public async Task Reset_ForgetsGroupsAndOrder_ButKeepsThePosition()
    {
        var service = LayoutService();
        await service.SetPositionAsync(NavigationPosition.Left);
        await service.AddGroupAsync("G", null);
        await service.MoveAsync(NavigationKeys.Members, -1);

        await service.ResetAsync();

        Assert.DoesNotContain(await service.GetAdminTreeAsync(), n => n.IsCustomGroup);
        Assert.Equal(new[] { "x", "y" }, Keys(await service.ArrangeAsync([Link("x", "X"), Link("y", "Y")])));
        Assert.Equal(NavigationPosition.Left, await service.GetPositionAsync());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("{\"groups\":{\"core:home\":{\"label\":\"x\"}},\"nodes\":[{\"key\":\"a\",\"parent\":\"a\"}]}")]
    public async Task BrokenOrForeignLayoutValue_NeverBreaksTheNavigation(string saved)
    {
        var config = new InMemorySystemConfig();
        await config.UpsertAsync("Navigation", "Layout", saved, "");

        var nodes = await LayoutService(config).ArrangeAsync([Link("a", "A"), Link(NavigationKeys.Home, "Home")]);

        Assert.Equal(new[] { "a", NavigationKeys.Home }, Keys(nodes));
        Assert.All(nodes, n => Assert.False(n.IsGroup));
    }

    [Fact]
    public async Task ParentCycleInTheSavedValue_FallsBackToTheTopLevel()
    {
        var config = new InMemorySystemConfig();
        await config.UpsertAsync("Navigation", "Layout",
            "{\"groups\":{\"custom:a\":{\"label\":\"A\"},\"custom:b\":{\"label\":\"B\"}},"
            + "\"nodes\":[{\"key\":\"custom:a\",\"parent\":\"custom:b\"},{\"key\":\"custom:b\",\"parent\":\"custom:a\"},{\"key\":\"x\",\"parent\":\"custom:a\"}]}", "");

        var tree = await LayoutService(config).ArrangeAsync([Link("x", "X")]);

        Assert.NotEmpty(tree);   // terminates and still renders
    }

    [Theory]
    [InlineData("bi-truck", "bi-truck")]
    [InlineData("  bi-box-seam ", "bi-box-seam")]
    [InlineData("\" onmouseover=\"x", null)]
    [InlineData("fa-truck", null)]
    [InlineData("", null)]
    public async Task GroupIcon_IsOnlyAnIconClassName(string icon, string? expected)
    {
        var service = LayoutService();
        await service.AddGroupAsync("G", icon);

        Assert.Equal(expected, (await service.GetAdminTreeAsync()).Single(n => n.IsCustomGroup).Icon);
    }

    [Fact]
    public async Task GroupLabel_IsTrimmedCutAtSixtyCharacters_AndMayNotBeEmpty()
    {
        var service = LayoutService();

        Assert.False(await service.AddGroupAsync("   ", null));
        Assert.True(await service.AddGroupAsync("  " + new string('x', 80) + "  ", null));

        var group = (await service.GetAdminTreeAsync()).Single(n => n.IsCustomGroup);
        Assert.Equal(60, group.Label.Length);
        Assert.False(await service.UpdateGroupAsync(group.Key, "", null));
        Assert.False(await service.UpdateGroupAsync(NavigationKeys.Home, "Zuhause", null));   // only own groups
        Assert.True(await service.UpdateGroupAsync(group.Key, "Neu", "bi-tag"));
    }

    // ----------------------------------------------------------------
    // inner stubs
    // ----------------------------------------------------------------

    private sealed class StubPermissionService : IPermissionService
    {
        private readonly Func<string, bool> _predicate;

        public StubPermissionService(Func<string, bool> predicate)
        {
            _predicate = predicate;
        }

        public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default)
            => Task.FromResult(_predicate(permissionKey));
    }

    private sealed class NoOpPluginModule : IPluginModule
    {
        private readonly string _moduleId;

        public NoOpPluginModule(string moduleId)
        {
            _moduleId = moduleId;
        }

        public PluginManifest Manifest => new PluginManifest(
            _moduleId,
            _moduleId,
            new Version(1, 0, 0),
            "Test",
            "MIT",
            _moduleId,
            ">=1.0.0",
            Array.Empty<string>(),
            Array.Empty<string>());

        public void RegisterContributions(IPluginContributionSink sink) { }
    }

    private sealed class InMemorySystemConfig : ISystemConfigService
    {
        private readonly Dictionary<(string, string), string> _values = new();

        public Task<string?> GetValueAsync(string section, string name, CancellationToken cancellationToken = default)
            => Task.FromResult(_values.TryGetValue((section, name), out var value) ? value : null);

        public Task UpsertAsync(string section, string name, string value, string description, CancellationToken cancellationToken = default)
        {
            _values[(section, name)] = value;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ClubGear.Models.SystemConfigEntry>> GetAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ClubGear.Models.SystemConfigEntry>> GetBySectionAsync(string section, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpsertManyAsync(IEnumerable<ClubGear.Models.SystemConfigEntry> entries, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteByIdAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
