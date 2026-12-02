using ClubGear.Controllers.Api;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// The administration page used to send the SMTP and IMAP passwords to the browser in plain text. A
/// credential is now only reported as set, and saving an empty field keeps the stored one.
/// </summary>
public sealed class ConfigSecretsTests
{
    private readonly Store _store = new();
    private readonly ConfigController _controller;

    public ConfigSecretsTests()
    {
        _store.Entries.Add(new SystemConfigEntry { Id = 1, Section = "Email", Name = "Password", Value = "geheim" });
        _store.Entries.Add(new SystemConfigEntry { Id = 2, Section = "Email", Name = "Host", Value = "smtp.example.org" });
        _controller = new ConfigController(_store);
    }

    [Theory]
    [InlineData("Email", "Password", true)]
    [InlineData("email", "imappassword", true)]
    [InlineData("Email", "Host", false)]
    [InlineData("Club", "Password", false)]
    public void OnlyTheCredentialsAreSecret(string section, string name, bool expected)
        => Assert.Equal(expected, ConfigSecrets.IsSecret(section, name));

    [Fact]
    public async Task ReadingACredential_NeverReturnsItsValue_ButSaysItIsSet()
    {
        var body = Json(await _controller.GetByName("Password", "Email"));

        Assert.Equal(string.Empty, body["value"]);
        Assert.Equal(true, body["isSet"]);
        Assert.DoesNotContain("geheim", string.Join('|', body.Values), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadingAnOrdinarySetting_ReturnsItsValue()
    {
        var body = Json(await _controller.GetByName("Host", "Email"));

        Assert.Equal("smtp.example.org", body["value"]);
        Assert.Equal(false, body["isSet"]);
    }

    [Fact]
    public async Task SavingAnEmptyCredential_KeepsTheStoredOne()
    {
        await _controller.Upsert(new ConfigController.ConfigUpsertRequest { Section = "Email", Name = "Password", Value = "" }, default);

        Assert.Equal("geheim", _store.Entries.Single(e => e.Name == "Password").Value);
    }

    [Fact]
    public async Task SavingANewCredential_ReplacesTheStoredOne()
    {
        await _controller.Upsert(new ConfigController.ConfigUpsertRequest { Section = "Email", Name = "Password", Value = "neu" }, default);

        Assert.Equal("neu", _store.Entries.Single(e => e.Name == "Password").Value);
    }

    private static Dictionary<string, object?> Json(IActionResult result)
    {
        var value = Assert.IsType<OkObjectResult>(result).Value!;
        return value.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(value));
    }

    private sealed class Store : ISystemConfigService
    {
        public List<SystemConfigEntry> Entries { get; } = new();

        public Task<IReadOnlyList<SystemConfigEntry>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SystemConfigEntry>>(Entries.ToList());

        public Task UpsertAsync(string section, string name, string value, string description, CancellationToken cancellationToken = default)
        {
            var entry = Entries.FirstOrDefault(e => e.Section == section && e.Name == name);
            if (entry is null)
            {
                Entries.Add(new SystemConfigEntry { Section = section, Name = name, Value = value, Description = description });
            }
            else
            {
                entry.Value = value;
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SystemConfigEntry>> GetBySectionAsync(string section, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string?> GetValueAsync(string section, string name, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpsertManyAsync(IEnumerable<SystemConfigEntry> entries, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteByIdAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
