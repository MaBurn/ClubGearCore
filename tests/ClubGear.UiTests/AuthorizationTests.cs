using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Xunit;

namespace ClubGear.UiTests;

/// <summary>
/// The authorization boundary, driven through the browser: what an anonymous visitor and an account with
/// self-service rights only (a freshly registered member) must not reach, and that an administrator can.
/// </summary>
[Collection(UiHostCollection.Name)]
public sealed class AuthorizationTests : IDisposable
{
    /// <summary>Pages for members management and administration; none may open for a self-service account.</summary>
    private static readonly string[] ManagementPages =
    [
        "/Members",
        "/Admin/RolePermissions",
        "/Admin/MembershipTypes",
        "/Admin/MailTemplates",
        "/Admin/Navigation",
        "/Admin/ExternalLogin",
        "/PluginAdmin",
    ];

    private readonly UiHost _host;
    private readonly IWebDriver _driver = UiHost.NewDriver();

    public AuthorizationTests(UiHost host) => _host = host;

    public void Dispose() => _driver.Dispose();

    public static TheoryData<string> Pages()
    {
        var data = new TheoryData<string>();
        foreach (var page in ManagementPages)
        {
            data.Add(page);
        }

        return data;
    }

    private void Open(string path) => _driver.Navigate().GoToUrl(_host.BaseUrl + path);

    private bool IsAt(string segment) => _driver.Url.Contains(segment, StringComparison.Ordinal);

    private void SignIn(UiAccount account)
    {
        Open("/Account/Login");
        _driver.FindElement(By.Id("email")).SendKeys(account.Email);
        _driver.FindElement(By.Id("password")).SendKeys(account.Password);
        _driver.FindElement(By.CssSelector("form button[type=submit]")).Click();
        new WebDriverWait(_driver, TimeSpan.FromSeconds(10))
            .Until(d => !d.Url.Contains("/Account/Login", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void AnAnonymousVisitor_IsSentToTheLogin_FromEveryManagementPage(string path)
    {
        Open(path);

        Assert.True(IsAt("/Account/Login"), $"{path} ended at {_driver.Url}");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void AnAdministrator_CanOpenEveryManagementPage(string path)
    {
        SignIn(_host.Account);

        Open(path);

        Assert.False(IsAt("/Account/AccessDenied") || IsAt("/Account/Login"), $"{path} ended at {_driver.Url}");
        // An error page is not "opened": Mailtexte crashed on a missing view and still passed the check above.
        Assert.DoesNotContain("Es ist ein Fehler aufgetreten", _driver.PageSource, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("config", "Konfiguration")]
    [InlineData("maintenance", "Wartung")]
    [InlineData("logging", "Protokolle")]
    [InlineData("plugins", "Plugin-Funktionen")]
    public void TheFunctionsPage_ShowsOnlyTheRequestedFunction_UnderItsMenuName(string tab, string label)
    {
        SignIn(_host.Account);

        Open($"/Admin/Functions?tab={tab}");

        // The Administration menu has one entry per function; the page repeats none of them as tabs.
        Assert.Equal(label, _driver.FindElement(By.CssSelector("h1")).Text);
        Assert.Empty(_driver.FindElements(By.Id("adminTabs")));
        Assert.Single(_driver.FindElements(By.CssSelector("#adminContent > div")));
    }

    [Fact]
    public void TheConfigurationPage_ListsNoCredential_AndNoSettingTwice()
    {
        SignIn(_host.Account);

        Open("/Admin/Functions?tab=config");

        // The expert table lists only what no card manages: no password, nothing a card already edits.
        var names = _driver.FindElements(By.CssSelector("input[name=Name]")).Select(e => e.GetDomAttribute("value")).ToList();
        Assert.DoesNotContain("Password", names);
        Assert.DoesNotContain("ImapPassword", names);
        Assert.DoesNotContain("ClubName", names);
        Assert.DoesNotContain("MaintenanceMode", names);
    }

    [HostedOnlyTheory]
    [MemberData(nameof(Pages))]
    public void AMemberWithSelfServiceRightsOnly_IsDenied_OnEveryManagementPage(string path)
    {
        SignInAsNewMember();

        Open(path);

        Assert.True(IsAt("/Account/AccessDenied"), $"{path} ended at {_driver.Url}");
    }

    [HostedOnlyFact]
    public void AMemberWithSelfServiceRightsOnly_SeesNoManagementEntryInTheNavigation()
    {
        SignInAsNewMember();
        Open("/SelfService");

        var hrefs = _driver.FindElements(By.CssSelector("nav a[href]"))
            .Select(a => a.GetDomAttribute("href") ?? "")
            .ToList();

        Assert.NotEmpty(hrefs);
        Assert.DoesNotContain(hrefs, h => h.StartsWith("/Members", StringComparison.OrdinalIgnoreCase)
            || h.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase)
            || h.StartsWith("/PluginAdmin", StringComparison.OrdinalIgnoreCase));
    }

    [HostedOnlyFact]
    public void AMemberWithSelfServiceRightsOnly_IsRefusedByTheManagementApis()
    {
        SignInAsNewMember();

        // The browser carries the session cookie; fetch reports the status without navigating away.
        var statuses = (IList<object>?)((IJavaScriptExecutor)_driver).ExecuteAsyncScript(
            """
            const done = arguments[arguments.length - 1];
            Promise.all(['/api/member', '/api/config/Email', '/api/plugins/installed', '/api/admin/plugin-commands/panels']
                .map(u => fetch(u, { redirect: 'manual' }).then(r => u + ' ' + r.status)))
                .then(done);
            """);

        Assert.NotNull(statuses);
        Assert.All(statuses, s => Assert.EndsWith(" 403", (string)s, StringComparison.Ordinal));
    }

    private void SignInAsNewMember()
    {
        var account = new UiAccount($"ui.member.{Guid.NewGuid():N}@example.org", UiHost.NewPassword());
        UiHost.Register(_driver, _host.BaseUrl, account, "UI Member");
    }
}
