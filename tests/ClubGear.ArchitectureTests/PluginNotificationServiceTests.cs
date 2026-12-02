using System.Security.Claims;
using System.Text.Json;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Channels;
using ClubGear.Services.Core;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-04 (K-02), slice 3: a plugin notifies a member in the inbox, only for declared kinds, with a
/// link only to its own declared pages, as plain bounded text, within hourly limits, and through a
/// bridge that isolates every call in its own scope. Slice 5: it also reaches the member's extra
/// channels (e-mail) according to their preferences, without ever failing the inbox delivery.
/// </summary>
public sealed class PluginNotificationServiceTests : IDisposable
{
    private const string ModuleId = "acme.rental";
    private const string KindKey = "rental.status-changed";
    private const string Address = "anna@example.org";

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly RecordingAudit _audit = new();
    private readonly StubPages _pages = new();
    private readonly StubRegistry _registry = new();
    private RecordingEmailChannel? _email;

    public PluginNotificationServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = NewContext();
        _db.Database.EnsureCreated();
        _registry.Modules[ModuleId] = new TestModule(Manifest());
        _pages.Pages.Add((ModuleId, "rentals"));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Sends_To_The_Inbox_And_Stores_Neither_Body_Nor_Address()
    {
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), "anna.admin");

        Assert.True(result.Success);
        Assert.Equal(PluginNotificationStatus.Sent, result.Status);

        var thread = await _db.MessageThreads.AsNoTracking().SingleAsync();
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        var row = await _db.NotificationRecords.AsNoTracking().SingleAsync();
        Assert.Equal(ModuleId, thread.SourceModuleId);
        Assert.Equal("Ausleihe bestätigt", thread.Subject);
        Assert.Equal("Abholung morgen.", message.Body);
        Assert.Null(message.LinkUrl);
        Assert.Equal(InAppNotificationChannel.Name, row.Channel);
        Assert.Equal($"member:{memberId}", row.Recipient);
        Assert.Equal(string.Empty, row.Body);
        Assert.Equal(message.Id, row.MessageId);
        Assert.False(string.IsNullOrWhiteSpace(row.DeliveryId));
    }

    [Fact]
    public async Task Rejects_An_Undeclared_Kind_And_A_Manifest_Without_Kinds()
    {
        var memberId = await SeedMemberAsync();

        var undeclared = await Service().NotifyMemberAsync(Manifest(), Request(memberId) with { Kind = "rental.other" }, null);
        var noKinds = await Service().NotifyMemberAsync(Manifest() with { NotificationKinds = [] }, Request(memberId), null);

        Assert.Equal(PluginNotificationStatus.KindNotDeclared, undeclared.Status);
        Assert.Equal(PluginNotificationStatus.KindNotDeclared, noKinds.Status);
        await AssertNothingDeliveredAsync();
    }

    [Fact]
    public async Task Rejects_An_Inactive_Plugin()
    {
        var memberId = await SeedMemberAsync();
        _registry.Modules.Clear();

        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);

        Assert.Equal(PluginNotificationStatus.PluginInactive, result.Status);
        await AssertNothingDeliveredAsync();
    }

    [Fact]
    public async Task Unknown_And_Inactive_Members_Get_The_Same_Answer()
    {
        var inactive = await SeedMemberAsync(isActive: false);

        var unknown = await Service().NotifyMemberAsync(Manifest(), Request(9999), null);
        var notActive = await Service().NotifyMemberAsync(Manifest(), Request(inactive), null);

        Assert.Equal(PluginNotificationStatus.MemberUnavailable, unknown.Status);
        Assert.Equal(PluginNotificationStatus.MemberUnavailable, notActive.Status);
        Assert.False(unknown.Success);
        await AssertNothingDeliveredAsync();
    }

    [Fact]
    public async Task Normalises_Title_And_Text_To_Plain_Bounded_Text()
    {
        var memberId = await SeedMemberAsync();
        var request = Request(memberId) with
        {
            Title = "  Zeile\r\neins\u0007\t ",
            Text = "  erste\r\nzweite\tSpalte\u0000\u001b  ",
        };

        var result = await Service().NotifyMemberAsync(Manifest(), request, null);

        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
        var thread = await _db.MessageThreads.AsNoTracking().SingleAsync();
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        Assert.Equal("Zeileeins", thread.Subject);
        Assert.Equal("erste\nzweite\tSpalte", message.Body);
    }

    [Fact]
    public async Task Truncates_Title_To_200_And_Text_To_4000_With_An_Ellipsis()
    {
        var memberId = await SeedMemberAsync();

        await Service().NotifyMemberAsync(
            Manifest(),
            Request(memberId) with { Title = new string('t', 500), Text = new string('x', 5000) },
            null);

        var thread = await _db.MessageThreads.AsNoTracking().SingleAsync();
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        Assert.Equal(200, thread.Subject.Length);
        Assert.EndsWith("…", thread.Subject);
        Assert.Equal(4000, message.Body.Length);
        Assert.EndsWith("…", message.Body);
    }

    [Theory]
    [InlineData("", "Text")]
    [InlineData("Titel", "")]
    [InlineData(" \r\n\u0007 ", "Text")]
    [InlineData("Titel", " \u0000 \n ")]
    public async Task Empty_Input_After_Normalisation_Is_An_Invalid_Request(string title, string text)
    {
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId) with { Title = title, Text = text }, null);

        Assert.Equal(PluginNotificationStatus.InvalidRequest, result.Status);
        await AssertNothingDeliveredAsync();
    }

    [Theory]
    [InlineData("undeclared", "42")]
    [InlineData("rentals", "")]
    [InlineData("rentals", "   ")]
    [InlineData("", "42")]
    public async Task A_Link_To_An_Undeclared_Page_Or_Without_An_Entity_Is_Rejected(string pageKey, string entityKey)
    {
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(
            Manifest(), Request(memberId) with { Link = new PluginNotificationLink(pageKey, entityKey) }, null);

        Assert.Equal(PluginNotificationStatus.InvalidLink, result.Status);
        await AssertNothingDeliveredAsync();
    }

    [Fact]
    public async Task An_Entity_Key_Over_200_Characters_Is_Rejected()
    {
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(
            Manifest(), Request(memberId) with { Link = new PluginNotificationLink("rentals", new string('k', 201)) }, null);

        Assert.Equal(PluginNotificationStatus.InvalidLink, result.Status);
    }

    [Fact]
    public async Task The_Link_Is_Built_By_The_Host_From_The_Manifest_Module_Id_And_Escaped()
    {
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(
            Manifest(), Request(memberId) with { Link = new PluginNotificationLink("rentals", "../x/y?z=1#a b") }, null);

        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        Assert.Equal("/plugin-pages/acme.rental/rentals/detail/..%2Fx%2Fy%3Fz%3D1%23a%20b", message.LinkUrl);
        // The page check ran against the manifest's module, not anything the plugin supplied.
        Assert.Equal((ModuleId, "rentals"), _pages.LastChecked);
    }

    [Fact]
    public async Task Member_Cap_Defaults_To_20_Per_Rolling_Hour()
    {
        var memberId = await SeedMemberAsync();
        var other = await SeedMemberAsync();
        await SeedDeliveriesAsync(memberId, 19);
        // Neither of these counts: too old, failed, another channel, another module, another member.
        await SeedDeliveriesAsync(memberId, 5, age: TimeSpan.FromMinutes(61));
        await SeedDeliveriesAsync(memberId, 5, status: NotificationService.FailedStatus);
        await SeedDeliveriesAsync(memberId, 5, channel: SmtpEmailNotificationChannel.Name);
        await SeedDeliveriesAsync(memberId, 5, moduleId: "other.plugin");
        await SeedDeliveriesAsync(other, 5);

        var twentieth = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);
        var twentyFirst = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);
        var otherMember = await Service().NotifyMemberAsync(Manifest(), Request(other), null);

        Assert.Equal(PluginNotificationStatus.Sent, twentieth.Status);
        Assert.Equal(PluginNotificationStatus.RateLimited, twentyFirst.Status);
        Assert.False(twentyFirst.Success);
        Assert.Equal(PluginNotificationStatus.Sent, otherMember.Status);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("")]
    public async Task An_Invalid_Member_Cap_Falls_Back_To_The_Default(string configured)
    {
        await ConfigureAsync(PluginNotificationService.MaxPerHourPerMemberKey, configured);
        var memberId = await SeedMemberAsync();
        await SeedDeliveriesAsync(memberId, 19);

        Assert.Equal(PluginNotificationStatus.Sent, (await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
        Assert.Equal(PluginNotificationStatus.RateLimited, (await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
    }

    [Fact]
    public async Task A_Configured_Member_Cap_Applies()
    {
        await ConfigureAsync(PluginNotificationService.MaxPerHourPerMemberKey, "2");
        var memberId = await SeedMemberAsync();

        var statuses = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            statuses.Add((await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
        }

        Assert.Equal([PluginNotificationStatus.Sent, PluginNotificationStatus.Sent, PluginNotificationStatus.RateLimited], statuses);
    }

    [Fact]
    public async Task A_Configured_Module_Cap_Applies_Across_Members()
    {
        await ConfigureAsync(PluginNotificationService.MaxPerHourPerModuleKey, "3");
        var first = await SeedMemberAsync();
        var second = await SeedMemberAsync();
        await SeedDeliveriesAsync(first, 2);

        var third = await Service().NotifyMemberAsync(Manifest(), Request(second), null);
        var fourth = await Service().NotifyMemberAsync(Manifest(), Request(second), null);

        Assert.Equal(PluginNotificationStatus.Sent, third.Status);
        Assert.Equal(PluginNotificationStatus.RateLimited, fourth.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("x")]
    [InlineData("0")]
    public async Task Module_Cap_Defaults_To_500(string? configured)
    {
        if (configured is not null)
        {
            await ConfigureAsync(PluginNotificationService.MaxPerHourPerModuleKey, configured);
        }

        var memberId = await SeedMemberAsync();
        var others = new List<int>();
        for (var i = 0; i < 25; i++)
        {
            others.Add(await SeedMemberAsync());
        }

        // 499 deliveries across 25 members, so no member is at its own cap.
        for (var i = 0; i < 499; i++)
        {
            _db.NotificationRecords.Add(Delivery(others[i % others.Count]));
        }

        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        Assert.Equal(PluginNotificationStatus.Sent, (await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
        Assert.Equal(PluginNotificationStatus.RateLimited, (await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
    }

    [Fact]
    public async Task A_Failed_Inbox_Delivery_Is_Delivery_Failed()
    {
        var memberId = await SeedMemberAsync();
        var service = Service(new FailingNotifications());

        var result = await service.NotifyMemberAsync(Manifest(), Request(memberId), null);

        Assert.Equal(PluginNotificationStatus.DeliveryFailed, result.Status);
        Assert.False(result.Success);
        Assert.Empty(_audit.Records);
    }

    [Fact]
    public async Task The_Audit_Row_Holds_No_Title_Text_Or_Address()
    {
        var memberId = await SeedMemberAsync();

        await Service().NotifyMemberAsync(
            Manifest(),
            Request(memberId) with { Priority = PluginNotificationPriority.High, Link = new PluginNotificationLink("rentals", "7") },
            "system.plugin-job-runner");

        var record = Assert.Single(_audit.Records);
        Assert.Equal(PluginNotificationService.AuditAction, record.Action);
        Assert.Equal($"plugin:{ModuleId}", record.Source);
        Assert.Equal("system.plugin-job-runner", record.Actor);
        Assert.Equal("Member", record.TargetType);
        Assert.Equal(memberId.ToString(), record.TargetId);

        var metadata = JsonSerializer.Serialize(record.Metadata);
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        Assert.Contains(KindKey, metadata);
        Assert.Contains("\"priority\":\"high\"", metadata);
        Assert.Contains("\"channels\":[\"inapp\"]", metadata);
        Assert.Contains($"\"messageId\":{message.Id}", metadata);
        Assert.DoesNotContain("Ausleihe", metadata);
        Assert.DoesNotContain("Abholung", metadata);
        Assert.DoesNotContain("@", metadata);
        Assert.Null(record.Before);
        Assert.Null(record.After);
    }

    [Fact]
    public async Task A_Rejection_Writes_No_Audit_Row_And_A_Failing_Audit_Does_Not_Fail_The_Delivery()
    {
        var memberId = await SeedMemberAsync();

        await Service().NotifyMemberAsync(Manifest(), Request(memberId) with { Kind = "nope" }, null);
        Assert.Empty(_audit.Records);

        _audit.Throw = true;
        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);
        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
    }

    [Fact]
    public void HasPage_Uses_The_Exact_Then_Keyless_Rule()
    {
        var registry = new StubRegistry();
        registry.Modules["keyed"] = new TestModule(Manifest() with { Key = "keyed" }, sink =>
            sink.AddPageProvider(new PluginPageProviderContribution("P") { PageKey = "rentals" }));
        registry.Modules["keyless"] = new TestModule(Manifest() with { Key = "keyless" }, sink =>
            sink.AddPageProvider(new PluginPageProviderContribution("P")));
        registry.Modules["none"] = new TestModule(Manifest() with { Key = "none" });
        var pages = new PluginPageService(registry, null!, null!, null!, NullLogger<PluginPageService>.Instance);

        Assert.True(pages.HasPage("keyed", "rentals"));
        Assert.True(pages.HasPage("keyed", "RENTALS"));
        Assert.False(pages.HasPage("keyed", "other"));
        Assert.True(pages.HasPage("keyless", "anything"));
        Assert.False(pages.HasPage("none", "rentals"));
        Assert.False(pages.HasPage("inactive", "rentals"));
        Assert.False(pages.HasPage("keyed", ""));
    }

    // ---- Extra channels (slice 5) ----

    [Fact]
    public async Task Email_Follows_The_Exact_Choice_Then_The_Baseline_Then_The_Kind_Default()
    {
        _email = new RecordingEmailChannel();
        var byDefault = await SeedMemberAsync(email: "default@example.org");
        var baselineOff = await SeedMemberAsync(email: "baseline@example.org");
        await PreferAsync(baselineOff, MemberNotificationPreference.Any, MemberNotificationPreference.Any, enabled: false);
        var exactOn = await SeedMemberAsync(email: "exact@example.org");
        await PreferAsync(exactOn, MemberNotificationPreference.Any, MemberNotificationPreference.Any, enabled: false);
        await PreferAsync(exactOn, ModuleId, KindKey, enabled: true);

        foreach (var memberId in new[] { byDefault, baselineOff, exactOn })
        {
            Assert.Equal(PluginNotificationStatus.Sent, (await Service().NotifyMemberAsync(Manifest(), Request(memberId), null)).Status);
        }

        Assert.Equal(["default@example.org", "exact@example.org"], _email.Sent.Select(m => m.Recipient));
        Assert.Equal(3, await _db.Messages.AsNoTracking().CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task A_Blank_Address_Is_Skipped_Quietly(string? email)
    {
        _email = new RecordingEmailChannel();
        var memberId = await SeedMemberAsync(email: email);

        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);

        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
        Assert.Empty(_email.Sent);
        Assert.Equal(InAppNotificationChannel.Name, (await _db.NotificationRecords.AsNoTracking().SingleAsync()).Channel);
        Assert.Contains("\"failedChannels\":[]", JsonSerializer.Serialize(Assert.Single(_audit.Records).Metadata));
    }

    [Fact]
    public async Task A_Failing_Or_Suppressed_Email_Makes_The_Result_Partial_And_Keeps_The_Inbox()
    {
        _email = new RecordingEmailChannel { Fail = true };
        var failing = await SeedMemberAsync(email: "fail@example.org");
        var suppressed = await SeedMemberAsync(email: "bounced@example.org", emailInvalid: true);

        foreach (var memberId in new[] { failing, suppressed })
        {
            var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);
            Assert.True(result.Success);
            Assert.Equal(PluginNotificationStatus.Partial, result.Status);
        }

        Assert.Single(_email.Sent); // the suppressed address never reached the transport
        Assert.Equal(2, await _db.Messages.AsNoTracking().CountAsync());
        Assert.All(_audit.Records, r =>
        {
            var metadata = JsonSerializer.Serialize(r.Metadata);
            Assert.Contains("\"channels\":[\"inapp\"]", metadata);
            Assert.Contains("\"failedChannels\":[\"email\"]", metadata);
            Assert.DoesNotContain("@", metadata);
        });
    }

    [Fact]
    public async Task A_Throwing_Channel_Returns_A_Result_And_Still_Audits()
    {
        _email = new RecordingEmailChannel { Throw = true };
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(Manifest(), Request(memberId), null);

        Assert.True(result.Success);
        Assert.Equal(PluginNotificationStatus.Partial, result.Status);
        Assert.Equal(1, await _db.Messages.AsNoTracking().CountAsync());
        Assert.Contains("\"failedChannels\":[\"email\"]", JsonSerializer.Serialize(Assert.Single(_audit.Records).Metadata));
    }

    [Fact]
    public async Task A_Failing_Preference_Lookup_Keeps_The_Inbox_Gives_Partial_And_Still_Audits()
    {
        _email = new RecordingEmailChannel();
        var memberId = await SeedMemberAsync();

        var result = await Service(preferences: new ThrowingPreferences()).NotifyMemberAsync(Manifest(), Request(memberId), null);

        Assert.True(result.Success);
        Assert.Equal(PluginNotificationStatus.Partial, result.Status);
        Assert.Equal(1, await _db.Messages.AsNoTracking().CountAsync());
        Assert.Empty(_email.Sent);
        var metadata = JsonSerializer.Serialize(Assert.Single(_audit.Records).Metadata);
        Assert.Contains("\"channels\":[\"inapp\"]", metadata);
        Assert.Contains("\"failedChannels\":[\"*\"]", metadata);
        Assert.DoesNotContain("@", metadata);
    }

    [Fact]
    public async Task A_Preference_Lookup_Cancelled_By_The_Caller_Propagates()
    {
        var memberId = await SeedMemberAsync();
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Service(preferences: new ThrowingPreferences(cts)).NotifyMemberAsync(Manifest(), Request(memberId), null, cts.Token));
    }

    [Fact]
    public async Task The_Email_Shares_The_Inbox_Message_Id_And_Its_Row_Has_No_Body_Or_Address()
    {
        _email = new RecordingEmailChannel();
        var memberId = await SeedMemberAsync();

        var result = await Service().NotifyMemberAsync(
            Manifest(),
            new PluginNotificationRequest(memberId, KindKey, "Ausleihe bestätigt", "Zeile <1>\nZeile 2") { Priority = PluginNotificationPriority.High },
            null);

        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
        var message = await _db.Messages.AsNoTracking().SingleAsync();
        var rows = await _db.NotificationRecords.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
        Assert.Equal([InAppNotificationChannel.Name, SmtpEmailNotificationChannel.Name], rows.Select(r => r.Channel));
        Assert.All(rows, r => Assert.Equal(message.Id, r.MessageId));
        var emailRow = rows[1];
        Assert.Equal(string.Empty, emailRow.Body);
        Assert.Equal($"member:{memberId}", emailRow.Recipient);
        Assert.Equal(ModuleId, emailRow.SourceModuleId);
        Assert.NotEqual(rows[0].DeliveryId, emailRow.DeliveryId);

        var mail = Assert.Single(_email.Sent);
        Assert.Equal(Address, mail.Recipient);
        Assert.Equal("Ausleihe bestätigt", mail.Subject);
        Assert.StartsWith("Zeile &lt;1&gt;<br>Zeile 2", mail.Body, StringComparison.Ordinal);
        Assert.EndsWith(PluginNotificationService.EmailFooter, mail.Body, StringComparison.Ordinal);
        Assert.Equal("high", mail.Metadata!["priority"]);
        Assert.Contains("\"channels\":[\"inapp\",\"email\"]", JsonSerializer.Serialize(Assert.Single(_audit.Records).Metadata));
    }

    // ---- Runtime bridge (3.3) ----

    [Fact]
    public async Task A_Background_Job_Bridge_Sends_And_Audits_As_The_Job_Runner()
    {
        var memberId = await SeedMemberAsync();
        await using var provider = BuildProvider(services => services.AddScoped<IPluginNotificationService, PluginNotificationService>());
        var systemPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "system.plugin-job-runner")], "System"));

        var host = Adapter(provider).CreateBridge(_registry.Modules[ModuleId], systemPrincipal).Host;
        var result = await host.Notifications.NotifyMemberAsync(Request(memberId));

        Assert.Equal(PluginNotificationStatus.Sent, result.Status);
        Assert.Equal(1, await _db.Messages.AsNoTracking().CountAsync());
        Assert.Equal("system.plugin-job-runner", Assert.Single(_audit.Records).Actor);
    }

    [Fact]
    public async Task A_Failure_In_The_Bridge_Is_Delivery_Failed_And_Leaves_The_Callers_DbContext_Usable()
    {
        await using var provider = BuildProvider(services => services.AddScoped<IPluginNotificationService, PoisoningService>());
        _db.NotificationRecords.Add(new NotificationRecord { Channel = "email", DeliveryId = "taken" });
        await _db.SaveChangesAsync();

        var host = Adapter(provider).CreateBridge(_registry.Modules[ModuleId], new ClaimsPrincipal()).Host;
        var result = await host.Notifications.NotifyMemberAsync(Request(1));

        Assert.Equal(PluginNotificationStatus.DeliveryFailed, result.Status);
        Assert.False(result.Success);
        // The failed insert lived in the call's own scope; the caller's context saves on as normal.
        Assert.Empty(_db.ChangeTracker.Entries<NotificationRecord>().Where(e => e.State != EntityState.Unchanged));
        _db.NotificationRecords.Add(new NotificationRecord { Channel = "email", DeliveryId = "next" });
        await _db.SaveChangesAsync();
        Assert.Equal(2, await _db.NotificationRecords.CountAsync());
    }

    [Fact]
    public async Task A_Bridge_Without_A_Scope_Factory_Is_Not_Supported()
    {
        var adapter = new PluginRuntimeAdapter(
            null!, null!, null!, new MemberFeatureService(_db, _audit), NullLogger<PluginRuntimeAdapter>.Instance);

        var host = adapter.CreateBridge(_registry.Modules[ModuleId], new ClaimsPrincipal()).Host;
        var result = await host.Notifications.NotifyMemberAsync(Request(1));

        Assert.Equal(PluginNotificationStatus.NotSupported, result.Status);
    }

    // ---- helpers ----

    private PluginNotificationService Service(INotificationService? notifications = null, IMemberNotificationPreferenceService? preferences = null)
        => new(
            _registry,
            _pages,
            _db,
            new SystemConfigService(_db),
            notifications ?? Notifications(_db),
            _audit,
            preferences ?? Preferences(_db),
            TimeProvider.System,
            NullLogger<PluginNotificationService>.Instance);

    private NotificationService Notifications(ApplicationDbContext db)
        => new(Channels(db), db, NullLogger<NotificationService>.Instance);

    private MemberNotificationPreferenceService Preferences(ApplicationDbContext db)
        => new(db, _registry, Channels(db), TimeProvider.System);

    private List<INotificationChannel> Channels(ApplicationDbContext db)
    {
        List<INotificationChannel> channels =
            [new InAppNotificationChannel(db, new MessageService(db, TimeProvider.System), NullLogger<InAppNotificationChannel>.Instance)];
        if (_email is not null)
        {
            channels.Add(_email);
        }

        return channels;
    }

    private ApplicationDbContext NewContext()
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);

    private ServiceProvider BuildProvider(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => NewContext());
        services.AddSingleton<IPluginRegistryReader>(_registry);
        services.AddSingleton<IPluginPageService>(_pages);
        services.AddSingleton<IAuditLogService>(_audit);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ISystemConfigService>(sp => new SystemConfigService(sp.GetRequiredService<ApplicationDbContext>()));
        services.AddScoped<INotificationService>(sp => Notifications(sp.GetRequiredService<ApplicationDbContext>()));
        services.AddScoped<IMemberNotificationPreferenceService>(sp => Preferences(sp.GetRequiredService<ApplicationDbContext>()));
        register(services);
        return services.BuildServiceProvider();
    }

    private PluginRuntimeAdapter Adapter(IServiceProvider provider)
        => new(
            null!,
            null!,
            null!,
            new MemberFeatureService(_db, _audit),
            NullLogger<PluginRuntimeAdapter>.Instance,
            scopeFactory: provider.GetRequiredService<IServiceScopeFactory>());

    private static PluginManifest Manifest() => new(
        ModuleId, "Acme Verleih", new Version(1, 0, 0), "Acme", "MIT", "Acme.Entry", ">=1.19.0", [], [])
    {
        NotificationKinds = [new PluginNotificationKind(KindKey, "Statusänderung", [PluginNotificationChannels.Email])],
    };

    private static PluginNotificationRequest Request(int memberId)
        => new(memberId, KindKey, "Ausleihe bestätigt", "Abholung morgen.");

    private async Task<int> SeedMemberAsync(bool isActive = true, string? email = Address, bool emailInvalid = false)
    {
        var member = new Member
        {
            MemberNumber = $"M-{Guid.NewGuid():N}",
            FirstName = "Anna",
            LastName = "Beispiel",
            Email = email,
            EmailInvalid = emailInvalid,
            IsActive = isActive,
            JoinedAt = DateTime.UtcNow,
        };
        _db.Members.Add(member);
        await _db.SaveChangesAsync();
        return member.Id;
    }

    private static NotificationRecord Delivery(
        int memberId,
        TimeSpan? age = null,
        string status = NotificationService.SentStatus,
        string channel = InAppNotificationChannel.Name,
        string moduleId = ModuleId)
        => new()
        {
            Channel = channel,
            Status = status,
            SourceModuleId = moduleId,
            MemberId = memberId,
            DeliveryId = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = DateTime.UtcNow - (age ?? TimeSpan.FromMinutes(5)),
        };

    private async Task SeedDeliveriesAsync(
        int memberId,
        int count,
        TimeSpan? age = null,
        string status = NotificationService.SentStatus,
        string channel = InAppNotificationChannel.Name,
        string moduleId = ModuleId)
    {
        for (var i = 0; i < count; i++)
        {
            _db.NotificationRecords.Add(Delivery(memberId, age, status, channel, moduleId));
        }

        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private async Task ConfigureAsync(string name, string value)
        => await new SystemConfigService(_db).UpsertAsync(PluginNotificationService.ConfigSection, name, value, "test");

    private async Task AssertNothingDeliveredAsync()
    {
        Assert.Equal(0, await _db.Messages.AsNoTracking().CountAsync());
        Assert.Equal(0, await _db.NotificationRecords.AsNoTracking().CountAsync());
        Assert.Empty(_audit.Records);
    }

    private sealed class TestModule(PluginManifest manifest, Action<IPluginContributionSink>? register = null) : IPluginModule
    {
        public PluginManifest Manifest { get; } = manifest;

        public void RegisterContributions(IPluginContributionSink sink) => register?.Invoke(sink);
    }

    private sealed class StubRegistry : IPluginRegistryReader
    {
        public Dictionary<string, IPluginModule> Modules { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<RegisteredPluginRuntime> GetRegisteredPlugins() => [];

        public RegisteredPluginRuntime? GetByModuleId(string moduleId) => null;

        public IPluginModule? GetModule(string moduleId) => Modules.GetValueOrDefault(moduleId);

        public Type? ResolveContributionType(string moduleId, string contributionType) => null;
    }

    private sealed class StubPages : IPluginPageService
    {
        public HashSet<(string ModuleId, string PageKey)> Pages { get; } = [];

        public (string, string)? LastChecked { get; private set; }

        public bool HasPage(string moduleId, string pageKey)
        {
            LastChecked = (moduleId, pageKey);
            return Pages.Contains((moduleId, pageKey));
        }

        public Task<PluginPageResult<PluginPageDefinition>> GetPageDefinitionAsync(string moduleId, string pageKey, ClaimsPrincipal user, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>> GetRowsAsync(string moduleId, string pageKey, ClaimsPrincipal user, string? filterValue, string? entityKey, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginPageResult<PluginPageRows>> GetRowsPageAsync(string moduleId, string pageKey, ClaimsPrincipal user, PluginPageQuery query, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginPageResult<PluginCommandResult>> ExecuteCommandAsync(string moduleId, string pageKey, string commandKey, string? entityKey, IReadOnlyDictionary<string, string> arguments, IReadOnlyList<PluginPageUpload> uploads, ClaimsPrincipal user, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginPageResult<PluginFileDownload>> OpenFileAsync(string reference, ClaimsPrincipal user, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginPageResult<IReadOnlyList<PluginMemberOption>>> SearchMembersAsync(
            string moduleId, string pageKey, string commandKey, string fieldKey, string? query, ClaimsPrincipal user, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    /// <summary>Fails the lookup like a database error, or cancels the caller's token and throws when given one.</summary>
    private sealed class ThrowingPreferences(CancellationTokenSource? cancel = null) : IMemberNotificationPreferenceService
    {
        public Task<MemberNotificationPreferencesView> GetAsync(int memberId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SaveAsync(int memberId, IReadOnlyList<MemberNotificationChoice> choices, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ResolveExtraChannelsAsync(int memberId, string moduleId, PluginNotificationKind kind, CancellationToken cancellationToken = default)
        {
            if (cancel is null)
            {
                throw new SqliteException("database is locked", 5);
            }

            cancel.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("unreachable");
        }
    }

    private sealed class RecordingAudit : IAuditLogService
    {
        public List<AuditLogRecord> Records { get; } = new();

        public bool Throw { get; set; }

        public Task LogAsync(AuditLogRecord record, CancellationToken cancellationToken = default)
        {
            if (Throw)
            {
                throw new InvalidOperationException("audit down");
            }

            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task LogChangeAsync(string action, object? before, object? after, string? actor = null, string? source = null,
            string? targetType = null, string? targetId = null, object? metadata = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private async Task PreferAsync(int memberId, string moduleId, string kind, bool enabled)
    {
        _db.MemberNotificationPreferences.Add(new MemberNotificationPreference
        {
            MemberId = memberId,
            SourceModuleId = moduleId,
            Kind = kind,
            Channel = SmtpEmailNotificationChannel.Name,
            Enabled = enabled,
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private sealed class RecordingEmailChannel : INotificationChannel
    {
        public List<NotificationMessage> Sent { get; } = new();

        public bool Fail { get; init; }

        public bool Throw { get; init; }

        public string ChannelName => SmtpEmailNotificationChannel.Name;

        public Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
        {
            if (Throw)
            {
                throw new InvalidOperationException("smtp down");
            }

            Sent.Add(message);
            return Task.FromResult(new NotificationResult(!Fail, ChannelName, message.Recipient, Fail ? "abgewiesen" : null));
        }
    }

    private sealed class FailingNotifications : INotificationService
    {
        public Task<NotificationResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default)
            => Task.FromResult(new NotificationResult(false, message.Channel, message.Recipient, "kaputt"));
    }

    /// <summary>Fails the way a real delivery can: a SaveChanges that throws inside the call's scope.</summary>
    private sealed class PoisoningService(ApplicationDbContext db) : IPluginNotificationService
    {
        public async Task<PluginNotificationResult> NotifyMemberAsync(
            PluginManifest manifest, PluginNotificationRequest request, string? actor, CancellationToken cancellationToken = default)
        {
            db.NotificationRecords.Add(new NotificationRecord { Channel = "email", DeliveryId = "taken" });
            await db.SaveChangesAsync(cancellationToken);
            return new PluginNotificationResult(true, PluginNotificationStatus.Sent);
        }
    }
}
