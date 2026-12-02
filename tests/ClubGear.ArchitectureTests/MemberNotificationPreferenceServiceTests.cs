using System.Runtime.CompilerServices;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Channels;
using ClubGear.Services.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-04 (K-02), slice 4: preference resolution (exact, then the member's baseline, then the
/// kind's default channels) and the save filter of the self-service preferences page.
/// </summary>
public sealed class MemberNotificationPreferenceServiceTests : IDisposable
{
    private const string ModuleId = "acme.rental";
    private const string DefaultEmailKind = "rental.status-changed";
    private const string QuietKind = "rental.reminder";
    private const string Email = "email";

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly StubRegistry _registry = new();

    public MemberNotificationPreferenceServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _registry.Add(Manifest(ModuleId, "Acme Verleih",
            new PluginNotificationKind(DefaultEmailKind, "Statusänderung", [Email]),
            new PluginNotificationKind(QuietKind, "Erinnerung", [])));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Without_Rows_The_Kind_Defaults_Decide()
    {
        var memberId = await SeedMemberAsync();

        Assert.Equal([Email], await Service().ResolveExtraChannelsAsync(memberId, ModuleId, Kind(DefaultEmailKind)));
        Assert.Empty(await Service().ResolveExtraChannelsAsync(memberId, ModuleId, Kind(QuietKind)));
    }

    [Fact]
    public async Task The_Baseline_Overrides_The_Default_And_An_Exact_Row_Overrides_The_Baseline()
    {
        var memberId = await SeedMemberAsync();
        await AddRowAsync(memberId, "*", "*", Email, enabled: false);

        Assert.Empty(await Service().ResolveExtraChannelsAsync(memberId, ModuleId, Kind(DefaultEmailKind)));

        await AddRowAsync(memberId, ModuleId, DefaultEmailKind, Email, enabled: true);
        Assert.Equal([Email], await Service().ResolveExtraChannelsAsync(memberId, ModuleId, Kind(DefaultEmailKind)));

        // A baseline that switches a channel on reaches kinds without that default, unless an exact row says no.
        var other = await SeedMemberAsync();
        await AddRowAsync(other, "*", "*", Email, enabled: true);
        Assert.Equal([Email], await Service().ResolveExtraChannelsAsync(other, ModuleId, Kind(QuietKind)));
        await AddRowAsync(other, ModuleId, QuietKind, Email, enabled: false);
        Assert.Empty(await Service().ResolveExtraChannelsAsync(other, ModuleId, Kind(QuietKind)));
    }

    [Fact]
    public async Task Rows_Of_Another_Member_Or_Module_Do_Not_Apply()
    {
        var memberId = await SeedMemberAsync();
        var other = await SeedMemberAsync();
        await AddRowAsync(other, ModuleId, DefaultEmailKind, Email, enabled: false);
        await AddRowAsync(memberId, "other.plugin", DefaultEmailKind, Email, enabled: false);

        Assert.Equal([Email], await Service().ResolveExtraChannelsAsync(memberId, ModuleId, Kind(DefaultEmailKind)));
    }

    [Fact]
    public async Task The_Inbox_And_Unregistered_Channels_Are_Never_Extra_Channels()
    {
        var memberId = await SeedMemberAsync();
        await AddRowAsync(memberId, ModuleId, DefaultEmailKind, "matrix", enabled: true);
        var kind = new PluginNotificationKind(DefaultEmailKind, "Statusänderung", [InAppNotificationChannel.Name, "matrix", Email]);

        Assert.Equal([Email], await Service().ResolveExtraChannelsAsync(memberId, ModuleId, kind));
    }

    [Fact]
    public async Task Get_Lists_The_Active_Kinds_With_Their_Effective_Value_And_Only_Extra_Channels()
    {
        var memberId = await SeedMemberAsync();
        await AddRowAsync(memberId, "*", "*", Email, enabled: false);
        await AddRowAsync(memberId, ModuleId, QuietKind, Email, enabled: true);

        var view = await Service().GetAsync(memberId);

        var channel = Assert.Single(view.Channels);
        Assert.Equal(Email, channel.Channel);
        Assert.Equal("E-Mail", channel.DisplayName);
        Assert.Equal(2, view.Kinds.Count);
        Assert.All(view.Kinds, k => Assert.Equal("Acme Verleih", k.ModuleDisplayName));
        Assert.False(view.Kinds.Single(k => k.Kind == DefaultEmailKind).Enabled[Email]);
        Assert.True(view.Kinds.Single(k => k.Kind == QuietKind).Enabled[Email]);
    }

    [Fact]
    public async Task Get_Omits_A_Plugin_That_Is_Not_Active()
    {
        var memberId = await SeedMemberAsync();
        _registry.Clear();

        var view = await Service().GetAsync(memberId);

        Assert.Empty(view.Kinds);
    }

    [Fact]
    public async Task Save_Upserts_Valid_Choices_As_Exact_Rows_In_The_Declared_Spelling()
    {
        var memberId = await SeedMemberAsync();

        await Service().SaveAsync(memberId, [Choice(ModuleId.ToUpperInvariant(), DefaultEmailKind.ToUpperInvariant(), "EMAIL", false)]);
        await Service().SaveAsync(memberId, [Choice(ModuleId, DefaultEmailKind, Email, true), Choice(ModuleId, QuietKind, Email, true)]);

        var rows = await _db.MemberNotificationPreferences.AsNoTracking().OrderBy(p => p.Kind).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(memberId, row.MemberId);
            Assert.Equal(ModuleId, row.SourceModuleId);
            Assert.Equal(Email, row.Channel);
            Assert.True(row.Enabled);
        });
        Assert.Equal([QuietKind, DefaultEmailKind], rows.Select(r => r.Kind));
    }

    [Theory]
    [InlineData("other.plugin", DefaultEmailKind, Email)] // inactive module
    [InlineData(ModuleId, "rental.undeclared", Email)] // undeclared kind
    [InlineData(ModuleId, DefaultEmailKind, "matrix")] // unregistered channel
    [InlineData(ModuleId, DefaultEmailKind, InAppNotificationChannel.Name)] // the inbox is always on
    [InlineData("*", "*", Email)] // the baseline is not editable here
    [InlineData(null, DefaultEmailKind, Email)]
    public async Task Save_Drops_Invalid_Choices(string? moduleId, string kind, string channel)
    {
        var memberId = await SeedMemberAsync();

        await Service().SaveAsync(memberId, [Choice(moduleId, kind, channel, false)]);

        Assert.Equal(0, await _db.MemberNotificationPreferences.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task Save_Leaves_Other_Members_And_The_Baseline_Untouched()
    {
        var memberId = await SeedMemberAsync();
        var other = await SeedMemberAsync();
        await AddRowAsync(memberId, "*", "*", Email, enabled: false);
        await AddRowAsync(other, ModuleId, DefaultEmailKind, Email, enabled: false);

        await Service().SaveAsync(memberId, [Choice(ModuleId, DefaultEmailKind, Email, true)]);

        Assert.False((await _db.MemberNotificationPreferences.AsNoTracking().SingleAsync(p => p.MemberId == other)).Enabled);
        Assert.False((await _db.MemberNotificationPreferences.AsNoTracking().SingleAsync(p => p.MemberId == memberId && p.Kind == "*")).Enabled);
    }

    [Fact]
    public void Core_Channels_Have_German_Display_Names()
    {
        Assert.Equal("E-Mail", ((INotificationChannel)RuntimeHelpers.GetUninitializedObject(typeof(SmtpEmailNotificationChannel))).DisplayName);
        Assert.Equal("Posteingang", ((INotificationChannel)RuntimeHelpers.GetUninitializedObject(typeof(InAppNotificationChannel))).DisplayName);
    }

    private MemberNotificationPreferenceService Service()
        => new(_db, _registry, [new FakeChannel(InAppNotificationChannel.Name, "Posteingang"), new FakeChannel(Email, "E-Mail")], TimeProvider.System);

    private static PluginNotificationKind Kind(string key)
        => key == DefaultEmailKind
            ? new PluginNotificationKind(DefaultEmailKind, "Statusänderung", [Email])
            : new PluginNotificationKind(QuietKind, "Erinnerung", []);

    private static MemberNotificationChoice Choice(string? moduleId, string kind, string channel, bool enabled)
        => new() { ModuleId = moduleId, Kind = kind, Channel = channel, Enabled = enabled };

    private static PluginManifest Manifest(string moduleId, string name, params PluginNotificationKind[] kinds)
        => new(moduleId, name, new Version(1, 0, 0), "Acme", "MIT", "Acme.Entry", ">=1.19.0", [], []) { NotificationKinds = kinds };

    private async Task AddRowAsync(int memberId, string moduleId, string kind, string channel, bool enabled)
    {
        _db.MemberNotificationPreferences.Add(new MemberNotificationPreference
        {
            MemberId = memberId,
            SourceModuleId = moduleId,
            Kind = kind,
            Channel = channel,
            Enabled = enabled,
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private async Task<int> SeedMemberAsync()
    {
        var member = new Member
        {
            MemberNumber = $"M-{Guid.NewGuid():N}",
            FirstName = "Anna",
            LastName = "Beispiel",
            IsActive = true,
            JoinedAt = DateTime.UtcNow,
        };
        _db.Members.Add(member);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return member.Id;
    }

    private sealed class FakeChannel(string name, string displayName) : INotificationChannel
    {
        public string ChannelName => name;

        public string DisplayName => displayName;

        public Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class TestModule(PluginManifest manifest) : IPluginModule
    {
        public PluginManifest Manifest { get; } = manifest;
    }

    private sealed class StubRegistry : IPluginRegistryReader
    {
        private readonly Dictionary<string, IPluginModule> _modules = new(StringComparer.OrdinalIgnoreCase);

        public void Add(PluginManifest manifest) => _modules[manifest.ModuleId] = new TestModule(manifest);

        public void Clear() => _modules.Clear();

        public IReadOnlyList<RegisteredPluginRuntime> GetRegisteredPlugins()
            => _modules.Values.Select(m => new RegisteredPluginRuntime(
                m.Manifest.ModuleId, m.Manifest.DisplayName, m.Manifest.Version, "test",
                [], [], [], [], [], [], [], [])).ToList();

        public RegisteredPluginRuntime? GetByModuleId(string moduleId) => null;

        public IPluginModule? GetModule(string moduleId) => _modules.GetValueOrDefault(moduleId);

        public Type? ResolveContributionType(string moduleId, string contributionType) => null;
    }
}
