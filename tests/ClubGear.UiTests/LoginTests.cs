using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Xunit;

namespace ClubGear.UiTests;

/// <summary>
/// The login, driven through the real pages (user requirement 2026-12-02): a login that stopped working
/// on the test instance went unnoticed for days because nothing exercised it.
/// </summary>
[Collection(UiHostCollection.Name)]
public sealed class LoginTests : IDisposable
{
    private const string RefusalText = "Ungueltige Anmeldedaten.";

    private readonly UiHost _host;
    private readonly IWebDriver _driver = UiHost.NewDriver();

    public LoginTests(UiHost host) => _host = host;

    public void Dispose() => _driver.Dispose();

    private void SignIn(string email, string password)
    {
        _driver.Navigate().GoToUrl($"{_host.BaseUrl}/Account/Login");
        _driver.FindElement(By.Id("email")).SendKeys(email);
        _driver.FindElement(By.Id("password")).SendKeys(password);
        _driver.FindElement(By.CssSelector("form button[type=submit]")).Click();
    }

    private WebDriverWait Wait() => new(_driver, TimeSpan.FromSeconds(10));

    /// <summary>Where the browser is, for a failure message: the address and the start of the visible text.</summary>
    private string Where()
    {
        var text = _driver.FindElements(By.TagName("body")).FirstOrDefault()?.Text ?? "";
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return $"at {_driver.Url}: {(text.Length > 300 ? text[..300] : text)}";
    }

    /// <summary>Waits for text the page shows after a submit; the answer arrives after the click returns.</summary>
    private void WaitForText(string text)
    {
        try
        {
            Wait().Until(d => d.PageSource.Contains(text, StringComparison.Ordinal));
        }
        catch (WebDriverTimeoutException)
        {
            Assert.Fail($"\"{text}\" did not appear {Where()}");
        }
    }

    private void Click(By by) => Wait().Until(d =>
    {
        var element = d.FindElements(by).FirstOrDefault();
        if (element is { Displayed: true, Enabled: true })
        {
            element.Click();
            return true;
        }

        return false;
    });

    private void WaitForMembersArea()
    {
        try
        {
            Wait().Until(d => d.Url.Contains("/SelfService", StringComparison.Ordinal));
        }
        catch (WebDriverTimeoutException)
        {
            Assert.Fail($"Not signed in {Where()}");
        }
    }

    private void SignOut()
    {
        Click(By.Id("userDropdown"));
        Click(By.XPath("//form[contains(@action,'Logout')]//button"));
        // Signed out when the menu with the account is gone.
        Wait().Until(d => d.FindElements(By.Id("userDropdown")).Count == 0);
    }

    [Fact]
    public void SigningIn_WithTheRightPassword_LandsInTheMembersArea()
    {
        SignIn(_host.Account.Email, _host.Account.Password);

        WaitForMembersArea();
        Assert.DoesNotContain(RefusalText, _driver.PageSource, StringComparison.Ordinal);
        Assert.NotNull(_driver.FindElement(By.Id("userDropdown")));
    }

    [Fact]
    public void SigningIn_WithAWrongPassword_StaysOnTheLoginPageWithTheRefusal()
    {
        SignIn(_host.Account.Email, UiHost.NewPassword());

        WaitForText(RefusalText);
        Assert.True(_driver.Url.Contains("/Account/Login", StringComparison.Ordinal), Where());
        Assert.Empty(_driver.FindElements(By.Id("userDropdown")));
    }

    [Fact]
    public void SigningIn_WithAnUnknownAddress_LooksTheSameAsAWrongPassword()
    {
        SignIn($"nobody.{Guid.NewGuid():N}@example.org", UiHost.NewPassword());

        WaitForText(RefusalText);
        Assert.True(_driver.Url.Contains("/Account/Login", StringComparison.Ordinal), Where());
    }

    [Fact]
    public void SigningOut_EndsTheSession()
    {
        SignIn(_host.Account.Email, _host.Account.Password);
        WaitForMembersArea();

        SignOut();
        _driver.Navigate().GoToUrl($"{_host.BaseUrl}/SelfService");

        Assert.True(_driver.Url.Contains("/Account/Login", StringComparison.Ordinal), Where());
        Assert.Empty(_driver.FindElements(By.Id("userDropdown")));
    }

    [Fact]
    public void ThePasswordForgottenPage_IsReachableFromTheLoginPage_AndAnswersTheSameForAnyAddress()
    {
        _driver.Navigate().GoToUrl($"{_host.BaseUrl}/Account/Login");
        Click(By.LinkText("Passwort vergessen?"));
        Wait().Until(d => d.Url.Contains("/Account/ForgotPassword", StringComparison.Ordinal));

        _driver.FindElement(By.Id("email")).SendKeys($"nobody.{Guid.NewGuid():N}@example.org");
        _driver.FindElement(By.CssSelector("form button[type=submit]")).Click();

        WaitForText("Wenn zu dieser E-Mail-Adresse ein Konto existiert");
    }

    [HostedOnlyFact]
    public void ChangingThePassword_ReplacesTheOldOne()
    {
        // An account of its own, so the shared administrator account keeps its password.
        var account = new UiAccount($"ui.member.{Guid.NewGuid():N}@example.org", UiHost.NewPassword());
        var fresh = UiHost.NewPassword();
        UiHost.Register(_driver, _host.BaseUrl, account, "UI Member");

        _driver.Navigate().GoToUrl($"{_host.BaseUrl}/Account/ChangePassword");
        _driver.FindElement(By.Id("currentPassword")).SendKeys(account.Password);
        _driver.FindElement(By.Id("password")).SendKeys(fresh);
        _driver.FindElement(By.Id("confirmPassword")).SendKeys(fresh);
        _driver.FindElement(By.CssSelector("form button.btn-primary")).Click();
        WaitForText("alert-success");

        SignOut();
        SignIn(account.Email, account.Password);
        WaitForText(RefusalText);

        SignIn(account.Email, fresh);
        WaitForMembersArea();
    }
}
