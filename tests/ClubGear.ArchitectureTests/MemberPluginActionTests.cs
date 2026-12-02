using System.Security.Claims;
using ClubGear.Controllers.Api;
using ClubGear.Models;
using ClubGear.Models.MemberActions;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MemberPluginActionRequestModel = ClubGear.Models.MemberActions.PluginMemberActionRequest;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class MemberPluginActionTests
{
    [Fact]
    public async Task ExecutePluginAction_ReturnsOk_WhenPluginActionSucceeds()
    {
        var slotService = new FakeMemberPluginSlotService
        {
            ActionResult = new PluginMemberActionResult(true, "executed", "Aktion erfolgreich ausgefuehrt.")
        };

        var sut = new MemberApiController(new FakeMemberFeatureService(), slotService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = BuildUser()
                }
            }
        };

        var response = await sut.ExecutePluginAction(new MemberPluginActionRequestModel("plugin.runtime.a", "sync-a", 1));

        var ok = Assert.IsType<OkObjectResult>(response);
        var payload = Assert.IsType<PluginMemberActionResult>(ok.Value);
        Assert.True(payload.Success);
        Assert.Equal("sync-a", slotService.LastRequest!.ActionKey);
    }

    [Fact]
    public async Task ExecutePluginAction_Returns403_WhenPluginActionIsForbidden()
    {
        var sut = new MemberApiController(
            new FakeMemberFeatureService(),
            new FakeMemberPluginSlotService
            {
                ActionResult = new PluginMemberActionResult(false, "forbidden", "Zugriff verweigert.")
            })
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = BuildUser()
                }
            }
        };

        var response = await sut.ExecutePluginAction(new MemberPluginActionRequestModel("plugin.runtime.a", "sync-a", 1));

        var objectResult = Assert.IsType<ObjectResult>(response);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public void MemberViews_RenderPluginSlotPartials_AndPluginActionHook()
    {
        var detailsContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "Details.cshtml"));
        var editContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "Edit.cshtml"));
        var headerContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "_HeaderActions.cshtml"));
        var modalContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "_PluginActionModal.cshtml"));
        var slotPartialContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "_PluginSlots.cshtml"));
        var siteScriptContent = File.ReadAllText(GetProjectFilePath("wwwroot", "js", "site.js"));

        Assert.Contains("<partial name=\"_HeaderActions\" model=\"Model\" />", detailsContent, StringComparison.Ordinal);
        Assert.Contains("<partial name=\"_PluginSlots\" model=\"pluginSlots\" />", detailsContent, StringComparison.Ordinal);
        Assert.Contains("<partial name=\"_PluginSlots\" model=\"pluginSlots\" />", editContent, StringComparison.Ordinal);
        Assert.Contains("<partial name=\"_PluginActionModal\" model=\"pluginSlots\" />", editContent, StringComparison.Ordinal);
        Assert.DoesNotContain("<partial name=\"_HeaderActions\" model=\"Model\" />", editContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-member-action", headerContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-action-schema", slotPartialContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-slot=\"card-actions\"", slotPartialContent, StringComparison.Ordinal);
        Assert.Contains("member-plugin-action-modal", modalContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-action-endpoint", modalContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-action-field", modalContent, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", modalContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fieldErrors", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("bootstrap.Modal", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("getModalInstance()?.show()", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("fetch(endpoint", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("if (memberId)", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-slot=\"detail-cards\"", slotPartialContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-slot=\"edit-tabs\"", slotPartialContent, StringComparison.Ordinal);
        Assert.Contains("data-plugin-slot=\"edit-cards\"", slotPartialContent, StringComparison.Ordinal);
    }

    [Fact]
    public void MemberActionTexts_UseRealUmlauts()
    {
        var siteScriptContent = File.ReadAllText(GetProjectFilePath("wwwroot", "js", "site.js"));
        var modalContent = File.ReadAllText(GetProjectFilePath("Views", "Members", "_PluginActionModal.cshtml"));

        foreach (var ascii in new[] { "Ausfuehren", "waehlen", "Schliessen", "geoeffnet" })
        {
            Assert.DoesNotContain(ascii, siteScriptContent, StringComparison.Ordinal);
            Assert.DoesNotContain(ascii, modalContent, StringComparison.Ordinal);
        }

        Assert.Contains("|| 'Ausführen'", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("Bitte wählen", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Schließen\"", modalContent, StringComparison.Ordinal);
        Assert.Contains(">Ausführen</button>", modalContent, StringComparison.Ordinal);
    }

    [Fact]
    public void MemberActionModal_MasksSecretFields_AndNeverPrefillsSecretOrFileFields()
    {
        var siteScriptContent = File.ReadAllText(GetProjectFilePath("wwwroot", "js", "site.js"));

        // Secret renders as a password input, not as plain text.
        Assert.Contains("var textType = field.inputType === 'Secret' ? 'password' : 'text';", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("type=\"' + textType + '\"", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"new-password\"", siteScriptContent, StringComparison.Ordinal);

        // Neither the schema default nor a preset argument reaches a Secret or File field.
        Assert.Contains("return field.inputType === 'Secret' || field.inputType === 'File';", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("var defaultValueAttr = !isNeverPrefilled(field) && hasValue(field.defaultValue)", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("schema || []).filter(isNeverPrefilled)", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("if (neverPrefilled.has(key)) {", siteScriptContent, StringComparison.Ordinal);
        Assert.Contains("applyPresetArguments(fields, parseActionArguments(button), schema);", siteScriptContent, StringComparison.Ordinal);

        // Values are set as DOM properties, never through innerHTML.
        Assert.Contains("control.value = presetArguments[key] ?? '';", siteScriptContent, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML = presetArguments", siteScriptContent, StringComparison.Ordinal);
    }

    // Bootstrap's modal-dialog-scrollable only scrolls the body when header, body and footer are direct
    // children of .modal-content; a form wedged in between cut off the submit button on tall plugin forms.
    [Theory]
    [InlineData("data-plugin-action-form", "Views", "Members", "_PluginActionModal.cshtml")]
    [InlineData("data-plugin-page-action-form", "Views", "PluginPage", "_PluginPageActionModal.cshtml")]
    [InlineData("data-plugin-command-form", "Views", "Admin", "Functions.cshtml")]
    public void ScrollablePluginFormModals_FormIsTheModalContent(string formAttribute, params string[] path)
    {
        var content = File.ReadAllText(GetProjectFilePath(path));

        Assert.Contains($"<form class=\"modal-content\" {formAttribute}>", content, StringComparison.Ordinal);
    }

    private static ClaimsPrincipal BuildUser()
        => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "api-tester")], "TestAuth"));

    private static string GetProjectFilePath(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var csprojPath = Path.Combine(current.FullName, "ClubGear.csproj");
            if (File.Exists(csprojPath))
            {
                return Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Projektwurzel mit ClubGear.csproj wurde nicht gefunden.");
    }

    private sealed class FakeMemberPluginSlotService : IMemberPluginSlotService
    {
        public PluginMemberActionResult ActionResult { get; set; } = new(false, "not-configured", "Kein Ergebnis konfiguriert.");

        public MemberPluginActionRequestModel? LastRequest { get; private set; }

        public Task<MemberPluginSlotSnapshot> GetSlotsAsync(Member member, ClaimsPrincipal user, CancellationToken cancellationToken = default)
            => Task.FromResult(MemberPluginSlotSnapshot.Empty);

        public Task<PluginMemberActionResult> ExecuteActionAsync(MemberPluginActionRequestModel request, ClaimsPrincipal user, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(ActionResult);
        }
    }

    private sealed class FakeMemberFeatureService : IMemberFeatureService
    {
        public Task<IReadOnlyList<Member>> GetListAsync(string? search = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(Array.Empty<Member>());

        public Task<IReadOnlyList<Member>> GetInactiveAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(Array.Empty<Member>());

        public Task<Member?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Member?>(null);

        public Task CreateAsync(Member member, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> UpdateAsync(Member member, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> VerifyAsync(int id, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MemberMutationStatus> DeleteAsync(int id, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<int> BulkDeleteAsync(IReadOnlyCollection<int> ids, string? actor, bool hasManagePermission, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<MembersImportResult> ImportCsvAsync(Stream csvStream, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
