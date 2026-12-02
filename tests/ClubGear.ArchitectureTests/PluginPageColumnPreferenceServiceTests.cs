using ClubGear.Data;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginPageColumnPreferenceServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _dbContext;
    private readonly PluginPageColumnPreferenceService _service;

    public PluginPageColumnPreferenceServiceTests()
    {
        _connection.Open();
        _dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _dbContext.Database.EnsureCreated();
        _service = new PluginPageColumnPreferenceService(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Get_WithoutSave_IsNull()
        => Assert.Null(await _service.GetAsync("u", "m", "p"));

    [Fact]
    public async Task Set_RoundTrips_HiddenAndOrder_AndOverwrites()
    {
        await _service.SetAsync("u", "m", "p", ["Name"], ["Id", "Name"]);
        await _service.SetAsync("u", "m", "p", ["Ort"], ["Ort", "Id"]);

        var state = await _service.GetAsync("u", "m", "p");

        Assert.NotNull(state);
        Assert.Equal(["Ort"], state.Hidden);
        Assert.Contains("ort", state.Hidden);
        Assert.Equal(["Ort", "Id"], state.Order!);
        Assert.Equal(1, await _dbContext.PluginPageColumnPreferences.CountAsync());
    }

    [Fact]
    public async Task Set_WithoutOrder_StoresALegacyShapedPreference()
    {
        await _service.SetAsync("u", "m", "p", ["Name"], null);

        var state = await _service.GetAsync("u", "m", "p");

        Assert.NotNull(state);
        Assert.Null(state.Order);
    }

    [Fact]
    public async Task Set_Sanitises_TrimDistinctAndCaps()
    {
        var tooMany = Enumerable.Range(0, PluginPageColumnPreferenceState.MaxKeys + 50).Select(i => $"k{i}").ToList();
        string[] messy = [" Name ", "name", "", "   ", new string('x', PluginPageColumnPreferenceState.MaxKeyLength + 1), null!, "Id"];

        await _service.SetAsync("u", "m", "p", messy, tooMany);

        var state = await _service.GetAsync("u", "m", "p");
        Assert.NotNull(state);
        Assert.Equal(["Name", "Id"], state.Hidden);
        Assert.Equal(PluginPageColumnPreferenceState.MaxKeys, state.Order!.Count);
        Assert.Equal("k0", state.Order[0]);
    }

    [Fact]
    public async Task Set_AffectsOnlyThatUsersPage()
    {
        await _service.SetAsync("u1", "m", "p", ["Name"], ["Id", "Name"]);

        Assert.Null(await _service.GetAsync("u2", "m", "p"));
        Assert.Null(await _service.GetAsync("u1", "m", "other"));
        Assert.Null(await _service.GetAsync("u1", "other", "p"));
    }

    [Fact]
    public async Task Reset_DeletesOnlyThatUsersPage_AndGetReturnsNull()
    {
        await _service.SetAsync("u", "m", "p", ["Name"], ["Name", "Id"]);
        await _service.SetAsync("u", "m", "other", ["Name"], null);
        await _service.SetAsync("u2", "m", "p", ["Name"], null);

        await _service.ResetAsync("u", "m", "p");
        await _service.ResetAsync("u", "m", "p");

        Assert.Null(await _service.GetAsync("u", "m", "p"));
        Assert.NotNull(await _service.GetAsync("u", "m", "other"));
        Assert.NotNull(await _service.GetAsync("u2", "m", "p"));
        Assert.Equal(2, await _dbContext.PluginPageColumnPreferences.CountAsync());
    }
}
