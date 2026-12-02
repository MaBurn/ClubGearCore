using System.Security.Claims;
using System.Web;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>Password change and "forgot password", against real Identity on an in-memory database.</summary>
public sealed class PasswordServiceTests : IDisposable
{
    private const string Old = "Altes1Passwort!";
    private const string New = "Neues2Passwort!";

    private readonly SqliteConnection _connection = new("Filename=:memory:");
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly UserManager<ApplicationUser> _users;
    private readonly CapturingQueue _notifications = new();
    private readonly MailTemplateServiceTests.FakeConfig _config = new();
    private readonly IConfigurationRoot _settings = new ConfigurationBuilder().AddInMemoryCollection().Build();
    private readonly PasswordService _service;

    public PasswordServiceTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequiredLength = 8;
                // Not set in Program.cs either: Identity's default (a special character is required) applies.
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddErrorDescriber<GermanIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
        _provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };

        _users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        _config.UpsertAsync("System", "PublicBaseUrl", "https://club.example/", "").GetAwaiter().GetResult();
        _service = new PasswordService(
            _users,
            _scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>(),
            _notifications,
            new MessageComposer(new SimpleTemplateRenderer(), new MailTemplateService(_config, new SimpleTemplateRenderer())),
            _config,
            _settings,
            NullLogger<PasswordService>.Instance)
        {
            // The padding is covered by its own test; the others should not wait for it.
            MinimumRequestDuration = TimeSpan.Zero
        };
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<ApplicationUser> UserAsync(string email = "erika@example.org", string? password = Old)
    {
        var user = new ApplicationUser { UserName = email, Email = email, FullName = "Erika Muster" };
        var result = password is null ? await _users.CreateAsync(user) : await _users.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join(" | ", result.Errors.Select(e => e.Description)));
        return user;
    }

    private async Task<ClaimsPrincipal> SignedInAsync(ApplicationUser user)
        => await _scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);

    private static (string Email, string Token) LinkParts(NotificationMessage message)
    {
        var href = System.Text.RegularExpressions.Regex.Match(message.Body, "href=\"([^\"]+)\"").Groups[1].Value;
        var uri = new Uri(System.Net.WebUtility.HtmlDecode(href));
        var query = HttpUtility.ParseQueryString(uri.Query);
        return (query["email"]!, query["token"]!);
    }

    private static string PathFor(string email, string token) => $"/Account/ResetPassword?email={Uri.EscapeDataString(email)}&token={token}";

    // ---- change --------------------------------------------------------------------------

    [Fact]
    public async Task Change_NeedsTheCurrentPassword_AndKeepsTheOldOneOnFailure()
    {
        var user = await UserAsync();
        var principal = await SignedInAsync(user);

        var wrong = await _service.ChangeAsync(principal, "Falsch1Passwort!", New, New);

        Assert.False(wrong.Succeeded);
        Assert.Contains("aktuelle Passwort ist falsch", string.Join(" ", wrong.Errors), StringComparison.Ordinal);
        Assert.True(await _users.CheckPasswordAsync(user, Old));
    }

    [Fact]
    public async Task Change_WithTheCurrentPassword_SetsTheNewOne()
    {
        var user = await UserAsync();

        var outcome = await _service.ChangeAsync(await SignedInAsync(user), Old, New, New);

        Assert.True(outcome.Succeeded, string.Join(" | ", outcome.Errors));
        Assert.True(await _users.CheckPasswordAsync(user, New));
        Assert.False(await _users.CheckPasswordAsync(user, Old));
    }

    [Fact]
    public async Task Change_RefusesAMismatch_AndAWeakPassword_InGerman()
    {
        var principal = await SignedInAsync(await UserAsync());

        var mismatch = await _service.ChangeAsync(principal, Old, New, New + "x");
        var weak = await _service.ChangeAsync(principal, Old, "kurz", "kurz");

        Assert.Equal([PasswordService.MismatchMessage], mismatch.Errors);
        Assert.Contains(weak.Errors, e => e.Contains("mindestens 8 Zeichen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Change_ForAnAccountWithoutAPassword_SetsAFirstOne()
    {
        var user = await UserAsync("extern@example.org", password: null);
        var principal = await SignedInAsync(user);

        Assert.False(await _service.HasPasswordAsync(principal));
        var outcome = await _service.ChangeAsync(principal, null, New, New);

        Assert.True(outcome.Succeeded, string.Join(" | ", outcome.Errors));
        Assert.True(await _service.HasPasswordAsync(principal));
        Assert.True(await _users.CheckPasswordAsync(user, New));
    }

    [Fact]
    public async Task Change_NeedsASignedInUser()
    {
        var outcome = await _service.ChangeAsync(new ClaimsPrincipal(new ClaimsIdentity()), Old, New, New);

        Assert.False(outcome.Succeeded);
    }

    // ---- forgot / reset ------------------------------------------------------------------

    [Fact]
    public async Task Request_ForAnUnknownAddress_SendsNothing_AndDoesNotThrow()
    {
        await _service.RequestResetAsync("niemand@example.org", PathFor);
        await _service.RequestResetAsync("   ", PathFor);

        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task Request_MailsOneLinkBuiltFromTheConfiguredAddress_AndKeepsItOutOfTheLog()
    {
        await UserAsync();

        await _service.RequestResetAsync(" Erika@Example.org ", PathFor);

        var mail = Assert.Single(_notifications.Sent);
        Assert.Equal("erika@example.org", mail.Recipient);
        Assert.Equal("email", mail.Channel);
        Assert.True(mail.RedactBody);
        Assert.Contains("href=\"https://club.example/Account/ResetPassword?email=", mail.Body, StringComparison.Ordinal);
        Assert.Contains("Erika Muster", mail.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLink_SetsANewPassword_Once()
    {
        var user = await UserAsync();
        await _service.RequestResetAsync(user.Email!, PathFor);
        var (email, token) = LinkParts(Assert.Single(_notifications.Sent));

        var first = await _service.ResetAsync(email, token, New, New);
        var second = await _service.ResetAsync(email, token, "Drittes3Passwort!", "Drittes3Passwort!");

        Assert.True(first.Succeeded, string.Join(" | ", first.Errors));
        Assert.True(await _users.CheckPasswordAsync(user, New));
        Assert.False(second.Succeeded);
        Assert.Equal([PasswordService.InvalidLinkMessage], second.Errors);
    }

    [Fact]
    public async Task TheLink_AlsoSetsAFirstPassword_ForAnAccountWithoutOne()
    {
        var user = await UserAsync("extern@example.org", password: null);
        await _service.RequestResetAsync(user.Email!, PathFor);
        var (email, token) = LinkParts(Assert.Single(_notifications.Sent));

        var outcome = await _service.ResetAsync(email, token, New, New);

        Assert.True(outcome.Succeeded, string.Join(" | ", outcome.Errors));
        Assert.True(await _users.CheckPasswordAsync(user, New));
    }

    [Theory]
    [InlineData("nicht-base64!!!")]
    [InlineData("")]
    [InlineData("YWJj")]
    public async Task Reset_GivesOneAnswerForABrokenToken_AndForAnUnknownAddress(string token)
    {
        await UserAsync();

        var broken = await _service.ResetAsync("erika@example.org", token, New, New);
        var unknown = await _service.ResetAsync("niemand@example.org", token, New, New);

        Assert.Equal([PasswordService.InvalidLinkMessage], broken.Errors);
        Assert.Equal(broken.Errors, unknown.Errors);
        Assert.True(await _users.CheckPasswordAsync((await _users.FindByEmailAsync("erika@example.org"))!, Old));
    }

    [Fact]
    public async Task Reset_RefusesAMismatch_BeforeTouchingTheToken()
    {
        var user = await UserAsync();
        await _service.RequestResetAsync(user.Email!, PathFor);
        var (email, token) = LinkParts(Assert.Single(_notifications.Sent));

        var mismatch = await _service.ResetAsync(email, token, New, New + "x");
        var later = await _service.ResetAsync(email, token, New, New);

        Assert.Equal([PasswordService.MismatchMessage], mismatch.Errors);
        Assert.True(later.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("club.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://club.example")]
    [InlineData("https://user:pw@club.example")]
    [InlineData("https://club.example/?next=//evil.example")]
    public async Task Request_SendsNothing_WithoutAUsablePublicAddress(string? configured)
    {
        await UserAsync();
        await _config.UpsertAsync("System", "PublicBaseUrl", configured ?? string.Empty, "");

        await _service.RequestResetAsync("erika@example.org", PathFor);

        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task Request_FallsBackToTheDeploymentSetting_WhenTheAdministrationHasNone()
    {
        await UserAsync();
        await _config.UpsertAsync("System", "PublicBaseUrl", string.Empty, "");
        _settings["PublicBaseUrl"] = "https://test.example";

        await _service.RequestResetAsync("erika@example.org", PathFor);

        Assert.Contains("href=\"https://test.example/Account/ResetPassword", Assert.Single(_notifications.Sent).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_PrefersTheAdministrationsAddress_OverTheDeploymentSetting()
    {
        await UserAsync();
        _settings["PublicBaseUrl"] = "https://test.example";

        await _service.RequestResetAsync("erika@example.org", PathFor);

        Assert.Contains("href=\"https://club.example/Account/ResetPassword", Assert.Single(_notifications.Sent).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_SwallowsAQueueFailure_AndAFullQueue_SoNoAccountIsRevealed()
    {
        await UserAsync();
        _notifications.Throw = true;
        await _service.RequestResetAsync("erika@example.org", PathFor);

        _notifications.Throw = false;
        _notifications.Full = true;
        await _service.RequestResetAsync("erika@example.org", PathFor);

        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task Request_TakesTheSameMinimumTime_ForAKnownAndAnUnknownAddress()
    {
        await UserAsync();
        var padded = new PasswordService(
            _users,
            _scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>(),
            _notifications,
            new MessageComposer(new SimpleTemplateRenderer(), new MailTemplateService(_config, new SimpleTemplateRenderer())),
            _config,
            _settings,
            NullLogger<PasswordService>.Instance)
        {
            MinimumRequestDuration = TimeSpan.FromMilliseconds(250)
        };

        var known = System.Diagnostics.Stopwatch.StartNew();
        await padded.RequestResetAsync("erika@example.org", PathFor);
        known.Stop();
        var unknown = System.Diagnostics.Stopwatch.StartNew();
        await padded.RequestResetAsync("niemand@example.org", PathFor);
        unknown.Stop();

        Assert.True(known.ElapsedMilliseconds >= 240, $"known took {known.ElapsedMilliseconds} ms");
        Assert.True(unknown.ElapsedMilliseconds >= 240, $"unknown took {unknown.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task TheBackgroundSender_DeliversQueuedMailsThroughTheNotificationService()
    {
        var delivered = new TaskCompletionSource<NotificationMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<INotificationService>(new DeliveryProbe(delivered));
        using var provider = services.BuildServiceProvider();
        var queue = new BackgroundMailQueue();
        using var sender = new BackgroundMailSender(queue, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundMailSender>.Instance);

        await sender.StartAsync(CancellationToken.None);
        Assert.True(queue.TryEnqueue(new NotificationMessage("a@example.org", "Betreff", "Text", "email")));
        var message = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await sender.StopAsync(CancellationToken.None);

        Assert.Equal("Betreff", message.Subject);
    }

    [Fact]
    public async Task TheQueue_KeepsOneWaitingMailPerCorrelationId_AndTakesItAgainOnceItIsRead()
    {
        var queue = new BackgroundMailQueue();
        NotificationMessage Reset(string user) => new("a@example.org", "Betreff", "Text", "email", CorrelationId: $"password-reset:{user}");

        for (var i = 0; i < 500; i++)
        {
            Assert.True(queue.TryEnqueue(Reset("1")));
        }

        Assert.True(queue.TryEnqueue(Reset("2")));

        using var cts = new CancellationTokenSource();
        var read = new List<string?>();
        await foreach (var message in queue.ReadAllAsync(cts.Token))
        {
            read.Add(message.CorrelationId);
            if (read.Count == 2)
            {
                break;
            }
        }

        Assert.Equal(["password-reset:1", "password-reset:2"], read);

        // Read means on its way; a new request for the same account is a new mail.
        Assert.True(queue.TryEnqueue(Reset("1")));
    }

    [Fact]
    public void AFullQueue_RefusesNewIds_AndDoesNotRememberThemAsWaiting()
    {
        var queue = new BackgroundMailQueue();
        for (var i = 0; i < 200; i++)
        {
            Assert.True(queue.TryEnqueue(new NotificationMessage("a@example.org", "B", "T", "email", CorrelationId: $"id:{i}")));
        }

        var refused = new NotificationMessage("a@example.org", "B", "T", "email", CorrelationId: "id:refused");
        Assert.False(queue.TryEnqueue(refused));
        // Still refused for the right reason (full), not swallowed as a duplicate.
        Assert.False(queue.TryEnqueue(refused));
    }

    [Fact]
    public void MailsWithoutAnId_AreNeverMergedAway()
    {
        var queue = new BackgroundMailQueue();
        Assert.True(queue.TryEnqueue(new NotificationMessage("a@example.org", "B", "T", "email")));
        Assert.True(queue.TryEnqueue(new NotificationMessage("a@example.org", "B", "T", "email")));
    }

    [Fact]
    public async Task Request_UsesTheAdministratorsText()
    {
        await UserAsync();
        var templates = new MailTemplateService(_config, new SimpleTemplateRenderer());
        await templates.SaveAsync(MailTemplateKeys.PasswordReset, "Dein neuer Zugang", "<p>Hier lang: <a href=\"{{ResetUrl}}\">Link</a></p>");

        await _service.RequestResetAsync("erika@example.org", PathFor);

        var mail = Assert.Single(_notifications.Sent);
        Assert.Equal("Dein neuer Zugang", mail.Subject);
        Assert.StartsWith("<p>Hier lang: <a href=\"https://club.example/", mail.Body, StringComparison.Ordinal);
    }

    // ---- notification log ----------------------------------------------------------------

    [Fact]
    public async Task ARedactedMail_NeverStoresItsBody()
    {
        var services = new ServiceCollection();
        var path = Path.Combine(Path.GetTempPath(), $"cg-notify-{Guid.NewGuid():N}.db");
        try
        {
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite($"Data Source={path}"));
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            var service = new NotificationService([new OkChannel()], db, NullLogger<NotificationService>.Instance);

            await service.NotifyAsync(new NotificationMessage("a@example.org", "Betreff", "https://secret.example/reset?token=abc", "ok") { RedactBody = true });
            await service.NotifyAsync(new NotificationMessage("a@example.org", "Normal", "Normaler Text", "ok"));

            var rows = await db.NotificationRecords.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
            Assert.Equal(NotificationService.RedactedBody, rows[0].Body);
            Assert.DoesNotContain("secret.example", rows[0].Body, StringComparison.Ordinal);
            Assert.Equal("Normaler Text", rows[1].Body);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private sealed class OkChannel : INotificationChannel
    {
        public string ChannelName => "ok";

        public Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
            => Task.FromResult(new NotificationResult(true, "ok", message.Recipient));
    }

    private sealed class CapturingQueue : IBackgroundMailQueue
    {
        public List<NotificationMessage> Sent { get; } = [];

        public bool Throw { get; set; }

        public bool Full { get; set; }

        public bool TryEnqueue(NotificationMessage message)
        {
            if (Throw)
            {
                throw new InvalidOperationException("queue broken");
            }

            if (Full)
            {
                return false;
            }

            Sent.Add(message);
            return true;
        }
    }

    private sealed class DeliveryProbe : INotificationService
    {
        private readonly TaskCompletionSource<NotificationMessage> _delivered;

        public DeliveryProbe(TaskCompletionSource<NotificationMessage> delivered) => _delivered = delivered;

        public Task<NotificationResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default)
        {
            _delivered.TrySetResult(message);
            return Task.FromResult(new NotificationResult(true, message.Channel, message.Recipient));
        }
    }
}
