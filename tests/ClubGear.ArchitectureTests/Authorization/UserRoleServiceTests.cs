using System.Security.Claims;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClubGear.ArchitectureTests.Authorization;

/// <summary>CORE-54. Literal role membership as plugins see it through IPluginHostContext.Roles.</summary>
public sealed class UserRoleServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Filename=:memory:");
    private ServiceProvider _provider = null!;
    private AsyncServiceScope _scope;
    private UserManager<ApplicationUser> _userManager = null!;
    private IUserRoleService _sut = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<IUserRoleService, DatabasePermissionService>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        await _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        _userManager = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        _sut = _scope.ServiceProvider.GetRequiredService<IUserRoleService>();

        var roleManager = _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Vorstand", "Kassenwart", "Admin" })
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded);
        }
    }

    public async Task DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<ApplicationUser> CreateUserAsync(params string[] roles)
    {
        var user = new ApplicationUser { UserName = $"user-{Guid.NewGuid():N}@example.test" };
        Assert.True((await _userManager.CreateAsync(user)).Succeeded);
        if (roles.Length > 0)
        {
            Assert.True((await _userManager.AddToRolesAsync(user, roles)).Succeeded);
        }

        return user;
    }

    private static ClaimsPrincipal Principal(string authenticationType, params Claim[] claims)
        => new(new ClaimsIdentity(claims, authenticationType));

    [Fact]
    public async Task RoleClaimOnly_IsInRole()
    {
        var user = Principal("Cookies", new Claim(ClaimTypes.Role, "Kassenwart"));

        Assert.True(await _sut.IsInRoleAsync(user, "Kassenwart"));
        Assert.False(await _sut.IsInRoleAsync(user, "Vorstand"));
    }

    [Fact]
    public async Task DbRoleOnly_IsInRole()
    {
        var appUser = await CreateUserAsync("Vorstand");
        var user = Principal("Cookies", new Claim(ClaimTypes.NameIdentifier, appUser.Id));

        Assert.True(await _sut.IsInRoleAsync(user, "Vorstand"));
        Assert.False(await _sut.IsInRoleAsync(user, "Kassenwart"));
    }

    [Fact]
    public async Task Matching_IgnoresCase()
    {
        var appUser = await CreateUserAsync("Vorstand");
        var user = Principal(
            "Cookies",
            new Claim(ClaimTypes.NameIdentifier, appUser.Id),
            new Claim(ClaimTypes.Role, "Kassenwart"));

        Assert.True(await _sut.IsInRoleAsync(user, "vorstand"));
        Assert.True(await _sut.IsInRoleAsync(user, "KASSENWART"));
    }

    [Fact]
    public async Task UnauthenticatedUser_IsNotInRole()
    {
        var appUser = await CreateUserAsync("Vorstand");
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, appUser.Id), new Claim(ClaimTypes.Role, "Vorstand")]));

        Assert.False(await _sut.IsInRoleAsync(user, "Vorstand"));
    }

    [Fact]
    public async Task JobSystemPrincipal_IsNotInRole()
    {
        // Same shape as the SystemPrincipal of PluginBackgroundJobRunner.
        var user = Principal("System", new Claim(ClaimTypes.Name, "system.plugin-job-runner"));

        Assert.False(await _sut.IsInRoleAsync(user, "Vorstand"));
        Assert.False(await _sut.IsInRoleAsync(user, "Admin"));
    }

    [Fact]
    public async Task ApiKeyPrincipal_IsNotInRole_EvenWithARoleClaim()
    {
        var user = Principal(
            "ApiKey",
            new Claim(ClaimTypes.NameIdentifier, "apikey:1"),
            new Claim(ApiKeyService.ServiceAccountClaimType, "true"),
            new Claim("permission", "*"),
            new Claim(ClaimTypes.Role, "Vorstand"));

        Assert.False(await _sut.IsInRoleAsync(user, "Vorstand"));
    }

    [Fact]
    public async Task MasterAdmin_WithoutTheRole_IsNotInRole()
    {
        var appUser = await CreateUserAsync();
        var user = Principal(
            "Cookies",
            new Claim(ClaimTypes.NameIdentifier, appUser.Id),
            new Claim("clubgear.system-role", "master-admin"));

        Assert.False(await _sut.IsInRoleAsync(user, "Vorstand"));
        Assert.False(await _sut.IsInRoleAsync(user, "Admin"));
    }

    [Fact]
    public async Task GetRoleNames_IsOrderedByName()
    {
        Assert.Equal(["Admin", "Kassenwart", "Vorstand"], await _sut.GetRoleNamesAsync());
    }
}
