using System.Text.Json;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubGear.Controllers.Api;

[ApiController]
[Route("api/plugin/page-commands")]
[Authorize]
public sealed class PluginPageApiController : ControllerBase
{
    /// <summary>CORE-56. The rate limiter policy of <see cref="SearchMembers"/>, registered in Program.cs.</summary>
    public const string MemberSearchRateLimitPolicy = "plugin-member-search";

    // CORE-56. Longest picker query accepted; names and member numbers are far shorter.
    private const int MaxMemberSearchQueryLength = 100;

    private readonly IPluginPageService _pluginPageService;
    private readonly IPluginPageColumnPreferenceService _columnPreferenceService;
    private readonly UserManager<ApplicationUser> _userManager;

    public PluginPageApiController(
        IPluginPageService pluginPageService,
        IPluginPageColumnPreferenceService columnPreferenceService,
        UserManager<ApplicationUser> userManager)
    {
        _pluginPageService = pluginPageService;
        _columnPreferenceService = columnPreferenceService;
        _userManager = userManager;
    }

    // One user's column choice (hidden keys plus the full column order) for one generic list page,
    // or, with reset = true, its deletion so the plugin's defaults apply again;
    // keyed by (signed-in user, moduleId, pageKey). No permission check beyond [Authorize]:
    // visibility is a personal display preference, not an authorization boundary — the page's own
    // ListPermission already gated whether this user may see the page (and therefore its data) at
    // all. The plugin is never called here: the service caps the input, and rendering drops
    // unknown keys and keeps locked columns visible.
    [HttpPost("column-preferences")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetColumnPreferences(
        [FromBody] PluginPageColumnPreferenceRequest body,
        CancellationToken cancellationToken = default)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.ModuleId) || body.ModuleId.Length > MaxIdentifierLength
            || string.IsNullOrWhiteSpace(body.PageKey) || body.PageKey.Length > MaxIdentifierLength)
        {
            return BadRequest(new PluginCommandResult(false, "error", "Ungültige Anfrage."));
        }

        if (body.Reset)
        {
            await _columnPreferenceService.ResetAsync(userId, body.ModuleId, body.PageKey, cancellationToken);
        }
        else
        {
            await _columnPreferenceService.SetAsync(
                userId, body.ModuleId, body.PageKey, body.HiddenColumns ?? [], body.ColumnOrder, cancellationToken);
        }

        return Ok();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteCommand(
        [FromBody] PluginPageCommandRequest body,
        CancellationToken cancellationToken = default)
    {
        var arguments = body.Arguments
            ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var result = await _pluginPageService.ExecuteCommandAsync(
            body.ModuleId,
            body.PageKey,
            body.CommandKey,
            body.EntityKey,
            arguments,
            [],
            User,
            cancellationToken);

        return ToActionResult(result);
    }

    // CORE-02. The same command, sent as multipart: form field "payload" carries the JSON body of
    // ExecuteCommand, each file is posted under the key of its File field. The service validates,
    // stores and compensates; this action only unpacks the form.
    // ponytail: MVC buffers the form (at most MaxRequestBytes); switch to MultipartReader streaming
    // if the cap rises.
    [HttpPost("upload")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(FileStorageLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileStorageLimits.MaxRequestBytes)]
    public async Task<IActionResult> ExecuteCommandWithFiles(
        [FromForm] string payload,
        CancellationToken cancellationToken = default)
    {
        PluginPageCommandRequest? body;
        try
        {
            body = JsonSerializer.Deserialize<PluginPageCommandRequest>(payload, PayloadJsonOptions);
        }
        catch (JsonException)
        {
            body = null;
        }

        if (body is null
            || string.IsNullOrWhiteSpace(body.ModuleId)
            || string.IsNullOrWhiteSpace(body.PageKey)
            || string.IsNullOrWhiteSpace(body.CommandKey))
        {
            return BadRequest(new PluginCommandResult(false, "error", "Ungültige Anfrage."));
        }

        var uploads = Request.Form.Files
            .Select(file => new PluginPageUpload(file.Name, file.FileName, file.OpenReadStream()))
            .ToList();

        var result = await _pluginPageService.ExecuteCommandAsync(
            body.ModuleId,
            body.PageKey,
            body.CommandKey,
            body.EntityKey,
            body.Arguments ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            uploads,
            User,
            cancellationToken);

        return ToActionResult(result);
    }

    // CORE-56. The Member picker of a plugin page command. POST with a JSON body, so names never
    // reach query strings or access logs, and no-store, so no cache keeps the answer. The service
    // checks that the field is a Member field of a declared command and that the user may run it;
    // the answer is id and display name only. Neither the query nor the search is logged or audited.
    [HttpPost("/api/plugin/page-member-search")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(MemberSearchRateLimitPolicy)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SearchMembers(
        [FromBody] PluginPageMemberSearchRequest body,
        CancellationToken cancellationToken = default)
    {
        if (!IsIdentifier(body.ModuleId) || !IsIdentifier(body.PageKey)
            || !IsIdentifier(body.CommandKey) || !IsIdentifier(body.FieldKey)
            || body.Query?.Length > MaxMemberSearchQueryLength)
        {
            return BadRequest(new PluginCommandResult(false, "error", "Ungültige Anfrage."));
        }

        var result = await _pluginPageService.SearchMembersAsync(
            body.ModuleId, body.PageKey, body.CommandKey, body.FieldKey, body.Query, User, cancellationToken);

        if (result.IsNotFound)
            return NotFound(new PluginCommandResult(false, "not-found", "Feld nicht gefunden."));

        if (result.IsForbidden)
            return StatusCode(StatusCodes.Status403Forbidden,
                new PluginCommandResult(false, "forbidden", "Keine Berechtigung."));

        if (!result.IsSuccess || result.Value is null)
            return BadRequest(new PluginCommandResult(false, "error", result.ErrorMessage ?? "Suche fehlgeschlagen."));

        return Ok(result.Value);
    }

    private static bool IsIdentifier(string? value)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= MaxIdentifierLength;

    // The MaxLength of PluginPageColumnPreference.ModuleId and PageKey.
    private const int MaxIdentifierLength = 200;

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web);

    private IActionResult ToActionResult(PluginPageResult<PluginCommandResult> result)
    {
        if (result.IsNotFound)
            return NotFound(new PluginCommandResult(false, "not-found", "Seite oder Befehl nicht gefunden."));

        if (result.IsForbidden)
            return StatusCode(StatusCodes.Status403Forbidden,
                new PluginCommandResult(false, "forbidden", "Keine Berechtigung."));

        if (!result.IsSuccess || result.Value is null)
            return BadRequest(new PluginCommandResult(false, "error", result.ErrorMessage ?? "Befehl fehlgeschlagen."));

        if (!result.Value.Success)
            return BadRequest(result.Value);

        return Ok(result.Value);
    }
}

public sealed record PluginPageCommandRequest(
    string ModuleId,
    string PageKey,
    string CommandKey,
    string? EntityKey = null,
    Dictionary<string, string>? Arguments = null);

public sealed record PluginPageMemberSearchRequest(
    string ModuleId,
    string PageKey,
    string CommandKey,
    string FieldKey,
    string? Query = null);

public sealed record PluginPageColumnPreferenceRequest(
    string ModuleId,
    string PageKey,
    List<string>? HiddenColumns = null,
    List<string>? ColumnOrder = null,
    bool Reset = false);
