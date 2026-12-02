using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class MailTemplateServiceTests
{
    private static MailTemplateService Create(FakeConfig? config = null)
        => new(config ?? new FakeConfig(), new SimpleTemplateRenderer());

    [Fact]
    public async Task WithoutSavedText_TheDefaultsAreUsed_AndNothingIsMarkedCustomized()
    {
        var all = await Create().GetAllAsync();

        Assert.Equal(3, all.Count);
        Assert.All(all, view =>
        {
            Assert.False(view.IsCustomized);
            Assert.Equal(view.Definition.DefaultSubject, view.Subject);
            Assert.Equal(view.Definition.DefaultBody, view.Body);
        });
    }

    [Fact]
    public async Task ASavedText_ReplacesTheDefault_UntilItIsReset()
    {
        var service = Create();

        var saved = await service.SaveAsync(MailTemplateKeys.Welcome, "Hallo {{FullName}}!", "<p>Schön, dass du da bist, {{FullName}}.</p>");
        var rendered = await service.RenderAsync(MailTemplateKeys.Welcome, new Dictionary<string, string> { ["FullName"] = "Erika" });

        Assert.True(saved.Succeeded);
        Assert.Equal("Hallo Erika!", rendered.Subject);
        Assert.Equal("<p>Schön, dass du da bist, Erika.</p>", rendered.Body);
        Assert.True((await service.GetAllAsync()).Single(v => v.Definition.Key == MailTemplateKeys.Welcome).IsCustomized);

        await service.ResetAsync(MailTemplateKeys.Welcome);
        var back = await service.RenderAsync(MailTemplateKeys.Welcome, new Dictionary<string, string> { ["FullName"] = "Erika" });

        Assert.Equal("Willkommen bei ClubGear, Erika", back.Subject);
        Assert.False((await service.GetAllAsync()).Single(v => v.Definition.Key == MailTemplateKeys.Welcome).IsCustomized);
    }

    [Fact]
    public async Task PlaceholderValues_AreHtmlEncodedInTheBody_AndLoseLineBreaksInTheSubject()
    {
        var service = Create();
        await service.SaveAsync(MailTemplateKeys.Welcome, "Hallo {{FullName}}", "<p>{{FullName}}</p>");

        var rendered = await service.RenderAsync(
            MailTemplateKeys.Welcome,
            new Dictionary<string, string> { ["FullName"] = "<script>x</script>\r\nBcc: boss@example.org" });

        Assert.DoesNotContain("<script>", rendered.Body, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", rendered.Body, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', rendered.Subject);
        Assert.DoesNotContain('\r', rendered.Subject);
    }

    [Fact]
    public async Task TheResetLink_IsEncodedForAnHrefAttribute()
    {
        var rendered = await Create().RenderAsync(
            MailTemplateKeys.PasswordReset,
            new Dictionary<string, string> { ["FullName"] = "Erika", ["ResetUrl"] = "https://club.example/Account/ResetPassword?email=e%40x.org&token=abc" });

        Assert.Contains("href=\"https://club.example/Account/ResetPassword?email=e%40x.org&amp;token=abc\"", rendered.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "<p>x</p>")]
    [InlineData("Betreff", "")]
    [InlineData("Betreff {{Unbekannt}}", "<p>x</p>")]
    [InlineData("Betreff", "<p>{{Typo}}</p>")]
    public async Task SaveRefusesEmptyTexts_AndUnknownPlaceholders(string subject, string body)
    {
        var outcome = await Create().SaveAsync(MailTemplateKeys.Welcome, subject, body);

        Assert.False(outcome.Succeeded);
        Assert.NotEmpty(outcome.Errors);
    }

    [Fact]
    public async Task ThePasswordResetText_MustKeepItsLink()
    {
        var outcome = await Create().SaveAsync(MailTemplateKeys.PasswordReset, "Neues Passwort", "<p>Hallo {{FullName}}, bitte melde dich bei uns.</p>");

        Assert.False(outcome.Succeeded);
        Assert.Contains(outcome.Errors, e => e.Contains("ResetUrl", StringComparison.Ordinal));
        Assert.True((await Create().SaveAsync(MailTemplateKeys.PasswordReset, "Neues Passwort", "<a href=\"{{ resetUrl }}\">hier</a>")).Succeeded);
    }

    [Fact]
    public async Task SaveRefusesTooLongTexts_AndUnknownKeys()
    {
        var service = Create();

        Assert.False((await service.SaveAsync(MailTemplateKeys.Welcome, new string('x', MailTemplateService.MaxSubjectLength + 1), "<p>x</p>")).Succeeded);
        Assert.False((await service.SaveAsync(MailTemplateKeys.Welcome, "x", new string('x', MailTemplateService.MaxBodyLength + 1))).Succeeded);
        Assert.False((await service.SaveAsync("does.not.exist", "x", "y")).Succeeded);
        await Assert.ThrowsAsync<ArgumentException>(() => service.RenderAsync("does.not.exist", new Dictionary<string, string>()));
    }

    [Fact]
    public void EveryDefaultText_PassesItsOwnValidation()
    {
        foreach (var definition in MailTemplateService.Catalog)
        {
            Assert.Empty(MailTemplateService.Validate(definition, definition.DefaultSubject, definition.DefaultBody));
        }
    }

    internal sealed class FakeConfig : ISystemConfigService
    {
        private readonly Dictionary<(string, string), string> _values = new();

        public Task<string?> GetValueAsync(string section, string name, CancellationToken cancellationToken = default)
            => Task.FromResult(_values.TryGetValue((section, name), out var value) ? value : null);

        public Task UpsertAsync(string section, string name, string value, string description, CancellationToken cancellationToken = default)
        {
            _values[(section, name)] = value;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SystemConfigEntry>> GetAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SystemConfigEntry>> GetBySectionAsync(string section, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpsertManyAsync(IEnumerable<SystemConfigEntry> entries, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteByIdAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
