using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Xunit;

namespace ClubGear.UiTests;

/// <summary>Credentials of the account the scenarios sign in with.</summary>
public sealed record UiAccount(string Email, string Password);

/// <summary>
/// The host under test. With <c>CLUBGEAR_UI_URL</c> set it is that instance (for example the deployed
/// test instance) and the account comes from <c>CLUBGEAR_UI_FULL_EMAIL</c> / <c>CLUBGEAR_UI_FULL_PASSWORD</c>.
/// Without it a host is started on a free port and a throwaway SQLite database, and the first account
/// is registered through the browser (which makes it the administrator).
/// </summary>
public sealed class UiHost : IAsyncLifetime
{
    public const string UrlVariable = "CLUBGEAR_UI_URL";

    private Process? _process;
    private string? _scratch;

    public static bool IsExternal => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(UrlVariable));

    public string BaseUrl { get; private set; } = "";

    public UiAccount Account { get; private set; } = new("", "");

    public async Task InitializeAsync()
    {
        if (IsExternal)
        {
            BaseUrl = Environment.GetEnvironmentVariable(UrlVariable)!.TrimEnd('/');
            Account = new UiAccount(
                Required("CLUBGEAR_UI_FULL_EMAIL"),
                Required("CLUBGEAR_UI_FULL_PASSWORD"));
            return;
        }

        _scratch = Path.Combine(Path.GetTempPath(), $"clubgear-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_scratch);
        var port = FreePort();
        BaseUrl = $"http://127.0.0.1:{port}";

        var start = new ProcessStartInfo("dotnet", $"\"{HostAssembly()}\"")
        {
            WorkingDirectory = Path.GetDirectoryName(HostAssembly())!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = BaseUrl;
        start.Environment["ConnectionStrings__DefaultConnection"] = $"Data Source={Path.Combine(_scratch, "ui.db")}";
        start.Environment["Email__PickupDirectory"] = Path.Combine(_scratch, "mail");
        start.Environment["FileStorage__RootPath"] = Path.Combine(_scratch, "files");
        start.Environment["Logging__LogLevel__Microsoft.EntityFrameworkCore"] = "Warning";
        _process = Process.Start(start) ?? throw new InvalidOperationException("The host did not start.");
        // Drain the pipes so a chatty host never blocks on a full buffer.
        _process.OutputDataReceived += (_, _) => { };
        _process.ErrorDataReceived += (_, _) => { };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        await WaitUntilReadyAsync();

        // The first account becomes the administrator: the "real account" of every scenario.
        Account = new UiAccount($"ui.admin.{Guid.NewGuid():N}@example.org", NewPassword());
        using var driver = NewDriver();
        Register(driver, BaseUrl, Account, "UI Admin");
    }

    public Task DisposeAsync()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(5000);
            }
        }
        finally
        {
            _process?.Dispose();
            if (_scratch is not null)
            {
                try { Directory.Delete(_scratch, recursive: true); } catch (IOException) { /* a file still locked: leave it in temp */ }
            }
        }

        return Task.CompletedTask;
    }

    public static string NewPassword() => $"Ui{Guid.NewGuid():N}"[..14] + "!a1";

    public static IWebDriver NewDriver()
    {
        var options = new ChromeOptions();
        options.AddArguments("--headless=new", "--no-sandbox", "--disable-dev-shm-usage", "--window-size=1280,900");
        // Selenium Manager finds (or downloads) a matching driver; CHROME_BIN points at a specific browser.
        var chrome = Environment.GetEnvironmentVariable("CHROME_BIN");
        if (!string.IsNullOrWhiteSpace(chrome))
        {
            options.BinaryLocation = chrome;
        }

        var driver = new ChromeDriver(options);
        // No implicit wait: every wait is explicit, so an element that must be absent is checked at once.
        driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);
        return driver;
    }

    public static void Register(IWebDriver driver, string baseUrl, UiAccount account, string fullName)
    {
        driver.Navigate().GoToUrl($"{baseUrl}/Account/Register");
        driver.FindElement(By.Id("fullName")).SendKeys(fullName);
        driver.FindElement(By.Id("email")).SendKeys(account.Email);
        driver.FindElement(By.Id("password")).SendKeys(account.Password);
        driver.FindElement(By.CssSelector("form button[type=submit]")).Click();
        // The redirect arrives after the click returns.
        new OpenQA.Selenium.Support.UI.WebDriverWait(driver, TimeSpan.FromSeconds(10))
            .Until(d => !d.Url.Contains("/Account/Register", StringComparison.Ordinal));
    }

    private static string Required(string name)
        => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{name} must be set when {UrlVariable} is set.");

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>The built host: <c>bin/&lt;configuration&gt;/net10.0/ClubGear.dll</c> beside this project's output.</summary>
    private static string HostAssembly()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "ClubGear.csproj")))
        {
            current = current.Parent;
        }

        if (current is null)
        {
            throw new InvalidOperationException("ClubGear.csproj was not found above the test output.");
        }

        var configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            ? "Release"
            : "Debug";
        var path = Path.Combine(current.FullName, "bin", configuration, "net10.0", "ClubGear.dll");
        return File.Exists(path) ? path : throw new FileNotFoundException("The host is not built.", path);
    }

    private async Task WaitUntilReadyAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            if (_process!.HasExited)
            {
                throw new InvalidOperationException($"The host exited with code {_process.ExitCode} before it answered.");
            }

            try
            {
                using var response = await http.GetAsync($"{BaseUrl}/Account/Login");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // not listening yet
            }
            catch (TaskCanceledException)
            {
                // answered too slowly; try again
            }

            await Task.Delay(500);
        }

        throw new TimeoutException("The host did not answer within 60 seconds.");
    }
}

[CollectionDefinition(Name)]
public sealed class UiHostCollection : ICollectionFixture<UiHost>
{
    public const string Name = "ui-host";
}

/// <summary>A fact that only runs against a host this project started: it creates accounts and changes passwords.</summary>
public sealed class HostedOnlyFactAttribute : FactAttribute
{
    public HostedOnlyFactAttribute()
    {
        if (UiHost.IsExternal)
        {
            Skip = $"Creates accounts; runs only against the host this project starts (unset {UiHost.UrlVariable}).";
        }
    }
}

/// <summary>A theory that only runs against a host this project started (see <see cref="HostedOnlyFactAttribute"/>).</summary>
public sealed class HostedOnlyTheoryAttribute : TheoryAttribute
{
    public HostedOnlyTheoryAttribute()
    {
        if (UiHost.IsExternal)
        {
            Skip = $"Creates accounts; runs only against the host this project starts (unset {UiHost.UrlVariable}).";
        }
    }
}
