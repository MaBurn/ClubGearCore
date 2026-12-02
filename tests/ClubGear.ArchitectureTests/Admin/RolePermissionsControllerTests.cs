using ClubGear.Controllers.Admin;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Models.Admin;
using ClubGear.Models.Feedback;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using ClubGear.Services.Plugins.Status;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests.Admin;

public sealed class RolePermissionsControllerTests
{
    // ── 4.4a — Correct number of roles in view model ──────────────────────────

    [Fact]
    public async Task Index_ReturnsCorrectNumberOfRoles()
    {
        await using var fixture = await CreateFixtureAsync();

        // Seed two roles
        fixture.DbContext.Roles.AddRange(
            new IdentityRole("Admin") { NormalizedName = "ADMIN" },
            new IdentityRole("Member") { NormalizedName = "MEMBER" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Index();

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<RolePermissionsViewModel>(viewResult.Model);
        Assert.Equal(2, model.Roles.Count);
        Assert.Contains(model.Roles, r => r.RoleName == "Admin");
        Assert.Contains(model.Roles, r => r.RoleName == "Member");
    }

    // ── 4.4b — GrantedKeys correctly populated per role ───────────────────────

    [Fact]
    public async Task Index_PopulatesGrantedKeys_PerRole()
    {
        await using var fixture = await CreateFixtureAsync();

        // Seed roles
        fixture.DbContext.Roles.AddRange(
            new IdentityRole("Admin") { NormalizedName = "ADMIN" },
            new IdentityRole("Member") { NormalizedName = "MEMBER" });

        // Seed permissions
        fixture.DbContext.Permissions.AddRange(
            new AppPermission { Key = "admin.access", Description = "Admin access", Category = "Administration" },
            new AppPermission { Key = "members.read", Description = "Read members", Category = "Members" });

        // Admin role has both permissions; Member role has only members.read
        fixture.DbContext.RolePermissions.AddRange(
            new AppRolePermission { RoleName = "Admin", PermissionKey = "admin.access" },
            new AppRolePermission { RoleName = "Admin", PermissionKey = "members.read" },
            new AppRolePermission { RoleName = "Member", PermissionKey = "members.read" });

        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Index();

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<RolePermissionsViewModel>(viewResult.Model);

        var adminRow = Assert.Single(model.Roles, r => r.RoleName == "Admin");
        Assert.Contains("admin.access", adminRow.GrantedKeys);
        Assert.Contains("members.read", adminRow.GrantedKeys);

        var memberRow = Assert.Single(model.Roles, r => r.RoleName == "Member");
        Assert.DoesNotContain("admin.access", memberRow.GrantedKeys);
        Assert.Contains("members.read", memberRow.GrantedKeys);
    }

    // ── 4.4c — Permissions grouped by category ────────────────────────────────

    [Fact]
    public async Task Index_GroupsPermissions_ByCategory()
    {
        await using var fixture = await CreateFixtureAsync();

        // No roles needed; just seed permissions in two categories
        fixture.DbContext.Permissions.AddRange(
            new AppPermission { Key = "admin.access", Description = "Admin access", Category = "Administration" },
            new AppPermission { Key = "admin.config", Description = "Admin config", Category = "Administration" },
            new AppPermission { Key = "members.read", Description = "Read members", Category = "Members" });

        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Index();

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<RolePermissionsViewModel>(viewResult.Model);

        Assert.Equal(2, model.Permissions.Count);

        var adminGroup = Assert.Single(model.Permissions, g => g.Category == "Administration");
        Assert.Equal(2, adminGroup.Permissions.Count);

        var memberGroup = Assert.Single(model.Permissions, g => g.Category == "Members");
        Assert.Single(memberGroup.Permissions);
        Assert.Equal("members.read", memberGroup.Permissions[0].Key);
    }

    // ── 4.4d — Roles ordered by name ─────────────────────────────────────────

    [Fact]
    public async Task Index_OrdersRoles_ByName()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.AddRange(
            new IdentityRole("Zebra") { NormalizedName = "ZEBRA" },
            new IdentityRole("Alpha") { NormalizedName = "ALPHA" },
            new IdentityRole("Member") { NormalizedName = "MEMBER" });

        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Index();

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<RolePermissionsViewModel>(viewResult.Model);

        Assert.Equal(3, model.Roles.Count);
        Assert.Equal("Alpha", model.Roles[0].RoleName);
        Assert.Equal("Member", model.Roles[1].RoleName);
        Assert.Equal("Zebra", model.Roles[2].RoleName);
    }

    // ── 5.4 — Grant happy-path ────────────────────────────────────────────────

    [Fact]
    public async Task Grant_HappyPath_AddsRolePermissionRow_AndSetsFeedback()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        fixture.DbContext.Permissions.Add(new AppPermission { Key = "members.read", Description = "Read", Category = "Members" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Grant("Editor", "members.read");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        var row = await fixture.DbContext.RolePermissions
            .FirstOrDefaultAsync(rp => rp.RoleName == "Editor" && rp.PermissionKey == "members.read");
        Assert.NotNull(row);

        Assert.Equal("success", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
        Assert.Contains("members.read", (string)sut.TempData[ActionFeedbackViewModel.TempDataMessageKey]!);
        Assert.Contains("Editor", (string)sut.TempData[ActionFeedbackViewModel.TempDataMessageKey]!);
    }

    // ── 5.4 — Grant: unknown-key guard ───────────────────────────────────────

    [Fact]
    public async Task Grant_UnknownPermissionKey_SetsErrorFeedback_AndRedirects()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Grant("Editor", "nonexistent.key");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        var rowCount = await fixture.DbContext.RolePermissions.CountAsync();
        Assert.Equal(0, rowCount);

        Assert.Equal("error", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
    }

    // ── 5.4 — Grant: duplicate guard ─────────────────────────────────────────

    [Fact]
    public async Task Grant_DuplicateGrant_SetsErrorFeedback_AndDoesNotAddRow()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        fixture.DbContext.Permissions.Add(new AppPermission { Key = "members.read", Description = "Read", Category = "Members" });
        fixture.DbContext.RolePermissions.Add(new AppRolePermission { RoleName = "Editor", PermissionKey = "members.read" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Grant("Editor", "members.read");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        var rowCount = await fixture.DbContext.RolePermissions.CountAsync();
        Assert.Equal(1, rowCount); // still only one row

        Assert.Equal("error", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
    }

    // ── 5.4 — Revoke happy-path ───────────────────────────────────────────────

    [Fact]
    public async Task Revoke_HappyPath_RemovesRolePermissionRow_AndSetsFeedback()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        fixture.DbContext.Permissions.Add(new AppPermission { Key = "members.read", Description = "Read", Category = "Members" });
        fixture.DbContext.RolePermissions.Add(new AppRolePermission { RoleName = "Editor", PermissionKey = "members.read" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Revoke("Editor", "members.read");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        var rowCount = await fixture.DbContext.RolePermissions.CountAsync();
        Assert.Equal(0, rowCount);

        Assert.Equal("warning", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
        Assert.Contains("members.read", (string)sut.TempData[ActionFeedbackViewModel.TempDataMessageKey]!);
        Assert.Contains("Editor", (string)sut.TempData[ActionFeedbackViewModel.TempDataMessageKey]!);
    }

    // ── 5.4 — Revoke: absent row redirects with warning ───────────────────────

    [Fact]
    public async Task Revoke_AbsentRow_SetsWarningFeedback_AndRedirects()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Revoke("Editor", "members.read");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        Assert.Equal("warning", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
    }

    // ── 5.4 — Revoke: admin-wildcard guard ───────────────────────────────────

    [Fact]
    public async Task Revoke_AdminWildcard_SetsErrorFeedback_AndDoesNotRemoveRow()
    {
        await using var fixture = await CreateFixtureAsync();

        fixture.DbContext.Roles.Add(new IdentityRole("ClubGear.Admin") { NormalizedName = "CLUBGEAR.ADMIN" });
        fixture.DbContext.Permissions.Add(new AppPermission { Key = "admin.access", Description = "Admin access", Category = "Administration" });
        fixture.DbContext.RolePermissions.Add(new AppRolePermission { RoleName = "ClubGear.Admin", PermissionKey = "admin.access" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext);
        var result = await sut.Revoke("ClubGear.Admin", "admin.access");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(RolePermissionsController.Index), redirect.ActionName);

        var rowCount = await fixture.DbContext.RolePermissions.CountAsync();
        Assert.Equal(1, rowCount); // row is still there

        Assert.Equal("error", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
    }

    // ── CORE-64 — keys declared by installed plugins ─────────────────────────
    // No Permissions row exists for these keys: the startup seed has not run since the install.

    [Fact]
    public async Task Grant_KeyDeclaredByInstalledPlugin_IsGranted_AndListed()
    {
        await using var fixture = await CreateFixtureAsync();
        var store = new DbPluginStatusStore(fixture.DbContext);
        await store.UpsertAsync(PluginRecord("plugin.tool", isActive: true, "tool.read", "tool.write"));
        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext, new CorePermissionDefinitionProvider(store));
        await sut.Grant("Editor", "tool.write");

        Assert.Equal("success", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
        Assert.True(await fixture.DbContext.RolePermissions
            .AnyAsync(rp => rp.RoleName == "Editor" && rp.PermissionKey == "tool.write"));

        var model = Assert.IsType<RolePermissionsViewModel>(Assert.IsType<ViewResult>(await sut.Index()).Model);
        var listed = model.Permissions.SelectMany(g => g.Permissions).Select(p => p.Key).ToList();
        Assert.Contains("tool.read", listed);
        Assert.Contains("tool.write", listed);
        Assert.Equal(listed.Count, listed.Distinct().Count());
    }

    [Fact]
    public async Task Grant_KeyNotDeclaredByAnyInstalledPlugin_IsRejected()
    {
        await using var fixture = await CreateFixtureAsync();
        var store = new DbPluginStatusStore(fixture.DbContext);
        await store.UpsertAsync(PluginRecord("plugin.tool", isActive: true, "tool.read"));
        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext, new CorePermissionDefinitionProvider(store));
        await sut.Grant("Editor", "tool.admin");
        await sut.Grant("Editor", "TOOL.READ"); // exact declared key only

        Assert.Equal("error", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
        Assert.Equal(0, await fixture.DbContext.RolePermissions.CountAsync());
    }

    [Fact]
    public async Task Grant_KeyOfUninstalledPlugin_IsRejected()
    {
        await using var fixture = await CreateFixtureAsync();
        var store = new DbPluginStatusStore(fixture.DbContext);
        await store.UpsertAsync(PluginRecord("plugin.tool", isActive: false, "tool.read"));
        await store.DeleteAsync("plugin.tool");
        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext, new CorePermissionDefinitionProvider(store));
        await sut.Grant("Editor", "tool.read");

        Assert.Equal("error", sut.TempData[ActionFeedbackViewModel.TempDataKindKey]);
        Assert.Equal(0, await fixture.DbContext.RolePermissions.CountAsync());
    }

    [Fact]
    public async Task Grant_KeyOfDisabledPlugin_IsGranted_AndExistingGrantsSurvive()
    {
        await using var fixture = await CreateFixtureAsync();
        var store = new DbPluginStatusStore(fixture.DbContext);
        await store.UpsertAsync(PluginRecord("plugin.tool", isActive: true, "tool.read", "tool.write"));
        fixture.DbContext.Roles.Add(new IdentityRole("Editor") { NormalizedName = "EDITOR" });
        await fixture.DbContext.SaveChangesAsync();

        using var sut = BuildController(fixture.DbContext, new CorePermissionDefinitionProvider(store));
        await sut.Grant("Editor", "tool.read");

        // Disabling keeps the installed record and only clears IsActive.
        await store.UpsertAsync(PluginRecord("plugin.tool", isActive: false, "tool.read", "tool.write"));
        await sut.Grant("Editor", "tool.write");

        var granted = await fixture.DbContext.RolePermissions
            .Where(rp => rp.RoleName == "Editor")
            .Select(rp => rp.PermissionKey)
            .ToListAsync();
        Assert.Equal(["tool.read", "tool.write"], granted.Order().ToList());
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static PluginStatusRecord PluginRecord(string key, bool isActive, params string[] permissions) => new()
    {
        Key = key,
        DisplayName = "Tool Plugin",
        Version = "1.0.0",
        EntryPoint = "Tool.Plugin",
        RequiredCoreVersion = ">=1.0.0",
        InstallSource = "zip",
        PackageHash = "HASH",
        PackagePath = "/tmp/tool.zip",
        IsActive = isActive,
        PermissionsJson = System.Text.Json.JsonSerializer.Serialize(permissions)
    };

    private static RolePermissionsController BuildController(
        ApplicationDbContext dbContext,
        params IPermissionDefinitionProvider[] permissionDefinitionProviders)
    {
        var httpContext = new DefaultHttpContext();
        var tempData = new TempDataDictionary(httpContext, new TestTempDataProvider());
        var controller = new RolePermissionsController(dbContext, permissionDefinitionProviders)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = tempData
        };
        return controller;
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new ApplicationDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        return new Fixture(connection, dbContext);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public Fixture(SqliteConnection connection, ApplicationDbContext dbContext)
        {
            Connection = connection;
            DbContext = dbContext;
        }

        public SqliteConnection Connection { get; }
        public ApplicationDbContext DbContext { get; }

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context)
            => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
