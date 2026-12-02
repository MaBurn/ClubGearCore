using System.Runtime.Loader;
using System.Security.Claims;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using ClubGear.Services.Core;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginPageServiceTests
{
    // ----------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------

    private static PluginPageService CreateService(PluginRegistry registry, FakeFileStorage? files = null)
        => new PluginPageService(
            registry,
            Plugins.TestContributionActivatorFactory.Create(registry, CreateRuntimeAdapter()),
            CreateRuntimeAdapter(),
            files ?? new FakeFileStorage(),
            NullLogger<PluginPageService>.Instance);

    private static PluginPageUpload Upload(string fieldKey, string fileName = "beleg.pdf")
        => new(fieldKey, fileName, new MemoryStream("%PDF-1.7"u8.ToArray()));

    private static PluginRuntimeAdapter CreateRuntimeAdapter()
        => new PluginRuntimeAdapter(
            new ClaimsBackedPermissionFacade(),
            new NoOpAuditFacade(),
            new NoOpNotificationFacade(),
            new FakeMemberFeatureService(),
            NullLogger<PluginRuntimeAdapter>.Instance);

    private static ClaimsPrincipal BuildUser(params string[] permissions)
    {
        var claims = permissions
            .Select(p => new Claim("permission", p))
            .ToList();
        claims.Add(new Claim(ClaimTypes.Name, "page-service-tester"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private static PluginRegistry BuildRegistry(IPluginModule module)
    {
        var registry = new PluginRegistry();
        registry.RegisterAsync(
            new RegisteredPluginRuntime(
                module.Manifest.ModuleId,
                module.Manifest.DisplayName,
                module.Manifest.PluginVersion,
                $"test:{module.Manifest.ModuleId}",
                Array.Empty<PluginRouteContribution>(),
                Array.Empty<PluginServiceContribution>(),
                Array.Empty<PluginMemberProviderContribution>(),
                Array.Empty<PluginBackgroundJobContribution>(),
                Array.Empty<PluginNavEntry>(),
                Array.Empty<PluginAuditSinkContribution>(),
                Array.Empty<PluginIdentityProviderContribution>(),
                Array.Empty<PluginSelfServiceProfileProviderContribution>()),
            module,
            AssemblyLoadContext.GetLoadContext(module.GetType().Assembly)!).GetAwaiter().GetResult();
        return registry;
    }

    // ----------------------------------------------------------------
    // Tests
    // ----------------------------------------------------------------

    [Fact]
    public async Task GetPageDefinitionAsync_ReturnsNotFound_WhenModuleIdUnknown()
    {
        var registry = new PluginRegistry(); // empty
        var service = CreateService(registry);

        var result = await service.GetPageDefinitionAsync(
            "unknown.module",
            "some.page",
            BuildUser("page.read"));

        Assert.True(result.IsNotFound);
        Assert.False(result.IsSuccess);
        Assert.False(result.IsForbidden);
    }

    [Fact]
    public async Task GetPageDefinitionAsync_ReturnsForbidden_WhenUserLacksListPermission()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId,
            "test.page",
            BuildUser()); // no permissions

        Assert.True(result.IsForbidden);
        Assert.False(result.IsSuccess);
        Assert.False(result.IsNotFound);
    }

    [Fact]
    public async Task GetPageDefinitionAsync_ReturnsSuccess_WhenUserHasListPermission()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId,
            "test.page",
            BuildUser(PagePluginModule.ListPermission));

        Assert.True(result.IsSuccess);
        Assert.False(result.IsForbidden);
        Assert.False(result.IsNotFound);
        Assert.NotNull(result.Value);
        Assert.Equal("test.page", result.Value!.PageKey);
        Assert.Equal("Test Page", result.Value.Title);
    }

    [Fact]
    public async Task GetRowsAsync_ReturnsRows_WhenUserAuthorized()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.GetRowsAsync(
            module.Manifest.ModuleId,
            "test.page",
            BuildUser(PagePluginModule.ListPermission),
            filterValue: null,
            entityKey: null);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal("1", result.Value[0].GetValueOrDefault("Id"));
        Assert.Equal("Alpha", result.Value[0].GetValueOrDefault("Name"));
    }

    [Fact]
    public async Task GetRowsAsync_ReturnsForbidden_WhenUserLacksPermission()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.GetRowsAsync(
            module.Manifest.ModuleId,
            "test.page",
            BuildUser(), // no permissions
            filterValue: null,
            entityKey: null);

        Assert.True(result.IsForbidden);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ExecuteCommandAsync_ReturnsSuccess_WhenUserHasCommandPermission()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId,
            "test.page",
            "create",
            entityKey: null,
            new Dictionary<string, string> { ["Name"] = "New Item" },
            [],
            BuildUser(PagePluginModule.ListPermission, PagePluginModule.ManagePermission));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.True(result.Value!.Success);
        Assert.Equal("created", result.Value.Status);
    }

    [Fact]
    public async Task ExecuteCommandAsync_ReturnsForbidden_WhenUserLacksCommandPermission()
    {
        var module = new PagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId,
            "test.page",
            "create",
            entityKey: null,
            new Dictionary<string, string> { ["Name"] = "New Item" },
            [],
            BuildUser(PagePluginModule.ListPermission)); // has list but NOT manage

        Assert.True(result.IsForbidden);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ExecuteCommandAsync_ReturnsNotFound_AndDoesNotDispatch_WhenCommandUndeclared()
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId,
            "test.page",
            "delete-everything",
            entityKey: null,
            new Dictionary<string, string>(),
            [],
            BuildUser(PagePluginModule.ListPermission, PagePluginModule.ManagePermission));

        Assert.True(result.IsNotFound);
        Assert.False(result.IsSuccess);
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task ExecuteCommandAsync_ReturnsForbidden_AndDoesNotDispatch_WhenUserLacksListPermission()
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId,
            "test.page",
            "create",
            entityKey: null,
            new Dictionary<string, string> { ["Name"] = "New Item" },
            [],
            BuildUser(PagePluginModule.ManagePermission)); // command permission, but NOT list

        Assert.True(result.IsForbidden);
        Assert.False(result.IsSuccess);
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task ExecuteCommandAsync_Dispatches_WhenCommandDeclaredAndPermitted()
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId,
            "test.page",
            "CREATE", // keys match case-insensitively, as before
            entityKey: null,
            new Dictionary<string, string> { ["Name"] = "New Item" },
            [],
            BuildUser(PagePluginModule.ListPermission, PagePluginModule.ManagePermission));

        Assert.True(result.IsSuccess);
        Assert.Equal("created", result.Value!.Status);
        Assert.Equal(1, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task GetPageDefinitionAsync_RoutesByPageKey_WhenModuleRegistersMultiplePages()
    {
        var module = new MultiPagePluginModule();
        var registry = BuildRegistry(module);
        var service = CreateService(registry);

        var bookings = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "multi.bookings", BuildUser(MultiPagePluginModule.ListPermission));
        var reports = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "multi.reports", BuildUser(MultiPagePluginModule.ListPermission));

        Assert.True(bookings.IsSuccess);
        Assert.Equal("multi.bookings", bookings.Value!.PageKey);
        Assert.Equal("Bookings", bookings.Value.Title);

        Assert.True(reports.IsSuccess);
        Assert.Equal("multi.reports", reports.Value!.PageKey);
        Assert.Equal("Reports", reports.Value.Title);
    }

    // ----------------------------------------------------------------
    // CORE-02: uploads through a page command
    // ----------------------------------------------------------------

    // ----------------------------------------------------------------
    // CORE-39: commands follow permissions; AvailableCommands "" rule
    // ----------------------------------------------------------------

    [Fact]
    public async Task GetPageDefinitionAsync_HidesHeroAndRowCommands_TheUserMayNotRun()
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));

        var result = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page", BuildUser(RowKeysPluginModule.ListPermission));

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "view" }, result.Value!.Commands.Select(c => c.Key));
    }

    [Fact]
    public async Task GetPageDefinitionAsync_ShowsEveryCommand_WhenTheUserHoldsTheirPermissions()
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));

        var result = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page",
            BuildUser(RowKeysPluginModule.ListPermission, RowKeysPluginModule.ManagePermission));

        Assert.Equal(new[] { "create", "edit", "view" }, result.Value!.Commands.Select(c => c.Key));
    }

    [Theory]
    [InlineData("create", null)]
    [InlineData("edit", "7")]
    public async Task ExecuteCommandAsync_StillForbidsAHiddenCommand(string commandKey, string? entityKey)
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "rowkeys.page", commandKey, entityKey,
            new Dictionary<string, string>(), [], BuildUser(RowKeysPluginModule.ListPermission));

        Assert.True(result.IsForbidden);
    }

    [Theory]
    [InlineData(">=1.19.0", false)]
    [InlineData(">=1.13.0", false)]
    [InlineData(">=1.20.0", true)]
    public async Task EmptyAvailableCommands_MeansNone_OnlyForPluginsDeclaring_1_20_0(string requiredCoreVersion, bool meansNone)
    {
        var module = new RowKeysPluginModule(requiredCoreVersion);
        var service = CreateService(BuildRegistry(module));
        var user = BuildUser(RowKeysPluginModule.ListPermission);

        var page = await service.GetRowsPageAsync(module.Manifest.ModuleId, "rowkeys.page", user, new PluginPageQuery());
        var detail = await service.GetRowsAsync(module.Manifest.ModuleId, "rowkeys.page", user, null, "7");

        foreach (var rows in new[] { page.Value!.Rows, detail.Value! })
        {
            var parsed = PluginPageRenderRules.ParseAvailableCommands(rows[0]);
            if (meansNone)
            {
                Assert.NotNull(parsed);
                Assert.Empty(parsed);
            }
            else
            {
                Assert.Null(parsed);
            }

            // A non-empty list is never touched.
            Assert.Equal(new[] { "view" }, PluginPageRenderRules.ParseAvailableCommands(rows[1])!);
        }
    }

    [Fact]
    public async Task GetPageDefinitionAsync_HidesGroupCommands_TheUserMayNotRun_AndKeepsTheGroupLayout()
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));

        var reader = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page", BuildUser(RowKeysPluginModule.ListPermission));
        var manager = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page",
            BuildUser(RowKeysPluginModule.ListPermission, RowKeysPluginModule.ManagePermission));

        // The view only lists group commands present in the filtered definition.
        Assert.Equal(["edit"], reader.Value!.GroupLayout!.GroupCommandKeys);
        Assert.DoesNotContain(reader.Value.Commands, c => c.Key == "edit");
        Assert.Contains(manager.Value!.Commands, c => c.Key == "edit");
    }

    [Fact]
    public async Task InlineCreateRow_IsAbsent_WithoutTheCommandPermission()
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));
        var header = new Dictionary<string, string?> { ["Id"] = "g", [PluginPageRowKeys.GroupKey] = "g" };

        var reader = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page", BuildUser(RowKeysPluginModule.ListPermission));
        var manager = await service.GetPageDefinitionAsync(
            module.Manifest.ModuleId, "rowkeys.page",
            BuildUser(RowKeysPluginModule.ListPermission, RowKeysPluginModule.ManagePermission));

        // Neither an inline row nor a fallback button without the permission; the server still forbids it.
        Assert.Equal("create", reader.Value!.GroupLayout!.InlineCreateCommandKey);
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(reader.Value, null, header));
        var inline = PluginPageRenderRules.ResolveInlineCreate(manager.Value!, null, header);
        Assert.NotNull(inline);
        Assert.Equal(PluginPageInlineCreateMode.Inline, inline.Mode);
        var forbidden = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "rowkeys.page", "create", null,
            new Dictionary<string, string>(), [], BuildUser(RowKeysPluginModule.ListPermission));
        Assert.True(forbidden.IsForbidden);
    }

    [Fact]
    public void Clamp_UnpagesGroupLayoutPages_EvenWhenAPageSizeIsAsked()
    {
        var definition = new PluginPageDefinition("p", "P", "Id", [new PluginPageColumn("Id", "ID")], [], null, null)
        {
            DefaultPageSize = 25,
            GroupLayout = new PluginPageGroupLayout()
        };

        Assert.Null(PluginPageService.Clamp(new PluginPageQuery(), definition).PageSize);
        Assert.Null(PluginPageService.Clamp(new PluginPageQuery { PageSize = 10, Page = 3 }, definition).PageSize);
        Assert.Equal(10, PluginPageService.Clamp(new PluginPageQuery { PageSize = 10 }, definition with { GroupLayout = null }).PageSize);
    }

    [Fact]
    public void Clamp_SetsSortAsDate_OnlyForADeclaredDateColumn()
    {
        var definition = new PluginPageDefinition("p", "P", "Id",
            [
                new PluginPageColumn("Id", "ID") { Sortable = true },
                new PluginPageColumn("Due", "Fällig") { Sortable = true, IsDateColumn = true },
                new PluginPageColumn("Hidden", "Verborgen") { IsDateColumn = true }
            ], [], null, null);

        Assert.True(PluginPageService.Clamp(new PluginPageQuery { SortKey = "due" }, definition).SortAsDate);
        Assert.False(PluginPageService.Clamp(new PluginPageQuery { SortKey = "Id" }, definition).SortAsDate);
        Assert.False(PluginPageService.Clamp(new PluginPageQuery(), definition).SortAsDate);
        // A caller cannot force date sorting: an unsortable or text column clears the flag.
        var forced = PluginPageService.Clamp(new PluginPageQuery { SortKey = "Hidden", SortAsDate = true }, definition);
        Assert.Null(forced.SortKey);
        Assert.False(forced.SortAsDate);
        Assert.False(PluginPageService.Clamp(new PluginPageQuery { SortKey = "Id", SortAsDate = true }, definition).SortAsDate);
    }

    [Fact]
    public void Clamp_SetsSortAsNumber_OnlyForASortableAmountColumn_AndDateWins()
    {
        var definition = new PluginPageDefinition("p", "P", "Id",
            [
                new PluginPageColumn("Id", "ID") { Sortable = true },
                new PluginPageColumn("Betrag", "Betrag (€)") { Sortable = true, IsSignedAmountColumn = true },
                new PluginPageColumn("Hidden", "Verborgen") { IsSignedAmountColumn = true },
                new PluginPageColumn("Both", "Beides") { Sortable = true, IsSignedAmountColumn = true, IsDateColumn = true }
            ], [], null, null);

        Assert.True(PluginPageService.Clamp(new PluginPageQuery { SortKey = "betrag" }, definition).SortAsNumber);
        Assert.False(PluginPageService.Clamp(new PluginPageQuery { SortKey = "Id" }, definition).SortAsNumber);
        // A caller cannot force numeric sorting.
        Assert.False(PluginPageService.Clamp(new PluginPageQuery { SortKey = "Hidden", SortAsNumber = true }, definition).SortAsNumber);
        Assert.False(PluginPageService.Clamp(new PluginPageQuery { SortKey = "Id", SortAsNumber = true }, definition).SortAsNumber);

        var both = PluginPageService.Clamp(new PluginPageQuery { SortKey = "Both" }, definition);
        Assert.True(both.SortAsDate);
        Assert.False(both.SortAsNumber);
    }

    [Fact]
    public async Task GetRowsPageAsync_GroupLayoutPage_ReturnsEveryRow()
    {
        var module = new RowKeysPluginModule(">=1.20.0");
        var service = CreateService(BuildRegistry(module));

        var page = await service.GetRowsPageAsync(
            module.Manifest.ModuleId, "rowkeys.page", BuildUser(RowKeysPluginModule.ListPermission),
            new PluginPageQuery { PageSize = 1 });

        Assert.Equal(2, page.Value!.Rows.Count);
    }

    private static readonly string[] Manage = [PagePluginModule.ListPermission, PagePluginModule.ManagePermission];

    // ----------------------------------------------------------------
    // CORE-56: member picker search, bound to a Member field of a declared command
    // ----------------------------------------------------------------

    [Theory]
    [InlineData("delete-everything", "Mitglied")] // undeclared command
    [InlineData("assign", "Unbekannt")]           // undeclared field
    [InlineData("create", "Name")]                // declared, but a Text field
    public async Task SearchMembersAsync_IsNotFound_UnlessTheFieldIsAMemberFieldOfADeclaredCommand(string commandKey, string fieldKey)
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        FakeMemberFeatureService.LastPickerSearch = null;

        var result = await service.SearchMembersAsync(
            module.Manifest.ModuleId, "test.page", commandKey, fieldKey, "Lovelace", BuildUser(Manage));

        Assert.True(result.IsNotFound);
        Assert.Null(FakeMemberFeatureService.LastPickerSearch);
    }

    [Theory]
    [InlineData(PagePluginModule.ManagePermission)] // command permission, but not the page's list permission
    [InlineData(PagePluginModule.ListPermission)]   // list permission, but not the command's
    public async Task SearchMembersAsync_IsForbidden_WithoutTheListAndTheCommandPermission(string permission)
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        FakeMemberFeatureService.LastPickerSearch = null;

        var result = await service.SearchMembersAsync(
            module.Manifest.ModuleId, "test.page", "assign", "Mitglied", "Lovelace", BuildUser(permission));

        Assert.True(result.IsForbidden);
        Assert.Null(FakeMemberFeatureService.LastPickerSearch);
    }

    [Fact]
    public async Task SearchMembersAsync_ReturnsIdAndDisplayName_WhenTheUserMayRunTheCommand()
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));

        var result = await service.SearchMembersAsync(
            module.Manifest.ModuleId, "test.page", "ASSIGN", "mitglied", "Lovelace", BuildUser(Manage));

        Assert.True(result.IsSuccess);
        Assert.Equal([new PluginMemberOption(4, "Ada Lovelace")], result.Value);
        Assert.Equal(("Lovelace", 10), FakeMemberFeatureService.LastPickerSearch);
    }

    [Fact]
    public async Task SearchMembersAsync_IsNotFound_ForAnUnknownModule()
    {
        var service = CreateService(BuildRegistry(new PagePluginModule()));

        var result = await service.SearchMembersAsync(
            "plugin.unknown", "test.page", "assign", "Mitglied", "Lovelace", BuildUser(Manage));

        Assert.True(result.IsNotFound);
    }

    [Fact]
    public async Task Upload_StoresFiles_AndPassesTheirReferences_AsTheFieldArgument()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string> { ["Note"] = "hallo" },
            [Upload("beleg", "a.pdf"), Upload("Beleg", "b.pdf")],
            BuildUser(Manage));

        Assert.True(result.Value!.Success);
        Assert.Equal(2, files.Stored.Count);
        var passed = PluginFileReference.ParseArgument(TestPageProvider.LastArguments!["Beleg"]);
        Assert.Equal(files.Stored.Keys.Order(), passed.Select(f => f.Reference).Order());
        Assert.Equal("hallo", TestPageProvider.LastArguments["Note"]);
    }

    [Fact]
    public async Task Upload_UnderUndeclaredKey_IsRejected_AndNothingIsStoredOrDispatched()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string>(),
            [Upload("Beleg"), Upload("Note")],
            BuildUser(Manage));

        Assert.False(result.Value!.Success);
        Assert.Equal("validation", result.Value.Status);
        Assert.Contains(result.Value.FieldErrors!, e => e.FieldKey == "Note");
        Assert.Empty(files.StoreCalls);
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task Upload_MissingRequiredFileField_IsAFieldError()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string>(), [], BuildUser(Manage));

        Assert.False(result.Value!.Success);
        Assert.Contains(result.Value.FieldErrors!, e => e.FieldKey == "Beleg" && e.Code == "required");
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task Upload_MoreFilesThanTheFieldAllows_IsAFieldError_AndNothingIsStored()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string>(),
            [Upload("Beleg"), Upload("Beleg"), Upload("Beleg")], // MaxFiles = 2
            BuildUser(Manage));

        Assert.Contains(result.Value!.FieldErrors!, e => e.FieldKey == "Beleg" && e.Code == "file-count");
        Assert.Empty(files.StoreCalls);
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task Upload_HostCountCap_Applies_EvenWhenTheFieldAllowsMore()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "gallery", null,
            new Dictionary<string, string>(),
            Enumerable.Range(0, FileStorageLimits.MaxFilesPerField + 1).Select(_ => Upload("Fotos")).ToList(), // MaxFiles = 50
            BuildUser(Manage));

        Assert.Contains(result.Value!.FieldErrors!, e => e.FieldKey == "Fotos" && e.Code == "file-count");
        Assert.Empty(files.StoreCalls);
    }

    [Fact]
    public async Task ClientValue_ForAFileKey_IsDiscarded()
    {
        var module = new PagePluginModule();
        var service = CreateService(BuildRegistry(module));
        TestPageProvider.ResetExecuteCalls();

        var forged = PluginFileReference.ToArgument([new("0123456789abcdef0123456789abcdef", "x.pdf", "application/pdf", 1)]);
        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "gallery", null,
            new Dictionary<string, string> { ["fotos"] = forged }, // gallery: Fotos is optional
            [],
            BuildUser(Manage));

        Assert.True(result.Value!.Success);
        Assert.Equal(1, TestPageProvider.ExecuteCalls);
        Assert.DoesNotContain(TestPageProvider.LastArguments!.Keys, k => string.Equals(k, "Fotos", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Upload_RejectedFile_RemovesFilesAlreadyStored_AndDoesNotDispatch()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);
        TestPageProvider.ResetExecuteCalls();

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string>(),
            [Upload("Beleg", "ok.pdf"), Upload("Beleg", "evil.exe")],
            BuildUser(Manage));

        Assert.Contains(result.Value!.FieldErrors!, e => e.FieldKey == "Beleg" && e.Code == "file-rejected");
        Assert.Equal(2, files.StoreCalls.Count);
        Assert.Empty(files.Stored);
        Assert.Equal(0, TestPageProvider.ExecuteCalls);
    }

    [Fact]
    public async Task Upload_FailedCommand_RemovesStoredFiles()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);

        var result = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach-fail", null,
            new Dictionary<string, string>(), [Upload("Beleg")], BuildUser(Manage));

        Assert.False(result.Value!.Success);
        Assert.Single(files.StoreCalls);
        Assert.Empty(files.Stored);
        Assert.Single(files.Deleted);
    }

    [Fact]
    public async Task Upload_ThrowingCommand_RemovesStoredFiles()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach-throw", null,
            new Dictionary<string, string>(), [Upload("Beleg")], BuildUser(Manage)));

        Assert.Single(files.StoreCalls);
        Assert.Empty(files.Stored);
    }

    [Fact]
    public async Task Upload_NothingIsStored_ForAnUnknownCommand_OrWithoutListPermission()
    {
        var module = new PagePluginModule();
        var files = new FakeFileStorage();
        var service = CreateService(BuildRegistry(module), files);

        var unknown = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "no-such-command", null,
            new Dictionary<string, string>(), [Upload("Beleg")], BuildUser(Manage));
        var noList = await service.ExecuteCommandAsync(
            module.Manifest.ModuleId, "test.page", "attach", null,
            new Dictionary<string, string>(), [Upload("Beleg")], BuildUser(PagePluginModule.ManagePermission));

        Assert.True(unknown.IsNotFound);
        Assert.True(noList.IsForbidden);
        Assert.Empty(files.StoreCalls);
    }

    // ----------------------------------------------------------------
    // File delivery (CORE-02): the owning provider decides, everything else denies
    // ----------------------------------------------------------------

    private static FakeFileStorage FilesWith(params string[] references)
    {
        var files = new FakeFileStorage();
        foreach (var reference in references)
        {
            files.Rows[reference] = new StoredFile
            {
                Reference = reference,
                OwnerModuleId = "plugin.page.test",
                PageKey = "test.page",
                FileName = "foto.jpg",
                ContentType = "image/jpeg",
                SizeBytes = 5,
                Backend = "local",
            };
        }

        return files;
    }

    [Fact]
    public async Task OpenFileAsync_Serves_WhenTheProviderAllows()
    {
        var service = CreateService(BuildRegistry(new PagePluginModule()), FilesWith("allow"));

        var result = await service.OpenFileAsync("allow", BuildUser(PagePluginModule.ListPermission));

        Assert.True(result.IsSuccess);
        Assert.Equal("foto.jpg", result.Value!.FileName);
        Assert.Equal("image/jpeg", result.Value.ContentType);
        Assert.Equal("bytes"u8.ToArray(), ((MemoryStream)result.Value.Content).ToArray());
    }

    [Theory]
    [InlineData("deny")]
    [InlineData("throw")]
    [InlineData("hang")]
    [InlineData("hang-ignoring-token")]
    public async Task OpenFileAsync_DeniesAsNotFound_WhenTheProviderRefusesFailsOrTimesOut(string reference)
    {
        var registry = BuildRegistry(new PagePluginModule());
        var service = new PluginPageService(
            registry,
            Plugins.TestContributionActivatorFactory.Create(registry, CreateRuntimeAdapter()),
            CreateRuntimeAdapter(),
            FilesWith(reference),
            NullLogger<PluginPageService>.Instance)
        {
            FileReadCheckTimeout = TimeSpan.FromMilliseconds(100)
        };

        var result = await service.OpenFileAsync(reference, BuildUser(PagePluginModule.ListPermission));

        Assert.True(result.IsNotFound);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task OpenFileAsync_DeniesAsNotFound_WhenTheActingMemberIsNotAllowed()
    {
        var service = CreateService(BuildRegistry(new PagePluginModule()), FilesWith("allow"));

        var result = await service.OpenFileAsync("allow", BuildUser());

        Assert.True(result.IsNotFound);
    }

    [Fact]
    public async Task OpenFileAsync_DeniesAsNotFound_WhenTheOwningPluginIsInactive()
    {
        var service = CreateService(new PluginRegistry(), FilesWith("allow"));

        var result = await service.OpenFileAsync("allow", BuildUser(PagePluginModule.ListPermission));

        Assert.True(result.IsNotFound);
    }

    [Fact]
    public async Task OpenFileAsync_ReturnsNotFound_ForAnUnknownReference()
    {
        var service = CreateService(BuildRegistry(new PagePluginModule()), FilesWith("allow"));

        var result = await service.OpenFileAsync("0123456789abcdef0123456789abcdef", BuildUser(PagePluginModule.ListPermission));

        Assert.True(result.IsNotFound);
    }

    [Fact]
    public async Task OpenFileAsync_ReturnsAnError_WhenTheRecordedBackendIsUnavailable()
    {
        var files = FilesWith("allow");
        files.BackendMissing = true;
        var service = CreateService(BuildRegistry(new PagePluginModule()), files);

        var result = await service.OpenFileAsync("allow", BuildUser(PagePluginModule.ListPermission));

        Assert.False(result.IsSuccess);
        Assert.False(result.IsNotFound);
        Assert.NotNull(result.ErrorMessage);
    }

    // ----------------------------------------------------------------
    // Inner stubs
    // ----------------------------------------------------------------

    /// <summary>Stores nothing on disk; rejects ".exe" like the host allowlist would.</summary>
    private sealed class FakeFileStorage : IFileStorageService
    {
        public List<string> StoreCalls { get; } = [];
        public Dictionary<string, PluginFileReference> Stored { get; } = [];
        public List<string> Deleted { get; } = [];

        public Task<FileStoreResult> StoreAsync(
            string ownerModuleId, string pageKey, string clientFileName, Stream content,
            FileStoreRules? rules = null, string? uploaderUserId = null, CancellationToken cancellationToken = default)
        {
            StoreCalls.Add(clientFileName);
            if (clientFileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(FileStoreResult.Rejected("Dieser Dateityp ist nicht erlaubt."));
            }

            var file = new PluginFileReference(Guid.NewGuid().ToString("N"), clientFileName, "application/pdf", content.Length);
            Stored[file.Reference] = file;
            return Task.FromResult(new FileStoreResult(file, null));
        }

        public Dictionary<string, StoredFile> Rows { get; } = [];

        public bool BackendMissing { get; set; }

        public Task<StoredFile?> FindAsync(string reference, CancellationToken cancellationToken = default)
            => Task.FromResult(Rows.GetValueOrDefault(reference));

        public Task<FileBulkDeleteResult> DeleteAllForModuleAsync(string ownerModuleId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, PluginFileReference>> GetDisplayInfoAsync(
            string ownerModuleId, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(StoredFile file, CancellationToken cancellationToken = default)
            => BackendMissing
                ? throw new FileStorageBackendUnavailableException(file.Backend)
                : Task.FromResult<Stream?>(new MemoryStream("bytes"u8.ToArray()));

        public Task<bool> DeleteAsync(string ownerModuleId, string reference, string? actor, CancellationToken cancellationToken = default)
        {
            Deleted.Add(reference);
            return Task.FromResult(Stored.Remove(reference));
        }
    }

    private sealed class PagePluginModule : IPluginModule
    {
        public const string ListPermission = "test.page.read";
        public const string ManagePermission = "test.page.manage";

        public PagePluginModule()
        {
            Manifest = new PluginManifest(
                "plugin.page.test",
                "Page Test Plugin",
                new Version(1, 0, 0),
                "Plugin Tests",
                "Proprietary",
                typeof(PagePluginModule).FullName!,
                ">=1.0.0",
                [ListPermission, ManagePermission],
                ["page.generic"]);
        }

        public PluginManifest Manifest { get; }

        public void RegisterContributions(IPluginContributionSink sink)
        {
            sink.AddPageProvider(new PluginPageProviderContribution(typeof(TestPageProvider).FullName!, 0));
        }
    }

    private sealed class TestPageProvider : IPluginPageProvider
    {
        // CORE-18. Contributions are host-constructed as T(IPluginHostContext).
        public TestPageProvider(IPluginHostContext hostContext)
        {
            HostContext = hostContext;
        }

        public IPluginHostContext HostContext { get; }

        // Tests in one class run sequentially, so a static counter is safe here.
        private static int _executeCalls;

        public static int ExecuteCalls => Volatile.Read(ref _executeCalls);

        public static void ResetExecuteCalls()
        {
            Interlocked.Exchange(ref _executeCalls, 0);
            LastArguments = null;
        }

        public static IReadOnlyDictionary<string, string>? LastArguments { get; private set; }

        private static readonly IReadOnlyList<PluginPageColumn> Columns =
        [
            new PluginPageColumn("Id", "ID"),
            new PluginPageColumn("Name", "Name")
        ];

        private static readonly IReadOnlyList<PluginPageCommand> Commands =
        [
            new PluginPageCommand("create", "Erstellen", "bi-plus", PagePluginModule.ManagePermission,
                [new PluginFieldSchema("Name", "Name", Required: true)], false),
            new PluginPageCommand("attach", "Anhaengen", null, PagePluginModule.ManagePermission,
                [
                    new PluginFieldSchema("Note", "Notiz"),
                    new PluginFieldSchema("Beleg", "Beleg", PluginSchemaFieldType.File, Required: true)
                    {
                        File = new PluginFileFieldOptions { MaxFiles = 2 }
                    },
                ], false),
            new PluginPageCommand("attach-fail", "Anhaengen", null, PagePluginModule.ManagePermission,
                [new PluginFieldSchema("Beleg", "Beleg", PluginSchemaFieldType.File)], false),
            new PluginPageCommand("attach-throw", "Anhaengen", null, PagePluginModule.ManagePermission,
                [new PluginFieldSchema("Beleg", "Beleg", PluginSchemaFieldType.File)], false),
            new PluginPageCommand("gallery", "Galerie", null, PagePluginModule.ManagePermission,
                [new PluginFieldSchema("Fotos", "Fotos", PluginSchemaFieldType.File) { File = new PluginFileFieldOptions { MaxFiles = 50 } }], false),
            new PluginPageCommand("assign", "Zuweisen", null, PagePluginModule.ManagePermission,
                [new PluginFieldSchema("Mitglied", "Mitglied", PluginSchemaFieldType.Member, Required: true)], false),
        ];

        public Task<PluginPageDefinition> GetPageDefinitionAsync(
            IPluginHostContext context,
            CancellationToken ct = default)
        {
            var def = new PluginPageDefinition(
                "test.page",
                "Test Page",
                "Id",
                Columns,
                Commands,
                PagePluginModule.ListPermission,
                "Filter...");
            return Task.FromResult(def);
        }

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context,
            string? filterValue,
            string? entityKey,
            CancellationToken ct = default)
        {
            IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
            [
                new Dictionary<string, string?> { ["Id"] = "1", ["Name"] = "Alpha" },
                new Dictionary<string, string?> { ["Id"] = "2", ["Name"] = "Beta" },
            ];
            return Task.FromResult(rows);
        }

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context,
            string commandKey,
            string? entityKey,
            IReadOnlyDictionary<string, string> arguments,
            CancellationToken ct = default)
        {
            Interlocked.Increment(ref _executeCalls);
            LastArguments = arguments;
            if (string.Equals(commandKey, "attach-throw", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("plugin bug");
            }

            if (commandKey.ToLowerInvariant() is "create" or "attach" or "gallery")
            {
                return Task.FromResult(new PluginCommandResult(true, "created", "Item erstellt."));
            }

            return Task.FromResult(new PluginCommandResult(false, "unknown-command", "Unbekannter Befehl."));
        }

        /// <summary>The reference names the plugin's answer; "allow" still needs the member's list permission.</summary>
        public async Task<bool> CanReadFileAsync(IPluginHostContext context, string reference, CancellationToken ct = default)
        {
            switch (reference)
            {
                case "throw":
                    throw new InvalidOperationException("plugin bug");
                case "hang":
                    await Task.Delay(Timeout.Infinite, ct);
                    return true;
                case "hang-ignoring-token":
                    await Task.Delay(TimeSpan.FromSeconds(30), CancellationToken.None);
                    return true;
                case "allow":
                    return await context.Permissions.HasPermissionAsync(PagePluginModule.ListPermission, ct);
                default:
                    return false;
            }
        }
    }

    private sealed class RowKeysPluginModule : IPluginModule
    {
        public const string ListPermission = "test.rowkeys.read";
        public const string ManagePermission = "test.rowkeys.manage";

        public RowKeysPluginModule(string requiredCoreVersion)
        {
            Manifest = new PluginManifest(
                "plugin.rowkeys.test",
                "Row Keys Test Plugin",
                new Version(1, 0, 0),
                "Plugin Tests",
                "Proprietary",
                typeof(RowKeysPluginModule).FullName!,
                requiredCoreVersion,
                [ListPermission, ManagePermission],
                ["page.generic"]);
        }

        public PluginManifest Manifest { get; }

        public void RegisterContributions(IPluginContributionSink sink)
            => sink.AddPageProvider(new PluginPageProviderContribution(typeof(RowKeysPageProvider).FullName!));
    }

    private sealed class RowKeysPageProvider : IPluginPageProvider
    {
        public RowKeysPageProvider(IPluginHostContext hostContext) { }

        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => Task.FromResult(new PluginPageDefinition(
                "rowkeys.page", "Row Keys", "Id", [new PluginPageColumn("Id", "ID")],
                [
                    new PluginPageCommand("create", "Anlegen", null, RowKeysPluginModule.ManagePermission, null, false),
                    new PluginPageCommand("edit", "Bearbeiten", null, RowKeysPluginModule.ManagePermission, null, true),
                    new PluginPageCommand("view", "Ansehen", null, null, null, true),
                ],
                RowKeysPluginModule.ListPermission,
                null)
            {
                // "edit" is a group command: it lives in the group dropdown, filtered like any command.
                // "create" is the inline create command: the inline row follows the same filter.
                GroupLayout = new PluginPageGroupLayout { GroupCommandKeys = ["edit"], InlineCreateCommandKey = "create" },
                DefaultPageSize = 25
            });

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>(
            [
                new Dictionary<string, string?> { ["Id"] = "7", [PluginPageRowKeys.AvailableCommands] = "" },
                new Dictionary<string, string?> { ["Id"] = "8", [PluginPageRowKeys.AvailableCommands] = "view" },
            ]);

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => Task.FromResult(new PluginCommandResult(true, "ok", "OK"));
    }

    private sealed class MultiPagePluginModule : IPluginModule
    {
        public const string ListPermission = "test.multipage.read";

        public MultiPagePluginModule()
        {
            Manifest = new PluginManifest(
                "plugin.multipage.test",
                "Multi Page Test Plugin",
                new Version(1, 0, 0),
                "Plugin Tests",
                "Proprietary",
                typeof(MultiPagePluginModule).FullName!,
                ">=1.0.0",
                [ListPermission],
                ["page.generic"]);
        }

        public PluginManifest Manifest { get; }

        public void RegisterContributions(IPluginContributionSink sink)
        {
            sink.AddPageProvider(new PluginPageProviderContribution(typeof(BookingsPageProvider).FullName!)
            {
                PageKey = "multi.bookings"
            });
            sink.AddPageProvider(new PluginPageProviderContribution(typeof(ReportsPageProvider).FullName!)
            {
                PageKey = "multi.reports"
            });
        }
    }

    private sealed class BookingsPageProvider : IPluginPageProvider
    {
        public BookingsPageProvider(IPluginHostContext hostContext) { }

        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => Task.FromResult(new PluginPageDefinition(
                "multi.bookings", "Bookings", "Id", [], [], MultiPagePluginModule.ListPermission, null));

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>([]);

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => Task.FromResult(new PluginCommandResult(false, "unknown-command", "Unbekannter Befehl."));
    }

    private sealed class ReportsPageProvider : IPluginPageProvider
    {
        public ReportsPageProvider(IPluginHostContext hostContext) { }

        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => Task.FromResult(new PluginPageDefinition(
                "multi.reports", "Reports", "Id", [], [], MultiPagePluginModule.ListPermission, null));

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>([]);

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => Task.FromResult(new PluginCommandResult(false, "unknown-command", "Unbekannter Befehl."));
    }

    private sealed class ClaimsBackedPermissionFacade : IExtensionPermissionFacade
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal user,
            string permissionKey,
            IReadOnlyCollection<string> declaredPermissions,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                declaredPermissions.Contains(permissionKey, StringComparer.OrdinalIgnoreCase)
                && user.Claims.Any(c =>
                    c.Type == "permission"
                    && string.Equals(c.Value, permissionKey, StringComparison.OrdinalIgnoreCase)));
    }

    private sealed class NoOpAuditFacade : IExtensionAuditFacade
    {
        public Task LogAsync(AuditLogRecord record, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task LogChangeAsync(
            string action,
            object? before,
            object? after,
            string? actor = null,
            string? source = null,
            string? targetType = null,
            string? targetId = null,
            object? metadata = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoOpNotificationFacade : IExtensionNotificationFacade
    {
        public Task<NotificationResult> NotifyAsync(
            NotificationMessage message,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new NotificationResult(true, message.Channel, message.Recipient));
    }

    private sealed class FakeMemberFeatureService : IMemberFeatureService
    {
        /// <summary>CORE-56. The picker query the page service passed on, if any.</summary>
        public static (string? Query, int Limit)? LastPickerSearch { get; set; }

        public Task<IReadOnlyList<MemberReferenceOption>> SearchForPickerAsync(string? query, int limit = 10, CancellationToken cancellationToken = default)
        {
            LastPickerSearch = (query, limit);
            return Task.FromResult<IReadOnlyList<MemberReferenceOption>>([new MemberReferenceOption(4, "Ada Lovelace")]);
        }

        public Task<IReadOnlyList<Member>> GetListAsync(string? search = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(Array.Empty<Member>());

        public Task<IReadOnlyList<Member>> GetInactiveAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(Array.Empty<Member>());

        public Task<Member?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Member?>(null);

        public Task CreateAsync(Member member, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> UpdateAsync(Member member, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> VerifyAsync(int id, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> DeleteAsync(int id, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<int> BulkDeleteAsync(IReadOnlyCollection<int> ids, string? actor, bool hasManagePermission, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MembersImportResult> ImportCsvAsync(Stream csvStream, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
