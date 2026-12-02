using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// The login page says "Ungueltige Anmeldedaten." for every refusal. The log is the only place that
/// tells an unknown account, a wrong password, a lock, a second factor and an account without a local
/// password apart - which is what is needed when somebody cannot sign in and nothing else is known.
/// </summary>
public sealed class AccountLoginLoggingTests : IDisposable
{
    private const string Email = "erika@example.org";
    private const string Password = "Altes1Passwort!";

    private readonly SqliteConnection _connection = new("Filename=:memory:");
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly UserManager<ApplicationUser> _users;
    private readonly CapturingLogger _log = new();
    private readonly AccountFeatureService _service;

    public AccountLoginLoggingTests()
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
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
        _provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };

        _users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        // LoginAsync touches neither the notification service nor the composer.
        _service = new AccountFeatureService(
            _scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>(),
            _users,
            _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
            null!,
            null!,
            _log);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<ApplicationUser> UserAsync(string? password = Password, Action<ApplicationUser>? configure = null)
    {
        var user = new ApplicationUser { UserName = Email, Email = Email, FullName = "Erika Muster" };
        configure?.Invoke(user);
        var result = password is null ? await _users.CreateAsync(user) : await _users.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join(" | ", result.Errors.Select(e => e.Description)));
        return user;
    }

    [Fact]
    public async Task AnUnknownAddress_IsRefused_AndLoggedWithoutTheAddress()
    {
        var outcome = await _service.LoginAsync("nobody@example.org", Password);

        Assert.Equal(AccountLoginStatus.InvalidCredentials, outcome.Status);
        var line = Assert.Single(_log.Lines);
        Assert.Contains("kein Konto", line, StringComparison.Ordinal);
        Assert.DoesNotContain("nobody", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWrongPassword_IsLoggedAsSuch_WithTheAccountIdButNeitherAddressNorPassword()
    {
        var user = await UserAsync();

        var outcome = await _service.LoginAsync(Email, "Falsch1Passwort!");

        Assert.Equal(AccountLoginStatus.InvalidCredentials, outcome.Status);
        var line = Assert.Single(_log.Lines);
        Assert.Contains("falsches Passwort", line, StringComparison.Ordinal);
        Assert.Contains(user.Id, line, StringComparison.Ordinal);
        Assert.DoesNotContain("example.org", line, StringComparison.Ordinal);
        Assert.DoesNotContain("Falsch1Passwort!", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAccountWithoutALocalPassword_IsSaidSo()
    {
        await UserAsync(password: null);

        var outcome = await _service.LoginAsync(Email, Password);

        Assert.Equal(AccountLoginStatus.InvalidCredentials, outcome.Status);
        Assert.Contains("kein lokales Passwort", Assert.Single(_log.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALockedAccount_IsSaidSo_EvenWithTheRightPassword()
    {
        await UserAsync(configure: u =>
        {
            u.LockoutEnabled = true;
            u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1);
        });

        var outcome = await _service.LoginAsync(Email, Password);

        Assert.Equal(AccountLoginStatus.InvalidCredentials, outcome.Status);
        Assert.Contains("gesperrt", Assert.Single(_log.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAccountWithASecondFactor_IsSaidSo()
    {
        await UserAsync(configure: u =>
        {
            u.EmailConfirmed = true;
            u.TwoFactorEnabled = true;
        });

        var outcome = await _service.LoginAsync(Email, Password);

        Assert.Equal(AccountLoginStatus.InvalidCredentials, outcome.Status);
        Assert.Contains("Zwei-Faktor", Assert.Single(_log.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASuccessfulSignIn_LogsNoRefusal()
    {
        await UserAsync();

        var outcome = await _service.LoginAsync(" " + Email.ToUpperInvariant() + " ", Password);

        Assert.Equal(AccountLoginStatus.Success, outcome.Status);
        Assert.Empty(_log.Lines);
    }

    private sealed class CapturingLogger : ILogger<AccountFeatureService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception));
    }
}
