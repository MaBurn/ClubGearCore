using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ClubGear.Controllers;
using ClubGear.Controllers.Api;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginPageControllerTests
{
    // ----------------------------------------------------------------
    // MVC controller tests
    // ----------------------------------------------------------------

    [Fact]
    public async Task Index_ReturnsView_WithRows()
    {
        var definition = BuildDefinition();
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { ["Id"] = "1", ["Name"] = "Alpha" }
        ];

        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(definition),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(rows)
        };

        using var controller = CreateMvcController(service, "page.read");
        var result = await controller.Index("test.module", "test.page");

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public async Task Index_ReturnsForbid_WhenServiceForbids()
    {
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Forbidden()
        };

        using var controller = CreateMvcController(service);
        var result = await controller.Index("test.module", "test.page");

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Index_ReturnsNotFound_WhenServiceReturnsNotFound()
    {
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.NotFound()
        };

        using var controller = CreateMvcController(service);
        var result = await controller.Index("test.module", "test.page");

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Detail_ReturnsView_WhenRowFound()
    {
        var definition = BuildDefinition();
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { ["Id"] = "42", ["Name"] = "Test Item" }
        ];

        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(definition),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(rows)
        };

        using var controller = CreateMvcController(service, "page.read");
        var result = await controller.Detail("test.module", "test.page", "42");

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public async Task Detail_ReturnsNotFound_WhenNoRows()
    {
        var definition = BuildDefinition();
        IReadOnlyList<IReadOnlyDictionary<string, string?>> emptyRows = Array.Empty<IReadOnlyDictionary<string, string?>>();

        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(definition),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(emptyRows)
        };

        using var controller = CreateMvcController(service, "page.read");
        var result = await controller.Detail("test.module", "test.page", "999");

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public void IndexView_SupportsRowScopedCommandsWithPresetArguments()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        // The AvailableCommands rule lives in PluginPageRenderRules (unit-tested there), not inline.
        Assert.Contains("PluginPageRenderRules.ParseAvailableCommands(row)", content, StringComparison.Ordinal);
        Assert.DoesNotContain("row.TryGetValue(\"AvailableCommands\"", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRowKeys.CommandArguments", content, StringComparison.Ordinal);
        Assert.Contains("data-command-arguments", content, StringComparison.Ordinal);
    }

    [Fact]
    public void DetailView_SupportsRowScopedCommandsWithPresetArguments()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Detail.cshtml"));

        // The AvailableCommands rule lives in PluginPageRenderRules (unit-tested there), not inline.
        Assert.Contains("PluginPageRenderRules.ParseAvailableCommands(row)", content, StringComparison.Ordinal);
        Assert.DoesNotContain("row.TryGetValue(\"AvailableCommands\"", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRowKeys.CommandArguments", content, StringComparison.Ordinal);
        Assert.Contains("data-command-arguments", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_RendersOneVisibleDetailLinkPerRow_AndNoEyebrow()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.DoesNotContain("Plugin-Ansicht", content, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(content, "data-detail-link"));
        Assert.DoesNotContain("display:none", content, StringComparison.Ordinal);
        Assert.Contains("@if (hasDetailLink)", content, StringComparison.Ordinal);
        // The link sits before the command loop, not inside it.
        Assert.True(content.IndexOf("data-detail-link", StringComparison.Ordinal)
            < content.IndexOf("@foreach (var cmd in visibleRowCommands)", StringComparison.Ordinal));
        Assert.Contains("var hasActionsColumn = rowCommands.Count > 0 || rows.Any(", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionModalView_UsesRealUmlauts()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("Ausführen", content, StringComparison.Ordinal);
        Assert.Contains("Bitte wählen", content, StringComparison.Ordinal);
        Assert.Contains("Schließen", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Ausfuehren", content, StringComparison.Ordinal);
        Assert.DoesNotContain("waehlen", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Schliessen", content, StringComparison.Ordinal);
        Assert.DoesNotContain("pruefe", content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Index.cshtml", 5)]
    [InlineData("Detail.cshtml", 1)]
    public void PageViews_EmitTheResolvedConfirmation_AttributeEncoded_OnEveryCommandButton(string view, int buttons)
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", view));

        // Every triggerable surface (hero, group dropdown, row button, inline row form, inline fallback
        // button; Detail row button) carries it.
        Assert.Equal(buttons, CountOf(content, "data-command-confirm=\"@"));
        Assert.Equal(buttons, CountOf(content, "data-command-confirm-title=\"@"));
        Assert.Equal(buttons, CountOf(content, "data-command-confirm-label=\"@"));
        Assert.Equal(buttons, CountOf(content, "data-command-destructive=\"@("));
        Assert.Equal(buttons, CountOf(content, "Confirmation?.IsDestructive == true ? \"true\" : null)\""));
        Assert.Contains("PluginPageRenderRules.ResolveConfirmation(confirmation.Message, row, ", content, StringComparison.Ordinal);
        Assert.Contains("btn-outline-danger", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_ResolvesGroupDropdownPlaceholders_FromTheHeaderRow()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("data-command-confirm=\"@ConfirmText(cmd, null, null)\"", content, StringComparison.Ordinal);
        Assert.Contains("data-command-confirm=\"@ConfirmText(cmd, headerRow, headerArguments)\"", content, StringComparison.Ordinal);
        Assert.Contains("data-command-confirm=\"@ConfirmText(cmd, row, commandArguments)\"", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionModalView_ConfirmsInABootstrapDialog_WithFocusOnCancel_AndPlainText()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("id=\"pluginPageConfirmModal\"", content, StringComparison.Ordinal);
        Assert.Contains("data-plugin-page-confirm-cancel>Abbrechen</button>", content, StringComparison.Ordinal);
        Assert.Contains("addEventListener('shown.bs.modal'", content, StringComparison.Ordinal);
        Assert.Contains("querySelector('[data-plugin-page-confirm-cancel]')?.focus()", content, StringComparison.Ordinal);
        Assert.Contains("querySelector('[data-plugin-page-confirm-message]').textContent = message;", content, StringComparison.Ordinal);
        Assert.Contains("okButton.textContent = button.getAttribute('data-command-confirm-label') || label;", content, StringComparison.Ordinal);
        Assert.Contains("okButton.classList.toggle('btn-danger', destructive);", content, StringComparison.Ordinal);
        Assert.DoesNotContain("window.confirm", content, StringComparison.Ordinal);
        // The only innerHTML-like sink is the escaped field markup; message, confirm text and
        // prefilled values never reach markup.
        Assert.DoesNotContain(".innerHTML", content, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(content, "insertAdjacentHTML("));
        Assert.Contains("container.insertAdjacentHTML('beforeend', fieldMarkup(field));", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionModalView_PrefillsFromArgumentsThenDefault_NeverSecretOrFile_AsDomValues()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("function renderField(container, field, value) {", content, StringComparison.Ordinal);
        Assert.Contains("schema.forEach(field => renderField(actionFields, field, presetValue(field, presets)));", content, StringComparison.Ordinal);
        Assert.Contains(": field.defaultValue;", content, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(content, "field.inputType === 'Secret' || field.inputType === 'File'"));
        Assert.Contains("control.value = value;", content, StringComparison.Ordinal);
        Assert.Contains("control.checked = String(value).toLowerCase() === 'true';", content, StringComparison.Ordinal);
        Assert.Contains("field.inputType === 'Secret' ? 'password' : 'text'", content, StringComparison.Ordinal);
        Assert.DoesNotContain("escapeHtml(field.defaultValue)", content, StringComparison.Ordinal);
        Assert.DoesNotContain("${escapeHtml(value)}", content, StringComparison.Ordinal);
        Assert.Contains("function applyFieldErrors(container, fieldErrors) {", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionModalView_KeepsTheSuccessMessageAcrossTheReload_InAStatusRegion()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("const flashKey = 'cg.pluginPage.flash';", content, StringComparison.Ordinal);
        Assert.Contains("const defaultSuccessMessage = 'Aktion ausgeführt.';", content, StringComparison.Ordinal);
        Assert.Contains("role=\"status\"", content, StringComparison.Ordinal);
        Assert.Contains("window.sessionStorage.setItem(flashKey, JSON.stringify({", content, StringComparison.Ordinal);
        Assert.Contains("path: window.location.pathname,", content, StringComparison.Ordinal);
        Assert.Contains("window.sessionStorage.removeItem(flashKey);", content, StringComparison.Ordinal);
        Assert.Contains("flash.path !== window.location.pathname", content, StringComparison.Ordinal);
        Assert.Contains("flashMessage.textContent = message;", content, StringComparison.Ordinal);
        Assert.Contains("?.focus();", content, StringComparison.Ordinal);
        // Write before reload; a file result shows the message without reloading.
        Assert.True(content.IndexOf("setItem(flashKey", StringComparison.Ordinal)
            < content.IndexOf("window.location.reload()", StringComparison.Ordinal));
        Assert.Contains("""
                if (tryDownloadResultFile(result)) {
                    showStatus(message);
                    return;
                }
""".Replace("\r\n", "\n"), content.Replace("\r\n", "\n"), StringComparison.Ordinal);
        // One submit path for the modal, buttons without a form and the inline create row.
        Assert.Equal(1, CountOf(content, "fetch(commandEndpoint"));
        Assert.Equal(3, CountOf(content, "await submitCommand({"));
    }

    [Fact]
    public void IndexView_PickerLocksLockedColumns_AndSavesTheFullColumnOrder()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("PluginPageRenderRules.ResolveColumns(definition, columnPreference, groupRows, inlineFieldColumns)", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRenderRules.IsWanted(col, columnPreference)", content, StringComparison.Ordinal);
        Assert.Contains("var disabledAttr = col.Locked ? \"disabled\" : null;", content, StringComparison.Ordinal);
        Assert.Contains("disabled=\"@disabledAttr\"", content, StringComparison.Ordinal);
        Assert.Contains("const columnOrder = toggles.map(input => input.value);", content, StringComparison.Ordinal);
        Assert.Contains("columnOrder\n", content.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.DoesNotContain("unionVisibleColumns", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_PickerReordersWithoutDrag_AppliesAndResets()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml")).Replace("\r\n", "\n");

        Assert.Contains(">Übernehmen</button>", content, StringComparison.Ordinal);
        Assert.Contains(">Standard wiederherstellen</button>", content, StringComparison.Ordinal);
        Assert.Contains("save({ reset: true });", content, StringComparison.Ordinal);
        Assert.Contains("data-plugin-column-move=\"up\"", content, StringComparison.Ordinal);
        Assert.Contains("data-plugin-column-move=\"down\"", content, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@($\"{col.Label} nach oben\")\"", content, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@($\"{col.Label} nach unten\")\"", content, StringComparison.Ordinal);
        Assert.Contains("move.focus();", content, StringComparison.Ordinal);
        Assert.Contains("aria-live=\"polite\"", content, StringComparison.Ordinal);
        // Plugin labels reach the live region as text only.
        Assert.Contains("status.textContent =", content, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML", content, StringComparison.Ordinal);
        // Toggling alone no longer saves; "Übernehmen" does.
        Assert.DoesNotContain("picker.addEventListener('change'", content, StringComparison.Ordinal);
        // Locked columns are reorderable: the move buttons are not conditional on Locked.
        Assert.DoesNotContain("@if (!col.Locked)", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApiController_SetColumnPreferences_StoresOnlyForTheSignedInUser()
    {
        var preferences = new RecordingColumnPreferences();
        var controller = CreateApiController(new StubPageService(), preferences, userId: "user-1");

        var result = await controller.SetColumnPreferences(
            new PluginPageColumnPreferenceRequest("mod", "page", ["Name"], ["Id", "Name"]));

        Assert.IsType<OkResult>(result);
        var call = Assert.Single(preferences.Calls);
        Assert.Equal(("user-1", "mod", "page"), (call.UserId, call.ModuleId, call.PageKey));
        Assert.Equal(["Name"], call.Hidden);
        Assert.Equal(["Id", "Name"], call.Order!);
    }

    public static TheoryData<string, string> InvalidPreferenceTargets => new()
    {
        { "", "page" },
        { "mod", " " },
        { new string('m', 201), "page" },
        { "mod", new string('p', 201) },
    };

    [Theory]
    [MemberData(nameof(InvalidPreferenceTargets))]
    public async Task ApiController_SetColumnPreferences_RejectsMissingOrOverlongKeys(string moduleId, string pageKey)
    {
        var preferences = new RecordingColumnPreferences();
        var controller = CreateApiController(new StubPageService(), preferences, userId: "user-1");

        var result = await controller.SetColumnPreferences(
            new PluginPageColumnPreferenceRequest(moduleId, pageKey, ["Name"]));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(preferences.Calls);
    }

    [Fact]
    public async Task ApiController_SetColumnPreferences_WithoutUserId_IsUnauthorized()
    {
        var preferences = new RecordingColumnPreferences();
        var controller = CreateApiController(new StubPageService(), preferences, userId: null);

        var result = await controller.SetColumnPreferences(new PluginPageColumnPreferenceRequest("mod", "page"));

        Assert.IsType<UnauthorizedResult>(result);
        Assert.Empty(preferences.Calls);
    }

    [Fact]
    public async Task ApiController_SetColumnPreferences_Reset_DeletesOnlyTheSignedInUsersPreference()
    {
        var preferences = new RecordingColumnPreferences();
        var controller = CreateApiController(new StubPageService(), preferences, userId: "user-1");

        var result = await controller.SetColumnPreferences(
            new PluginPageColumnPreferenceRequest("mod", "page", ["Name"], ["Id", "Name"], Reset: true));

        Assert.IsType<OkResult>(result);
        Assert.Equal(("user-1", "mod", "page"), Assert.Single(preferences.Resets));
        Assert.Empty(preferences.Calls);
    }

    [Fact]
    public async Task ApiController_SetColumnPreferences_Reset_WithInvalidTarget_IsRejected()
    {
        var preferences = new RecordingColumnPreferences();
        var controller = CreateApiController(new StubPageService(), preferences, userId: "user-1");

        var result = await controller.SetColumnPreferences(
            new PluginPageColumnPreferenceRequest("", "page", Reset: true));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(preferences.Resets);
    }

    [Fact]
    public void ColumnPreferencesEndpoint_IsAuthorizedAndAntiforgeryProtected()
    {
        var action = typeof(PluginPageApiController).GetMethod(nameof(PluginPageApiController.SetColumnPreferences))!;

        Assert.Equal("column-preferences", Assert.Single(action.GetCustomAttributes(typeof(HttpPostAttribute), false).Cast<HttpPostAttribute>()).Template);
        Assert.NotEmpty(action.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false));
        Assert.NotEmpty(typeof(PluginPageApiController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true));
        Assert.Empty(action.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), false));
    }

    private static int CountOf(string content, string value)
        => (content.Length - content.Replace(value, "", StringComparison.Ordinal).Length) / value.Length;

    // ----------------------------------------------------------------
    // API controller tests
    // ----------------------------------------------------------------

    [Fact]
    public async Task ApiController_ReturnsOk_OnSuccess()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Success(
                new PluginCommandResult(true, "created", "OK"))
        };

        var controller = CreateApiController(service, "page.manage");
        var request = new PluginPageCommandRequest("test.module", "test.page", "create");
        var result = await controller.ExecuteCommand(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<PluginCommandResult>(ok.Value);
        Assert.True(payload.Success);
        Assert.Equal("created", payload.Status);
    }

    // CORE-56. Member picker search.

    [Fact]
    public async Task ApiController_SearchMembers_ReturnsTheOptions_OnSuccess()
    {
        var service = new StubPageService
        {
            MemberSearchResult = PluginPageResult<IReadOnlyList<PluginMemberOption>>.Success([new PluginMemberOption(4, "Ada Lovelace")])
        };

        var controller = CreateApiController(service);
        var result = await controller.SearchMembers(new PluginPageMemberSearchRequest("test.module", "test.page", "create", "Mitglied", "Lov"));

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal([new PluginMemberOption(4, "Ada Lovelace")], Assert.IsAssignableFrom<IReadOnlyList<PluginMemberOption>>(ok.Value));
        Assert.Equal("Lov", service.LastMemberSearchQuery);
    }

    [Fact]
    public async Task ApiController_SearchMembers_MapsForbiddenAndNotFound()
    {
        var forbidden = await CreateApiController(new StubPageService { MemberSearchResult = PluginPageResult<IReadOnlyList<PluginMemberOption>>.Forbidden() })
            .SearchMembers(new PluginPageMemberSearchRequest("m", "p", "c", "f", "Lov"));
        var notFound = await CreateApiController(new StubPageService())
            .SearchMembers(new PluginPageMemberSearchRequest("m", "p", "c", "f", "Lov"));

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsAssignableFrom<ObjectResult>(forbidden).StatusCode);
        Assert.IsType<NotFoundObjectResult>(notFound);
    }

    [Theory]
    [InlineData("", "p", "c", "f", "Lov")]
    [InlineData("m", " ", "c", "f", "Lov")]
    [InlineData("m", "p", "", "f", "Lov")]
    [InlineData("m", "p", "c", "", "Lov")]
    [InlineData("m", "p", "c", "f", "overlong-query")]
    [InlineData("overlong-key", "p", "c", "f", "Lov")]
    public async Task ApiController_SearchMembers_RejectsMissingOrOverlongInput_WithoutCallingTheService(
        string moduleId, string pageKey, string commandKey, string fieldKey, string query)
    {
        moduleId = moduleId == "overlong-key" ? new string('m', 201) : moduleId;
        query = query == "overlong-query" ? new string('q', 101) : query;
        var service = new StubPageService
        {
            MemberSearchResult = PluginPageResult<IReadOnlyList<PluginMemberOption>>.Success([])
        };

        var result = await CreateApiController(service)
            .SearchMembers(new PluginPageMemberSearchRequest(moduleId, pageKey, commandKey, fieldKey, query));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(service.LastMemberSearchQuery);
    }

    [Fact]
    public async Task ApiController_ReturnsForbid_OnForbidden()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Forbidden()
        };

        var controller = CreateApiController(service);
        var request = new PluginPageCommandRequest("test.module", "test.page", "create");
        var result = await controller.ExecuteCommand(request);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task ApiController_ReturnsNotFound_WhenServiceReturnsNotFound()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.NotFound()
        };

        var controller = CreateApiController(service);
        var request = new PluginPageCommandRequest("test.module", "test.page", "create");
        var result = await controller.ExecuteCommand(request);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ApiController_ReturnsBadRequest_WhenCommandFails()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Success(
                new PluginCommandResult(false, "validation-error", "Required field missing."))
        };

        var controller = CreateApiController(service, "page.manage");
        var request = new PluginPageCommandRequest("test.module", "test.page", "create");
        var result = await controller.ExecuteCommand(request);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        var payload = Assert.IsType<PluginCommandResult>(bad.Value);
        Assert.False(payload.Success);
    }

    [Fact]
    public async Task ApiController_ReturnsOk_WithFilePayload_WhenCommandDeliversFile()
    {
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("<xml/>"));
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Success(
                new PluginCommandResult(
                    true,
                    "exported",
                    "OK",
                    FieldErrors: null,
                    File: new PluginCommandFile("sepa-einzug-2026-07.xml", "application/xml", base64)))
        };

        var controller = CreateApiController(service, "page.manage");
        var request = new PluginPageCommandRequest("test.module", "test.page", "export");
        var result = await controller.ExecuteCommand(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<PluginCommandResult>(ok.Value);
        Assert.NotNull(payload.File);
        Assert.Equal("sepa-einzug-2026-07.xml", payload.File!.FileName);
        Assert.Equal("application/xml", payload.File.ContentType);
        Assert.Equal(base64, payload.File.ContentBase64);

        // The API serializes with the web (camelCase) defaults; the modal reads
        // result.file.contentBase64 etc., so the wire shape must match.
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"file\"", json, StringComparison.Ordinal);
        Assert.Contains("\"fileName\"", json, StringComparison.Ordinal);
        Assert.Contains("\"contentType\"", json, StringComparison.Ordinal);
        Assert.Contains("\"contentBase64\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApiController_ReturnsOk_WithNullFile_ForFilelessCommand()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Success(
                new PluginCommandResult(true, "created", "OK"))
        };

        var controller = CreateApiController(service, "page.manage");
        var request = new PluginPageCommandRequest("test.module", "test.page", "create");
        var result = await controller.ExecuteCommand(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<PluginCommandResult>(ok.Value);
        Assert.Null(payload.File);

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"file\":null", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionModalView_DecodesFilePayloadAndSkipsReloadForFileResults()
    {
        var content = File.ReadAllText(
            GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("tryDownloadResultFile", content, StringComparison.Ordinal);
        Assert.Contains("result.file", content, StringComparison.Ordinal);
        Assert.Contains("contentBase64", content, StringComparison.Ordinal);
        Assert.Contains("new Blob(", content, StringComparison.Ordinal);
        Assert.Contains("URL.createObjectURL", content, StringComparison.Ordinal);
        Assert.Contains("URL.revokeObjectURL", content, StringComparison.Ordinal);
        Assert.Contains("anchor.download", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadEndpoint_PassesPayloadAndFormFiles_ToTheService()
    {
        var service = new StubPageService
        {
            CommandResult = PluginPageResult<PluginCommandResult>.Success(new PluginCommandResult(true, "created", "OK"))
        };
        var controller = CreateApiController(service, "page.manage");
        var bytes = "%PDF-1.7"u8.ToArray();
        controller.HttpContext.Request.Form = new FormCollection(
            new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>(),
            new FormFileCollection { new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Beleg", "rechnung.pdf") });

        var payload = """{"moduleId":"test.module","pageKey":"test.page","commandKey":"attach","arguments":{"Note":"x"}}""";
        var result = await controller.ExecuteCommandWithFiles(payload);

        Assert.IsType<OkObjectResult>(result);
        var upload = Assert.Single(service.LastUploads!);
        Assert.Equal("Beleg", upload.FieldKey);
        Assert.Equal("rechnung.pdf", upload.FileName);
        Assert.Equal("x", service.LastArguments!["Note"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"moduleId":"test.module"}""")]
    public async Task UploadEndpoint_RejectsAMalformedPayload_WithoutCallingTheService(string payload)
    {
        var service = new StubPageService();
        var controller = CreateApiController(service, "page.manage");
        controller.HttpContext.Request.Form = new FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>());

        var result = await controller.ExecuteCommandWithFiles(payload);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(service.LastUploads);
    }

    [Fact]
    public void UploadEndpoint_IsAntiforgeryProtected_AndSizeCapped()
    {
        var action = typeof(PluginPageApiController).GetMethod(nameof(PluginPageApiController.ExecuteCommandWithFiles))!;

        Assert.Equal("upload", Assert.Single(action.GetCustomAttributes(typeof(HttpPostAttribute), false).Cast<HttpPostAttribute>()).Template);
        Assert.NotEmpty(action.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false));
        Assert.Equal(ClubGear.Services.Core.FileStorageLimits.MaxRequestBytes,
            Assert.Single(action.CustomAttributes, a => a.AttributeType == typeof(RequestSizeLimitAttribute)).ConstructorArguments[0].Value);
        Assert.Equal(ClubGear.Services.Core.FileStorageLimits.MaxRequestBytes,
            Assert.Single(action.GetCustomAttributes(typeof(RequestFormLimitsAttribute), false).Cast<RequestFormLimitsAttribute>()).MultipartBodyLengthLimit);
    }

    [Fact]
    public void ActionModalView_PostsJson_UnlessTheSchemaHasAFileField()
    {
        var content = File.ReadAllText(
            GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));

        Assert.Contains("const commandEndpoint = '/api/plugin/page-commands';", content, StringComparison.Ordinal);
        Assert.Contains("const uploadEndpoint = '/api/plugin/page-commands/upload';", content, StringComparison.Ordinal);
        Assert.Contains("const hasFileField = schema.some(field => field.inputType === 'File');", content, StringComparison.Ordinal);
        Assert.Contains("if (hasFileField) {", content, StringComparison.Ordinal);
        Assert.Contains("request = fetch(commandEndpoint, {", content, StringComparison.Ordinal);
        Assert.Contains("'Content-Type': 'application/json'", content, StringComparison.Ordinal);
        Assert.Contains("type=\"file\"", content, StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------
    // File delivery (CORE-02): every non-serving outcome is 404, headers are host-chosen
    // ----------------------------------------------------------------

    [Theory]
    [InlineData("not-found")]
    [InlineData("forbidden")]
    [InlineData("error")]
    public async Task FileDelivery_AnswersNotFound_ForEveryNonServingOutcome(string outcome)
    {
        using var controller = CreateFileController(new StubPageService
        {
            FileResult = outcome switch
            {
                "not-found" => PluginPageResult<PluginFileDownload>.NotFound(),
                "forbidden" => PluginPageResult<PluginFileDownload>.Forbidden(),
                _ => PluginPageResult<PluginFileDownload>.Error("Der Dateispeicher 'x' ist nicht verfuegbar."),
            }
        });

        var result = await controller.Get("0123456789abcdef0123456789abcdef");

        Assert.IsType<NotFoundResult>(result);
        Assert.False(controller.Response.Headers.ContainsKey("Content-Disposition"));
    }

    [Theory]
    [InlineData("image/jpeg", "inline")]
    [InlineData("image/png", "inline")]
    [InlineData("image/gif", "inline")]
    [InlineData("image/webp", "inline")]
    [InlineData("application/pdf", "attachment")]
    [InlineData("text/plain", "attachment")]
    [InlineData("text/markdown", "attachment")]
    [InlineData("image/svg+xml", "attachment")]
    public async Task FileDelivery_ServesOnlyImagesInline_WithSafeHeaders(string contentType, string disposition)
    {
        var content = new MemoryStream([1, 2, 3]);
        using var controller = CreateFileController(new StubPageService
        {
            FileResult = PluginPageResult<PluginFileDownload>.Success(new PluginFileDownload("Beleg März \"1\".dat", contentType, content))
        });

        var result = Assert.IsType<FileStreamResult>(await controller.Get("0123456789abcdef0123456789abcdef"));

        Assert.Same(content, result.FileStream);
        Assert.Equal(contentType, result.ContentType);
        Assert.True(string.IsNullOrEmpty(result.FileDownloadName));

        var headers = controller.Response.Headers;
        var contentDisposition = Microsoft.Net.Http.Headers.ContentDispositionHeaderValue.Parse(headers.ContentDisposition.ToString());
        Assert.Equal(disposition, contentDisposition.DispositionType.Value);
        Assert.Equal("Beleg März \"1\".dat", contentDisposition.FileNameStar.Value);
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("default-src 'none'; sandbox", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("private, no-cache", headers.CacheControl.ToString());
    }

    [Fact]
    public void FileDelivery_RequiresSignIn_AndAnswersGetOnly()
    {
        Assert.NotEmpty(typeof(PluginFileController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true));
        Assert.Empty(typeof(PluginFileController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true));

        var route = Assert.Single(typeof(PluginFileController).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>());
        var action = typeof(PluginFileController).GetMethod(nameof(PluginFileController.Get))!;
        var get = Assert.Single(action.GetCustomAttributes(typeof(HttpGetAttribute), false).Cast<HttpGetAttribute>());
        Assert.Equal("plugin-files/{reference}", $"{route.Template}/{get.Template}");
    }

    // ----------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------

    // ----------------------------------------------------------------
    // CORE-02: file columns
    // ----------------------------------------------------------------

    [Theory]
    [InlineData(null, new string[0])]
    [InlineData("  ", new string[0])]
    [InlineData("aa", new[] { "aa" })]
    [InlineData("aa,bb", new[] { "aa", "bb" })]
    [InlineData(" aa , bb\tcc\r\ndd  ,,", new[] { "aa", "bb", "cc", "dd" })]
    public void FileCell_SplitsOnCommaAndWhitespace(string? cell, string[] expected)
    {
        Assert.Equal(expected, PluginPageController.SplitFileReferences(cell));
    }

    [Fact]
    public async Task Index_LooksUpFileColumnReferences_OnceForThePageModule()
    {
        var known = new PluginFileReference("ref-a", "a.png", "image/png", 10);
        var files = new StubFileStorage { Known = { ["ref-a"] = known } };
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(BuildFileDefinition()),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(
            [
                new Dictionary<string, string?> { ["Id"] = "1", ["Name"] = "not-a-file", ["Belege"] = "ref-a, ref-x" },
                new Dictionary<string, string?> { ["Id"] = "2", ["Belege"] = "ref-y" }
            ])
        };

        using var controller = CreateMvcController(service, files, "page.read");
        var view = Assert.IsType<ViewResult>(await controller.Index("test.module", "test.page"));

        var call = Assert.Single(files.Calls);
        Assert.Equal("test.module", call.Module);
        Assert.Equal(["ref-a", "ref-x", "ref-y"], call.References);
        var model = Assert.IsType<PluginPageIndexViewModel>(view.Model);
        Assert.Same(known, Assert.Single(model.Files!).Value);
    }

    [Fact]
    public async Task Index_WithoutFileColumns_DoesNotQueryStorage()
    {
        var files = new StubFileStorage();
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(BuildDefinition()),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(
                [new Dictionary<string, string?> { ["Id"] = "1", ["Name"] = "ref-a" }])
        };

        using var controller = CreateMvcController(service, files, "page.read");
        Assert.IsType<ViewResult>(await controller.Index("test.module", "test.page"));

        Assert.Empty(files.Calls);
    }

    [Fact]
    public async Task Detail_PassesTheRowsKnownFiles_ToTheView()
    {
        var known = new PluginFileReference("ref-a", "a.pdf", "application/pdf", 2048);
        var files = new StubFileStorage { Known = { ["ref-a"] = known } };
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(BuildFileDefinition()),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(
                [new Dictionary<string, string?> { ["Id"] = "1", ["Belege"] = "ref-a ref-x" }])
        };

        using var controller = CreateMvcController(service, files, "page.read");
        var view = Assert.IsType<ViewResult>(await controller.Detail("test.module", "test.page", "1"));

        Assert.Equal(["ref-a", "ref-x"], Assert.Single(files.Calls).References);
        var model = ((PluginPageDefinition, IReadOnlyDictionary<string, string?>, string, string, IReadOnlyDictionary<string, PluginFileReference>))view.Model!;
        Assert.Same(known, model.Item5["ref-a"]);
    }

    [Fact]
    public void FileCellView_RendersOnlyHostKnownFiles_EncodedAndThroughTheDeliveryEndpoint()
    {
        var cell = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginFileCell.cshtml"));

        Assert.Contains("Model.Files.TryGetValue(reference, out var file)", cell, StringComparison.Ordinal);
        Assert.Contains("Url.Action(\"Get\", \"PluginFile\", new { reference = file.Reference })", cell, StringComparison.Ordinal);
        Assert.Contains("PluginFileController.InlineContentTypes.Contains(file.ContentType)", cell, StringComparison.Ordinal);
        Assert.Contains("loading=\"lazy\"", cell, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", cell, StringComparison.Ordinal);
        // Index and Detail render cells through _PluginPageCell.cshtml, which delegates file cells to it.
        Assert.Contains("_PluginFileCell.cshtml", File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageCell.cshtml")), StringComparison.Ordinal);
        Assert.Contains("_PluginPageCell.cshtml", File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Detail.cshtml")), StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------
    // Slice 3 (CORE-42a): grouped tables, header and group dropdown
    // ----------------------------------------------------------------

    [Fact]
    public void CellPartial_RendersTextIconAndFileCells_Encoded()
    {
        var cell = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageCell.cshtml"));

        Assert.Contains("Model.Column.IsFileColumn", cell, StringComparison.Ordinal);
        Assert.Contains("Model.Column.IsIconColumn", cell, StringComparison.Ordinal);
        Assert.Contains("<i class=\"bi @value\" aria-hidden=\"true\"></i>", cell, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", cell, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_UsesTheCellPartial_ForListCellsAndHeaderFields()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("<partial name=\"~/Views/PluginPage/_PluginPageCell.cshtml\" model=\"(col, cellVal, files)\" />", content, StringComparison.Ordinal);
        Assert.Contains("<partial name=\"~/Views/PluginPage/_PluginPageCell.cshtml\" model=\"(field, fieldValue, files)\" />", content, StringComparison.Ordinal);
        Assert.Contains("foreach (var field in groupLayout.HeaderFields)", content, StringComparison.Ordinal);
        // The inline cell markup moved into the partial.
        Assert.DoesNotContain("_PluginFileCell.cshtml", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_GroupsThroughTheRule_AndRendersTheHeaderRowOnlyInTheCard()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("PluginPageRenderRules.Group(rows)", content, StringComparison.Ordinal);
        Assert.Contains("var headerRow = groupLayout is not null && group.Key is not null ? group.Header : null;", content, StringComparison.Ordinal);
        Assert.Contains("var dataRows = headerRow is null ? group.Rows : group.Rows.Skip(1).ToList();", content, StringComparison.Ordinal);
        Assert.Contains("@foreach (var row in dataRows)", content, StringComparison.Ordinal);
        Assert.Contains("ColumnsFor(dataRows, inline?.FieldColumns ?? noInlineFieldColumns)", content, StringComparison.Ordinal);
        Assert.Contains("groupLayout!.EmptyGroupText ?? \"Keine Einträge vorhanden.\"", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_IndentsGroupCardsByDepth()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));
        var css = File.ReadAllText(GetProjectFilePath("wwwroot", "css", "site.css"));

        Assert.Contains("$\"cg-plugin-group-card cg-plugin-group-depth-{group.Depth}\"", content, StringComparison.Ordinal);
        Assert.Contains(".cg-plugin-group-depth-3 { margin-inline-start: 2.25rem; }", css, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchableFields_AreMarkedInBothSurfaces_AndEnhancedByTheHostScript()
    {
        var inline = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageInlineField.cshtml"));
        var modal = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));
        var script = File.ReadAllText(GetProjectFilePath("wwwroot", "js", "plugin-searchable-select.js"));

        Assert.Contains("var searchable = field.Searchable ? \"\" : null;", inline, StringComparison.Ordinal);
        Assert.Contains("data-plugin-searchable=\"@searchable\"", inline, StringComparison.Ordinal);
        Assert.Contains("data-plugin-searchable=\"@(listId is null ? null : searchable)\"", inline, StringComparison.Ordinal);
        Assert.Contains("const searchableAttr = field.searchable ? ' data-plugin-searchable' : '';", modal, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(modal, "${searchableAttr}"));
        // Option text never becomes markup.
        Assert.Contains("item.textContent = option.label;", script, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML", script, StringComparison.Ordinal);

        foreach (var view in new[] { "Index.cshtml", "Detail.cshtml" })
        {
            var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", view));
            Assert.Contains("<script src=\"~/js/plugin-searchable-select.js\" asp-append-version=\"true\"></script>", content, StringComparison.Ordinal);
        }

        static int CountOf(string text, string value) => (text.Length - text.Replace(value, string.Empty, StringComparison.Ordinal).Length) / value.Length;
    }

    [Fact]
    public void IndexView_GroupDropdown_IsAccessible_AndListsOnlyPermittedAvailableGroupCommands()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("class=\"dropdown-menu dropdown-menu-end\"", content, StringComparison.Ordinal);
        Assert.Contains("data-bs-toggle=\"dropdown\" aria-expanded=\"false\"", content, StringComparison.Ordinal);
        Assert.Contains("$\"Aktionen für {groupName}\"", content, StringComparison.Ordinal);
        // Entries come from the permission-filtered definition, then the header row's AvailableCommands.
        Assert.Contains(".Select(key => definition.Commands.FirstOrDefault(", content, StringComparison.Ordinal);
        Assert.Contains("headerAvailable is null || headerAvailable.Contains(cmd.Key)", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRenderRules.ParseDisabledCommands(headerRow)", content, StringComparison.Ordinal);
        Assert.Contains("data-entity-key=\"@headerEntityKey\"", content, StringComparison.Ordinal);
        Assert.Contains("data-command-arguments=\"@headerArguments\"", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_InlineCreateRow_SitsInTheTableFooter_BoundToAHiddenForm()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml")).Replace("\r\n", "\n");

        // Guard: the rule decides (permission-filtered definition, header AvailableCommands/DisabledCommands).
        Assert.Contains("PluginPageRenderRules.ResolveInlineCreate(definition, columnPreference, headerRow)", content, StringComparison.Ordinal);
        Assert.Contains("var inlineRow = inline?.Mode == PluginPageInlineCreateMode.Inline ? inline : null;", content, StringComparison.Ordinal);
        Assert.Contains("@if (inlineRow is not null)", content, StringComparison.Ordinal);
        Assert.Contains("<tfoot>", content, StringComparison.Ordinal);
        Assert.Contains("<form id=\"@inlineFormId\" hidden data-plugin-page-inline-form", content, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\" form=\"@inlineFormId\"", content, StringComparison.Ordinal);
        Assert.Contains("id=\"@($\"{inlineFormId}-row\")\" data-plugin-page-inline-row", content, StringComparison.Ordinal);
        // Data cells and inline cells both carry the column label for the phone card view.
        Assert.Equal(2, CountOf(content, "<td data-label=\"@col.Label\">"));
        // Each field sits under the column its ColumnKey names, prefilled by the shared rule.
        Assert.Contains("string.Equals(f.ColumnKey, col.Key, StringComparison.OrdinalIgnoreCase)", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRenderRules.PresetValue(field, inlineArguments)", content, StringComparison.Ordinal);
        Assert.Contains("PluginPageRenderRules.ParseArguments(headerArguments)", content, StringComparison.Ordinal);
        Assert.Contains("<partial name=\"~/Views/PluginPage/_PluginPageInlineField.cshtml\"", content, StringComparison.Ordinal);
        // The group context comes from the header row; entityKey only when the command requires one.
        Assert.Contains("data-entity-key=\"@(inlineCommand.RequiresEntityKey ? headerEntityKey : null)\"", content, StringComparison.Ordinal);
        Assert.Contains("data-entity-key=\"@(fallbackCommand.RequiresEntityKey ? headerEntityKey : null)\"", content, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(content, "data-group-key=\"@group.Key\""));
        Assert.Equal(3, CountOf(content, "data-command-arguments=\"@headerArguments\""));
        // An empty group keeps a table when it has an inline row; its actions column then always shows.
        Assert.Contains("@if (headerRow is not null && dataRows.Count == 0 && inlineRow is null)", content, StringComparison.Ordinal);
        Assert.Contains("var groupHasActions = hasActionsColumn || inlineRow is not null;", content, StringComparison.Ordinal);
        Assert.Contains("@if (dataRows.Count == 0)", content, StringComparison.Ordinal);
        Assert.Contains("$\"{inlineCommand.Label} für {groupName}\"", content, StringComparison.Ordinal);
        Assert.Contains("role=\"alert\" data-plugin-page-inline-summary", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_InlineCreateFallback_OpensThePrefilledModal_OrShowsTheReason()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml")).Replace("\r\n", "\n");

        Assert.Contains("@if (inline is { Mode: not PluginPageInlineCreateMode.Inline } fallback)", content, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(content, "+ @fallbackCommand.Label"));
        Assert.Contains("data-plugin-page-action=\"@fallbackCommand.Key\"", content, StringComparison.Ordinal);
        Assert.Contains("data-command-schema=\"@fallbackSchemaJson\"", content, StringComparison.Ordinal);
        Assert.Contains("class=\"small text-muted ms-2 cg-plugin-disabled-reason\">@fallbackReason</span>", content, StringComparison.Ordinal);
        // The disabled fallback carries no data-plugin-page-action, so the modal script never picks it up.
        var start = content.IndexOf("<button type=\"button\" class=\"btn btn-sm btn-outline-secondary\" disabled aria-label=\"@fallbackLabel\"", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = content.IndexOf("</button>", start, StringComparison.Ordinal);
        Assert.DoesNotContain("data-plugin-page-action", content[start..end], StringComparison.Ordinal);
    }

    [Fact]
    public void InlineFieldPartial_LabelsEveryControl_BindsItToTheForm_AndEncodesPluginText()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageInlineField.cshtml"));

        Assert.Contains("<label class=\"visually-hidden\" for=\"@Model.ControlId\">@Model.Label</label>", content, StringComparison.Ordinal);
        // Boolean, multiline, number, date, select, member (CORE-56) and text/combo/secret controls.
        Assert.Equal(7, CountOf(content, "id=\"@Model.ControlId\" form=\"@Model.FormId\""));
        Assert.Equal(7, CountOf(content, "data-plugin-page-action-field=\"@fieldKey\" aria-describedby=\"@feedbackId\""));
        // The member search box carries no value attribute of its own and is never prefilled.
        Assert.Contains("data-plugin-member-search data-field-key=\"@fieldKey\" aria-controls=\"@Model.ControlId\"", content, StringComparison.Ordinal);
        Assert.Contains("<option value=\"\">Bitte suchen</option>", content, StringComparison.Ordinal);
        Assert.Contains("<div class=\"invalid-feedback\" id=\"@feedbackId\" data-plugin-page-action-feedback=\"@fieldKey\"></div>", content, StringComparison.Ordinal);
        Assert.Contains("type=\"@(isSecret ? \"password\" : \"text\")\"", content, StringComparison.Ordinal);
        Assert.Contains("value=\"@(isSecret ? null : Model.Value)\"", content, StringComparison.Ordinal);
        Assert.DoesNotContain("PluginSchemaFieldType.File:", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", content, StringComparison.Ordinal);
    }

    [Fact]
    public void MemberPicker_BuildsOptionsAsText_PostsWithTheAntiForgeryToken_AndIsLoadedOnBothPages()
    {
        // CORE-56. Display names are plugin-reachable data: never markup, never prefilled.
        var script = File.ReadAllText(GetProjectFilePath("wwwroot", "js", "plugin-member-picker.js"));
        Assert.Contains("new Option(String(option.displayName ?? ''), String(option.memberId))", script, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML", script, StringComparison.Ordinal);
        Assert.DoesNotContain("insertAdjacentHTML", script, StringComparison.Ordinal);
        Assert.Contains("'/api/plugin/page-member-search'", script, StringComparison.Ordinal);
        Assert.Contains("method: 'POST'", script, StringComparison.Ordinal);
        Assert.Contains("'RequestVerificationToken':", script, StringComparison.Ordinal);
        Assert.Contains("response.status === 429", script, StringComparison.Ordinal);

        var modal = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml"));
        Assert.Contains("field.inputType === 'Secret' || field.inputType === 'File' || field.inputType === 'Member'", modal, StringComparison.Ordinal);
        Assert.Contains("if (field.inputType === 'Member') {", modal, StringComparison.Ordinal);

        foreach (var page in new[] { "Index.cshtml", "Detail.cshtml" })
        {
            var view = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", page));
            Assert.Contains("<script src=\"~/js/plugin-member-picker.js\" asp-append-version=\"true\"></script>", view, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ActionModalView_SubmitsTheInlineRow_ThroughTheSharedPath_AndRestoresFocus()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageActionModal.cshtml")).Replace("\r\n", "\n");

        Assert.Contains("document.addEventListener('submit', async event => {", content, StringComparison.Ordinal);
        Assert.Contains("form.hasAttribute('data-plugin-page-inline-form')", content, StringComparison.Ordinal);
        Assert.Contains("!(await confirmCommand(form))", content, StringComparison.Ordinal);
        // entityKey from the form, which carries it only when the command RequiresEntityKey.
        Assert.Contains("RequiresEntityKey", content, StringComparison.Ordinal);
        Assert.Contains("const payload = basePayload(form);", content, StringComparison.Ordinal);
        Assert.Contains("entityKey: button.getAttribute('data-entity-key') || null,", content, StringComparison.Ordinal);
        // Per-cell errors in the row, input kept; reset only on success.
        Assert.Contains("container: row,", content, StringComparison.Ordinal);
        Assert.Contains("clearFieldErrors(row, summary);", content, StringComparison.Ordinal);
        Assert.Contains("form.reset();", content, StringComparison.Ordinal);
        Assert.True(content.IndexOf("onSuccess?.();", StringComparison.Ordinal)
            > content.IndexOf("applyFieldErrors(container, result.fieldErrors);", StringComparison.Ordinal));
        // Field keys match case-insensitively, as the lowercased error key requires.
        Assert.Contains("[data-plugin-page-action-field=\"${selectorValue(fieldKey)}\" i]", content, StringComparison.Ordinal);
        Assert.Contains("[data-plugin-page-action-feedback=\"${selectorValue(fieldKey)}\" i]", content, StringComparison.Ordinal);
        // Focus hint { groupKey, commandKey }: back to that group's first inline control.
        Assert.Contains("groupKey: groupKey || null,", content, StringComparison.Ordinal);
        Assert.Contains("groupKey: form.getAttribute('data-group-key'),", content, StringComparison.Ordinal);
        Assert.Contains("[data-group-key=\"${selectorValue(focus.groupKey)}\"][data-command-key=\"${selectorValue(focus.commandKey)}\"]", content, StringComparison.Ordinal);
        Assert.Contains("Array.from(target.elements).find(control => !control.disabled)", content, StringComparison.Ordinal);
        Assert.DoesNotContain(".innerHTML", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_GroupCommands_AreNotAlsoHeroOrRowButtons()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("groupLayout?.GroupCommandKeys", content, StringComparison.Ordinal);
        Assert.Contains("groupOnlyKeys.Add(inlineCreateKey);", content, StringComparison.Ordinal);
        Assert.Contains("var pageCommands = definition.Commands.Where(c => !groupOnlyKeys.Contains(c.Key)).ToList();", content, StringComparison.Ordinal);
        Assert.Contains("var listCommands = pageCommands.Where(", content, StringComparison.Ordinal);
        Assert.Contains("var rowCommands = pageCommands.Where(", content, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_DisabledCommands_ShowTheEncodedReason_AndCannotBeTriggered()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml")).Replace("\r\n", "\n");

        Assert.Contains("PluginPageRenderRules.ParseDisabledCommands(row)", content, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(content, "class=\"dropdown-item-text small text-muted cg-plugin-disabled-reason\">@disabledReason</span>")
            + CountOf(content, "class=\"small text-muted cg-plugin-disabled-reason\">@disabledReason</span>"));
        Assert.Equal(2, CountOf(content, "aria-describedby=\"@(disabledReason.Length > 0 ? reasonId : null)\""));

        // A disabled button carries no data-plugin-page-action, so the modal script never picks it up.
        foreach (var marker in new[] { "<button type=\"button\" class=\"dropdown-item\" disabled", "cg-plugin-row-action\" disabled" })
        {
            var start = content.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(start >= 0, marker);
            var tag = content[start..content.IndexOf("</button>", start, StringComparison.Ordinal)];
            Assert.DoesNotContain("data-plugin-page-action", tag, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DetailView_DisabledCommands_ShowTheEncodedReason_AndCannotBeTriggered()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Detail.cshtml")).Replace("\r\n", "\n");

        Assert.Contains("PluginPageRenderRules.ParseDisabledCommands(row)", content, StringComparison.Ordinal);
        Assert.Contains("disabledCommands.TryGetValue(cmd.Key, out var disabledReason)", content, StringComparison.Ordinal);
        Assert.Contains("cg-plugin-disabled-reason align-self-center\">@disabledReason</span>", content, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"@(disabledReason.Length > 0 ? reasonId : null)\"", content, StringComparison.Ordinal);
        var start = content.IndexOf("<button type=\"button\" class=\"btn btn-outline-secondary\" disabled", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var tag = content[start..content.IndexOf("</button>", start, StringComparison.Ordinal)];
        Assert.DoesNotContain("data-plugin-page-action", tag, StringComparison.Ordinal);
        // The disabled branch ends before the triggerable button is built.
        Assert.True(content.IndexOf("continue;", start, StringComparison.Ordinal)
            < content.IndexOf("data-plugin-page-action=\"@cmd.Key\"", start, StringComparison.Ordinal));
        Assert.DoesNotContain("Html.Raw", content, StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------
    // Slice 7 (CORE-40c, CORE-41 time): badges, dates, long text, phone cards
    // ----------------------------------------------------------------

    [Fact]
    public void CellPartial_RendersBadgesFromTheHostMapping_WithTheirTextAlwaysShown()
    {
        var cell = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageCell.cshtml"));

        Assert.Contains("Model.Column.StatusBadges is { } badges", cell, StringComparison.Ordinal);
        Assert.Contains("<span class=\"badge @PluginPageRenderRules.BadgeClass(PluginPageRenderRules.BadgeTone(badges, value))\">@value</span>", cell, StringComparison.Ordinal);
        // Empty values render no badge.
        Assert.Contains("if (!string.IsNullOrWhiteSpace(value))", cell, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", cell, StringComparison.Ordinal);
    }

    [Fact]
    public void CellPartial_RendersDateColumnsInATimeElement_AndOtherCellsVerbatimInThePreWrapSpan()
    {
        var cell = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageCell.cshtml"));

        Assert.Contains("Model.Column.IsDateColumn && ClubTime.FormatDateCell(value) is { DateTime: not null } date", cell, StringComparison.Ordinal);
        Assert.Contains("<time datetime=\"@date.DateTime\">@date.Text</time>", cell, StringComparison.Ordinal);
        // Cells without IsDateColumn/StatusBadges (and unparseable dates) are the plugin text, encoded.
        Assert.Contains("<span class=\"cg-plugin-cell-text\">@value</span>", cell, StringComparison.Ordinal);
        // Only the opted-in date branch reinterprets the value.
        Assert.Equal(1, CountOf(cell, "ClubTime."));
    }

    [Fact]
    public void CellPartial_RendersAmountsAfterDates_AndFallsBackToVerbatimText()
    {
        var cell = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "_PluginPageCell.cshtml"));

        // CORE-55. Date wins over amount; an unparseable amount falls through to the text branch.
        var amount = cell.IndexOf("Model.Column is { IsSignedAmountColumn: true, IsDateColumn: false } && PluginPageRenderRules.FormatSignedAmount(value) is { } amount", StringComparison.Ordinal);
        Assert.True(amount > cell.IndexOf("Model.Column.IsDateColumn &&", StringComparison.Ordinal));
        Assert.True(amount < cell.IndexOf("cg-plugin-cell-text", StringComparison.Ordinal));
        Assert.Contains("<span class=\"cg-plugin-amount@(amount.Sign > 0 ? \" text-success\" : amount.Sign < 0 ? \" text-danger\" : \"\")\">@amount.Text</span>", cell, StringComparison.Ordinal);
        Assert.DoesNotContain("Html.Raw", cell, StringComparison.Ordinal);
    }

    [Fact]
    public void DetailView_RendersValuesThroughTheCellPartial()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Detail.cshtml"));

        Assert.Contains("<partial name=\"~/Views/PluginPage/_PluginPageCell.cshtml\" model=\"(col, value, Model.Files)\" />", content, StringComparison.Ordinal);
        Assert.DoesNotContain("_PluginFileCell.cshtml", content, StringComparison.Ordinal);
        Assert.DoesNotContain("<i class=\"bi @value\"", content, StringComparison.Ordinal);
    }

    [Fact]
    public void SiteCss_WrapsLongCellText_AndHasAPhoneCardView()
    {
        var css = File.ReadAllText(GetProjectFilePath("wwwroot", "css", "site.css")).Replace("\r\n", "\n");

        Assert.Contains(".cg-plugin-cell-text {\n  white-space: pre-wrap;\n  overflow-wrap: anywhere;\n}", css, StringComparison.Ordinal);
        var phone = css.IndexOf("@media (max-width: 576px) {\n  .cg-plugin-hero {", StringComparison.Ordinal);
        Assert.True(phone >= 0);
        var block = css[phone..css.IndexOf("\n}\n", phone, StringComparison.Ordinal)];
        Assert.Contains(".cg-plugin-table td[data-label]::before {\n    content: attr(data-label);", block, StringComparison.Ordinal);
        Assert.Contains(".cg-plugin-table thead tr {\n    display: flex;\n    flex-wrap: wrap;", block, StringComparison.Ordinal);
        Assert.Contains(".cg-plugin-table thead th:not([aria-sort])", block, StringComparison.Ordinal);
    }

    [Fact]
    public void IndexView_DataCells_CarryTheirColumnLabel_ForThePhoneCardView()
    {
        var content = File.ReadAllText(GetProjectFilePath("Views", "PluginPage", "Index.cshtml"));

        Assert.Contains("<td data-label=\"@col.Label\">", content, StringComparison.Ordinal);
        // Sortable headers keep aria-sort, which the phone view uses to keep them as sort chips.
        Assert.Contains("<th scope=\"col\" aria-sort=", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Index_GroupLayoutPage_IsNotPaged_AndLooksUpHeaderFieldFiles()
    {
        var known = new PluginFileReference("ref-logo", "logo.png", "image/png", 10);
        var files = new StubFileStorage { Known = { ["ref-logo"] = known } };
        var definition = BuildDefinition() with
        {
            DefaultPageSize = 25,
            GroupLayout = new PluginPageGroupLayout
            {
                HeaderFields = [new PluginPageColumn("Logo", "Logo") { IsFileColumn = true }]
            }
        };
        var service = new StubPageService
        {
            DefinitionResult = PluginPageResult<PluginPageDefinition>.Success(definition),
            RowsResult = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(
                [new Dictionary<string, string?> { ["Id"] = "1", [PluginPageRowKeys.GroupKey] = "g:1", ["Logo"] = "ref-logo" }])
        };

        using var controller = CreateMvcController(service, files, "page.read");
        var view = Assert.IsType<ViewResult>(await controller.Index("test.module", "test.page", size: 10));

        var model = Assert.IsType<PluginPageIndexViewModel>(view.Model);
        Assert.Null(model.PageSize);
        Assert.False(model.IsPaged);
        Assert.Equal(["ref-logo"], Assert.Single(files.Calls).References);
    }

    private static PluginPageDefinition BuildFileDefinition() =>
        new PluginPageDefinition(
            "test.page",
            "Test Page",
            "Id",
            [new PluginPageColumn("Id", "ID"), new PluginPageColumn("Name", "Name"), new PluginPageColumn("Belege", "Belege") { IsFileColumn = true }],
            [],
            "page.read",
            null);

    private static PluginPageDefinition BuildDefinition() =>
        new PluginPageDefinition(
            "test.page",
            "Test Page",
            "Id",
            [new PluginPageColumn("Id", "ID"), new PluginPageColumn("Name", "Name")],
            [new PluginPageCommand("create", "Erstellen", "bi-plus", "page.manage", null, false)],
            "page.read",
            "Suchen...");

    private static ClaimsPrincipal BuildUser(params string[] permissions)
    {
        var claims = permissions
            .Select(p => new Claim("permission", p))
            .ToList();
        claims.Add(new Claim(ClaimTypes.Name, "test-user"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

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

    private static PluginPageController CreateMvcController(IPluginPageService service, params string[] permissions)
        => CreateMvcController(service, new StubFileStorage(), permissions);

    private static PluginPageController CreateMvcController(
        IPluginPageService service, IFileStorageService files, params string[] permissions)
    {
        return new PluginPageController(service, new NoColumnPreferences(), SharedUserManager, files)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = BuildUser(permissions)
                }
            }
        };
    }

    private static PluginFileController CreateFileController(IPluginPageService service)
    {
        return new PluginFileController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildUser("page.read") }
            }
        };
    }

    private static PluginPageApiController CreateApiController(
        IPluginPageService service, IPluginPageColumnPreferenceService preferences, string? userId)
    {
        var user = BuildUser();
        if (userId is not null)
        {
            ((ClaimsIdentity)user.Identity!).AddClaim(new Claim(ClaimTypes.NameIdentifier, userId));
        }

        return new PluginPageApiController(service, preferences, SharedUserManager)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };
    }

    private static PluginPageApiController CreateApiController(IPluginPageService service, params string[] permissions)
    {
        return new PluginPageApiController(service, new NoColumnPreferences(), SharedUserManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = BuildUser(permissions)
                }
            }
        };
    }

    // ----------------------------------------------------------------
    // Stub service
    // ----------------------------------------------------------------

    private sealed class StubPageService : IPluginPageService
    {
        public bool HasPage(string moduleId, string pageKey) => false;

        public PluginPageResult<PluginPageDefinition> DefinitionResult { get; set; }
            = PluginPageResult<PluginPageDefinition>.NotFound();

        public PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>> RowsResult { get; set; }
            = PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.NotFound();

        public PluginPageResult<PluginCommandResult> CommandResult { get; set; }
            = PluginPageResult<PluginCommandResult>.NotFound();

        public Task<PluginPageResult<PluginPageDefinition>> GetPageDefinitionAsync(
            string moduleId,
            string pageKey,
            ClaimsPrincipal user,
            CancellationToken ct = default)
            => Task.FromResult(DefinitionResult);

        public Task<PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>> GetRowsAsync(
            string moduleId,
            string pageKey,
            ClaimsPrincipal user,
            string? filterValue,
            string? entityKey,
            CancellationToken ct = default)
            => Task.FromResult(RowsResult);

        public Task<PluginPageResult<PluginCommandResult>> ExecuteCommandAsync(
            string moduleId,
            string pageKey,
            string commandKey,
            string? entityKey,
            IReadOnlyDictionary<string, string> arguments,
            IReadOnlyList<PluginPageUpload> uploads,
            ClaimsPrincipal user,
            CancellationToken ct = default)
        {
            LastArguments = arguments;
            LastUploads = uploads;
            return Task.FromResult(CommandResult);
        }

        public PluginPageResult<PluginFileDownload> FileResult { get; set; }
            = PluginPageResult<PluginFileDownload>.NotFound();

        public Task<PluginPageResult<PluginFileDownload>> OpenFileAsync(
            string reference,
            ClaimsPrincipal user,
            CancellationToken ct = default)
            => Task.FromResult(FileResult);

        public IReadOnlyDictionary<string, string>? LastArguments { get; private set; }

        public IReadOnlyList<PluginPageUpload>? LastUploads { get; private set; }

        public PluginPageResult<IReadOnlyList<PluginMemberOption>> MemberSearchResult { get; set; }
            = PluginPageResult<IReadOnlyList<PluginMemberOption>>.NotFound();

        public string? LastMemberSearchQuery { get; private set; }

        public Task<PluginPageResult<IReadOnlyList<PluginMemberOption>>> SearchMembersAsync(
            string moduleId,
            string pageKey,
            string commandKey,
            string fieldKey,
            string? query,
            ClaimsPrincipal user,
            CancellationToken ct = default)
        {
            LastMemberSearchQuery = query;
            return Task.FromResult(MemberSearchResult);
        }

        /// <summary>The query the controller built, so a test can assert on what it passed on.</summary>
        public PluginPageQuery? LastQuery { get; private set; }

        /// <summary>Set to take over completely; otherwise <see cref="RowsResult"/> is mirrored.</summary>
        public PluginPageResult<PluginPageRows>? PageRowsResult { get; set; }

        public Task<PluginPageResult<PluginPageRows>> GetRowsPageAsync(
            string moduleId,
            string pageKey,
            ClaimsPrincipal user,
            PluginPageQuery query,
            CancellationToken ct = default)
        {
            LastQuery = query;

            if (PageRowsResult is not null)
            {
                return Task.FromResult(PageRowsResult);
            }

            // Mirror whatever RowsResult expresses so the tests written before 1.11.0 keep
            // exercising the same success / forbidden / not-found branches of the controller.
            if (RowsResult.IsForbidden)
            {
                return Task.FromResult(PluginPageResult<PluginPageRows>.Forbidden());
            }

            if (RowsResult.IsNotFound)
            {
                return Task.FromResult(PluginPageResult<PluginPageRows>.NotFound());
            }

            if (!RowsResult.IsSuccess)
            {
                return Task.FromResult(PluginPageResult<PluginPageRows>.Error(
                    RowsResult.ErrorMessage ?? "error"));
            }

            var rows = RowsResult.Value ?? [];
            return Task.FromResult(PluginPageResult<PluginPageRows>.Success(
                new PluginPageRows(rows, rows.Count)));
        }
    }

    /// <summary>Answers <see cref="Known"/> for any module and records each lookup.</summary>
    private sealed class StubFileStorage : IFileStorageService
    {
        public Dictionary<string, PluginFileReference> Known { get; } = [];

        public List<(string Module, string[] References)> Calls { get; } = [];

        public Task<FileBulkDeleteResult> DeleteAllForModuleAsync(string ownerModuleId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, PluginFileReference>> GetDisplayInfoAsync(
            string ownerModuleId, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
        {
            Calls.Add((ownerModuleId, references.ToArray()));
            return Task.FromResult<IReadOnlyDictionary<string, PluginFileReference>>(
                Known.Where(k => references.Contains(k.Key)).ToDictionary(k => k.Key, k => k.Value));
        }

        public Task<FileStoreResult> StoreAsync(string ownerModuleId, string pageKey, string clientFileName, Stream content,
            FileStoreRules? rules = null, string? uploaderUserId = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<StoredFile?> FindAsync(string reference, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(StoredFile file, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> DeleteAsync(string ownerModuleId, string reference, string? actor, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>No stored preference: the view falls back to its default column visibility.</summary>
    private sealed class NoColumnPreferences : IPluginPageColumnPreferenceService
    {
        public Task<PluginPageColumnPreferenceState?> GetAsync(
            string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
            => Task.FromResult<PluginPageColumnPreferenceState?>(null);

        public Task SetAsync(
            string userId, string moduleId, string pageKey,
            IReadOnlyCollection<string> hidden, IReadOnlyCollection<string>? order,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ResetAsync(string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class RecordingColumnPreferences : IPluginPageColumnPreferenceService
    {
        public List<(string UserId, string ModuleId, string PageKey, string[] Hidden, string[]? Order)> Calls { get; } = [];

        public Task<PluginPageColumnPreferenceState?> GetAsync(
            string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
            => Task.FromResult<PluginPageColumnPreferenceState?>(null);

        public Task SetAsync(
            string userId, string moduleId, string pageKey,
            IReadOnlyCollection<string> hidden, IReadOnlyCollection<string>? order,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((userId, moduleId, pageKey, hidden.ToArray(), order?.ToArray()));
            return Task.CompletedTask;
        }

        public List<(string UserId, string ModuleId, string PageKey)> Resets { get; } = [];

        public Task ResetAsync(string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
        {
            Resets.Add((userId, moduleId, pageKey));
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// The controllers only call <see cref="UserManager{TUser}.GetUserId"/>, which reads the
    /// principal's claims and never touches the store, so one shared, stateless instance is enough.
    /// </summary>
    private static readonly UnusedUserStore SharedUserStore = new();

    private static readonly UserManager<ApplicationUser> SharedUserManager = new(
            SharedUserStore,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);

    private sealed class UnusedUserStore : IUserStore<ApplicationUser>
    {
        public void Dispose() { }
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken ct) => throw new NotSupportedException();
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken ct) => throw new NotSupportedException();
        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct) => throw new NotSupportedException();
    }
}
