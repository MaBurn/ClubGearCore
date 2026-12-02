using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ClubGear.Controllers;

[Authorize]
[Route("plugin-pages/{moduleId}/{pageKey}")]
public sealed class PluginPageController : Controller
{
    private readonly IPluginPageService _pluginPageService;
    private readonly IPluginPageColumnPreferenceService _columnPreferenceService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFileStorageService _fileStorageService;

    public PluginPageController(
        IPluginPageService pluginPageService,
        IPluginPageColumnPreferenceService columnPreferenceService,
        UserManager<ApplicationUser> userManager,
        IFileStorageService fileStorageService)
    {
        _pluginPageService = pluginPageService;
        _columnPreferenceService = columnPreferenceService;
        _userManager = userManager;
        _fileStorageService = fileStorageService;
    }

    /// <summary>The references in a file-column cell, separated by comma or whitespace.</summary>
    public static IReadOnlyList<string> SplitFileReferences(string? cell)
        => string.IsNullOrWhiteSpace(cell)
            ? []
            : cell.Replace(',', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string moduleId,
        string pageKey,
        string? q = null,
        string? sort = null,
        string? dir = null,
        int page = 1,
        int? size = null,
        CancellationToken cancellationToken = default)
    {
        var definitionResult = await _pluginPageService.GetPageDefinitionAsync(
            moduleId, pageKey, User, cancellationToken);

        if (definitionResult.IsForbidden)
            return Forbid();
        if (definitionResult.IsNotFound || definitionResult.Value is null)
            return NotFound();

        var query = new PluginPageQuery
        {
            FilterValue = q,
            SortKey = sort,
            SortDirection = string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase)
                ? PluginSortDirection.Descending
                : PluginSortDirection.Ascending,
            Page = page,
            PageSize = size
        };

        var rowsResult = await _pluginPageService.GetRowsPageAsync(
            moduleId, pageKey, User, query, cancellationToken);

        if (rowsResult.IsForbidden)
            return Forbid();
        if (rowsResult.IsNotFound)
            return NotFound();

        var result = rowsResult.Value
            ?? new PluginPageRows(Array.Empty<IReadOnlyDictionary<string, string?>>(), 0);

        var userId = _userManager.GetUserId(User);
        var columnPreference = userId is null
            ? null
            : await _columnPreferenceService.GetAsync(userId, moduleId, pageKey, cancellationToken);

        var view = new PluginPageIndexViewModel(
            definitionResult.Value,
            result.Rows,
            moduleId,
            q,
            query.SortKey,
            query.SortDirection,
            query.Page,
            definitionResult.Value.GroupLayout is null ? query.PageSize ?? definitionResult.Value.DefaultPageSize : null,
            result.TotalCount,
            columnPreference,
            await LoadFilesAsync(moduleId, definitionResult.Value, result.Rows, cancellationToken));

        return View(view);
    }

    [HttpGet("detail/{entityKey}")]
    public async Task<IActionResult> Detail(
        string moduleId,
        string pageKey,
        string entityKey,
        CancellationToken cancellationToken = default)
    {
        var definitionResult = await _pluginPageService.GetPageDefinitionAsync(
            moduleId, pageKey, User, cancellationToken);

        if (definitionResult.IsForbidden)
            return Forbid();
        if (definitionResult.IsNotFound || definitionResult.Value is null)
            return NotFound();

        var rowsResult = await _pluginPageService.GetRowsAsync(
            moduleId, pageKey, User, filterValue: null, entityKey: entityKey, cancellationToken);

        if (rowsResult.IsForbidden)
            return Forbid();
        if (rowsResult.IsNotFound || rowsResult.Value is null || rowsResult.Value.Count == 0)
            return NotFound();

        var row = rowsResult.Value[0];
        var files = await LoadFilesAsync(moduleId, definitionResult.Value, [row], cancellationToken);
        return View((definitionResult.Value, row, moduleId, entityKey, files));
    }

    /// <summary>
    /// CORE-02. Display data for the references in the file columns and file header fields of <paramref name="rows"/>,
    /// limited to files this module owns. Plugin row data is untrusted: the views render only what
    /// this lookup returns.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, PluginFileReference>> LoadFilesAsync(
        string moduleId,
        PluginPageDefinition definition,
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows,
        CancellationToken cancellationToken)
    {
        var references = definition.Columns
            .Concat(definition.GroupLayout?.HeaderFields ?? [])
            .Where(column => column.IsFileColumn)
            .SelectMany(column => rows.SelectMany(row =>
                SplitFileReferences(row.TryGetValue(column.Key, out var cell) ? cell : null)))
            .ToList();

        return references.Count == 0
            ? new Dictionary<string, PluginFileReference>()
            : await _fileStorageService.GetDisplayInfoAsync(moduleId, references, cancellationToken);
    }
}

/// <summary>
/// What the plugin page list view renders. Replaces the previous four-element tuple, which had
/// no room for the paging and sorting state introduced with contract 1.11.0.
/// </summary>
public sealed record PluginPageIndexViewModel(
    PluginPageDefinition Definition,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows,
    string ModuleId,
    string? Filter,
    string? SortKey,
    PluginSortDirection SortDirection,
    int Page,
    int? PageSize,
    int TotalCount,
    PluginPageColumnPreferenceState? ColumnPreference = null,
    IReadOnlyDictionary<string, PluginFileReference>? Files = null)
{
    public bool IsPaged => PageSize is > 0;

    public int PageCount => IsPaged
        ? Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize!.Value))
        : 1;

    public bool HasPreviousPage => IsPaged && Page > 1;

    public bool HasNextPage => IsPaged && Page < PageCount;

    /// <summary>1-based index of the first row on this page, for the "x–y of z" label.</summary>
    public int FirstRowNumber => TotalCount == 0
        ? 0
        : (IsPaged ? ((Page - 1) * PageSize!.Value) + 1 : 1);

    public int LastRowNumber => TotalCount == 0
        ? 0
        : (IsPaged ? Math.Min(Page * PageSize!.Value, TotalCount) : TotalCount);
}
