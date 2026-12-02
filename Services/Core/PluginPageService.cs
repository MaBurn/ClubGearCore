using System.Security.Claims;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Plugins.Runtime;

namespace ClubGear.Services.Core;

public sealed class PluginPageService : IPluginPageService
{
    private readonly IPluginRegistryReader _pluginRegistryReader;
    private readonly IPluginContributionActivator _contributionActivator;
    private readonly IPluginRuntimeAdapter _pluginRuntimeAdapter;
    private readonly IFileStorageService _fileStorageService;
    private readonly ILogger<PluginPageService> _logger;

    public PluginPageService(
        IPluginRegistryReader pluginRegistryReader,
        IPluginContributionActivator contributionActivator,
        IPluginRuntimeAdapter pluginRuntimeAdapter,
        IFileStorageService fileStorageService,
        ILogger<PluginPageService> logger)
    {
        _pluginRegistryReader = pluginRegistryReader;
        _contributionActivator = contributionActivator;
        _pluginRuntimeAdapter = pluginRuntimeAdapter;
        _fileStorageService = fileStorageService;
        _logger = logger;
    }

    public async Task<PluginPageResult<PluginPageDefinition>> GetPageDefinitionAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentNullException.ThrowIfNull(user);

        var resolved = ResolveProvider<PluginPageDefinition>(moduleId, pageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            return resolved.NotFound;
        }

        var provider = lease.Instance;
        var module = resolved.Module;

        try
        {
            var definition = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetPageDefinitionAsync(bridge.Host, token),
                isolatedDelegate: provider!.GetPageDefinitionAsync,
                cancellationToken: ct);

            var bridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
            if (definition.ListPermission is not null
                && !await bridge.HasPermissionAsync(definition.ListPermission, ct))
            {
                return PluginPageResult<PluginPageDefinition>.Forbidden();
            }

            // CORE-39. Display only: a command the user may not run is not rendered anywhere.
            // ExecuteCommandAsync still checks the provider's unfiltered definition.
            var granted = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var permission in definition.Commands
                .Select(command => command.RequiredPermission)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal))
            {
                granted[permission] = await bridge.HasPermissionAsync(permission, ct);
            }

            var permitted = definition.Commands
                .Where(command => command.RequiredPermission is null || granted[command.RequiredPermission])
                .ToList();

            return PluginPageResult<PluginPageDefinition>.Success(definition with { Commands = permitted });
        }
        catch (PluginPermissionDeniedException)
        {
            return PluginPageResult<PluginPageDefinition>.Forbidden();
        }
        catch (UserFriendlyException ex)
        {
            _logger.LogWarning(ex, "GetPageDefinitionAsync fehlgeschlagen fuer Modul {ModuleId}, Seite {PageKey}.", moduleId, pageKey);
            return PluginPageResult<PluginPageDefinition>.Error(ex.Message);
        }
    }

    public async Task<PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>> GetRowsAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        string? filterValue,
        string? entityKey,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentNullException.ThrowIfNull(user);

        var resolved = ResolveProvider<IReadOnlyList<IReadOnlyDictionary<string, string?>>>(moduleId, pageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            return resolved.NotFound;
        }

        var provider = lease.Instance;
        var module = resolved.Module;

        try
        {
            var definition = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetPageDefinitionAsync(bridge.Host, token),
                isolatedDelegate: provider!.GetPageDefinitionAsync,
                cancellationToken: ct);

            if (definition.ListPermission is not null)
            {
                var bridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
                if (!await bridge.HasPermissionAsync(definition.ListPermission, ct))
                {
                    return PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Forbidden();
                }
            }

            var rows = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetRowsAsync(bridge.Host, filterValue, entityKey, token),
                isolatedDelegate: provider!.GetRowsAsync,
                cancellationToken: ct);

            // A plugin that answers null keeps today's "not found" handling in the controller.
            return PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Success(rows is null
                ? rows!
                : PluginPageRenderRules.NormalizeRows(rows, module!.Manifest.RequiredContractVersion));
        }
        catch (PluginPermissionDeniedException)
        {
            return PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Forbidden();
        }
        catch (UserFriendlyException ex)
        {
            _logger.LogWarning(ex, "GetRowsAsync fehlgeschlagen fuer Modul {ModuleId}, Seite {PageKey}.", moduleId, pageKey);
            return PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>.Error(ex.Message);
        }
    }

    /// <summary>
    /// Upper bound on rows per request. A plugin may advertise any DefaultPageSize and a user
    /// may put anything in the query string; neither gets to ask the plugin for a million rows.
    /// </summary>
    public const int MaxPageSize = 200;

    public async Task<PluginPageResult<PluginPageRows>> GetRowsPageAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        PluginPageQuery query,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(query);

        var resolved = ResolveProvider<PluginPageRows>(moduleId, pageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            return resolved.NotFound;
        }

        var provider = lease.Instance;
        var module = resolved.Module;

        try
        {
            var definition = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetPageDefinitionAsync(bridge.Host, token),
                isolatedDelegate: provider!.GetPageDefinitionAsync,
                cancellationToken: ct);

            if (definition.ListPermission is not null)
            {
                var bridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
                if (!await bridge.HasPermissionAsync(definition.ListPermission, ct))
                {
                    return PluginPageResult<PluginPageRows>.Forbidden();
                }
            }

            var effectiveQuery = Clamp(query, definition);

            var rows = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetRowsPageAsync(bridge.Host, effectiveQuery, token),
                isolatedDelegate: provider!.GetRowsPageAsync,
                cancellationToken: ct);

            return PluginPageResult<PluginPageRows>.Success(rows?.Rows is null
                ? rows!
                : rows with { Rows = PluginPageRenderRules.NormalizeRows(rows.Rows, module!.Manifest.RequiredContractVersion) });
        }
        catch (PluginPermissionDeniedException)
        {
            return PluginPageResult<PluginPageRows>.Forbidden();
        }
        catch (UserFriendlyException ex)
        {
            _logger.LogWarning(ex, "GetRowsPageAsync fehlgeschlagen fuer Modul {ModuleId}, Seite {PageKey}.", moduleId, pageKey);
            return PluginPageResult<PluginPageRows>.Error(ex.Message);
        }
    }

    /// <summary>
    /// Normalises the request before it reaches the plugin: page size within bounds, page at
    /// least 1, and a sort key the definition actually marked sortable. A plugin should never
    /// have to defend against a hand-edited query string. Sorting by an
    /// <see cref="PluginPageColumn.IsDateColumn"/> column sets <see cref="PluginPageQuery.SortAsDate"/>;
    /// an <see cref="PluginPageColumn.IsSignedAmountColumn"/> column that is no date column sets
    /// <see cref="PluginPageQuery.SortAsNumber"/>.
    /// A page with a <see cref="PluginPageDefinition.GroupLayout"/> is never paged, so no group is split.
    /// </summary>
    internal static PluginPageQuery Clamp(PluginPageQuery query, PluginPageDefinition definition)
    {
        var requestedSize = query.PageSize ?? definition.DefaultPageSize;

        int? pageSize = requestedSize is > 0 && definition.GroupLayout is null
            ? Math.Min(requestedSize.Value, MaxPageSize)
            : null;

        var sortColumn = string.IsNullOrWhiteSpace(query.SortKey)
            ? null
            : definition.Columns.FirstOrDefault(c => c.Sortable
                && string.Equals(c.Key, query.SortKey, StringComparison.OrdinalIgnoreCase));

        return query with
        {
            PageSize = pageSize,
            Page = query.Page < 1 ? 1 : query.Page,
            SortKey = sortColumn is null ? null : query.SortKey,
            SortAsDate = sortColumn?.IsDateColumn == true,
            SortAsNumber = sortColumn is { IsSignedAmountColumn: true, IsDateColumn: false }
        };
    }

    public async Task<PluginPageResult<PluginCommandResult>> ExecuteCommandAsync(
        string moduleId,
        string pageKey,
        string commandKey,
        string? entityKey,
        IReadOnlyDictionary<string, string> arguments,
        IReadOnlyList<PluginPageUpload> uploads,
        ClaimsPrincipal user,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandKey);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(uploads);
        ArgumentNullException.ThrowIfNull(user);

        var resolved = ResolveProvider<PluginCommandResult>(moduleId, pageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            return resolved.NotFound;
        }

        var provider = lease.Instance;
        var module = resolved.Module;

        try
        {
            var definition = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetPageDefinitionAsync(bridge.Host, token),
                isolatedDelegate: provider!.GetPageDefinitionAsync,
                cancellationToken: ct);

            var command = definition.Commands.FirstOrDefault(c =>
                string.Equals(c.Key, commandKey, StringComparison.OrdinalIgnoreCase));

            // CORE-02. The host only renders declared commands, but a hand-crafted request could
            // name any key; an undeclared command has no schema and no permission to check, so it
            // is never dispatched. The page's ListPermission gates commands like it gates the page.
            if (command is null)
            {
                return PluginPageResult<PluginCommandResult>.NotFound();
            }

            if (definition.ListPermission is not null)
            {
                var bridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
                if (!await bridge.HasPermissionAsync(definition.ListPermission, ct))
                {
                    return PluginPageResult<PluginCommandResult>.Forbidden();
                }
            }

            if (command.RequiredPermission is not null)
            {
                var bridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
                if (!await bridge.HasPermissionAsync(command.RequiredPermission, ct))
                {
                    return PluginPageResult<PluginCommandResult>.Forbidden();
                }
            }

            var fileFields = (command.Schema ?? [])
                .Where(field => field.InputType == PluginSchemaFieldType.File)
                .DistinctBy(field => field.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(field => field.Key, StringComparer.OrdinalIgnoreCase);

            var rejection = ValidateUploads(fileFields, uploads);
            if (rejection is not null)
            {
                return PluginPageResult<PluginCommandResult>.Success(rejection);
            }

            // CORE-02. A File field's value is only ever what the host stored in this request.
            var effectiveArguments = arguments
                .Where(argument => !fileFields.ContainsKey(argument.Key))
                .ToDictionary(argument => argument.Key, argument => argument.Value);

            // Every file stored below is removed again unless the command succeeds (step 10).
            var stored = new List<PluginFileReference>();
            PluginCommandResult result;
            try
            {
                foreach (var (key, field) in fileFields)
                {
                    var references = new List<PluginFileReference>();
                    foreach (var upload in uploads.Where(u => string.Equals(u.FieldKey, key, StringComparison.OrdinalIgnoreCase)))
                    {
                        var outcome = await _fileStorageService.StoreAsync(
                            moduleId,
                            pageKey,
                            upload.FileName,
                            upload.Content,
                            new FileStoreRules(field.File?.MaxBytesPerFile, field.File?.AllowedContentTypes),
                            user.FindFirstValue(ClaimTypes.NameIdentifier),
                            ct);

                        if (outcome.File is null)
                        {
                            await DeleteStoredAsync(moduleId, stored, user);
                            return PluginPageResult<PluginCommandResult>.Success(
                                ValidationFailed(new PluginFieldError(field.Key, outcome.Error ?? "Die Datei wurde abgelehnt.", "file-rejected")));
                        }

                        stored.Add(outcome.File);
                        references.Add(outcome.File);
                    }

                    if (references.Count > 0)
                    {
                        effectiveArguments[field.Key] = PluginFileReference.ToArgument(references);
                    }
                }

                result = await _pluginRuntimeAdapter.InvokeAsync(
                    module!,
                    user,
                    (bridge, token) => provider!.ExecuteCommandAsync(bridge.Host, commandKey, entityKey, effectiveArguments, token),
                    isolatedDelegate: provider!.ExecuteCommandAsync,
                    cancellationToken: ct);
            }
            catch
            {
                await DeleteStoredAsync(moduleId, stored, user);
                throw;
            }

            if (!result.Success)
            {
                await DeleteStoredAsync(moduleId, stored, user);
            }

            return PluginPageResult<PluginCommandResult>.Success(result);
        }
        catch (PluginPermissionDeniedException)
        {
            return PluginPageResult<PluginCommandResult>.Forbidden();
        }
        catch (UserFriendlyException ex)
        {
            _logger.LogWarning(ex, "ExecuteCommandAsync fehlgeschlagen fuer Modul {ModuleId}, Seite {PageKey}, Befehl {CommandKey}.", moduleId, pageKey, commandKey);
            return PluginPageResult<PluginCommandResult>.Error(ex.Message);
        }
    }

    /// <summary>CORE-56. Picker results per search; the facade clamps to 1..20 anyway.</summary>
    private const int MemberSearchLimit = 10;

    public async Task<PluginPageResult<IReadOnlyList<PluginMemberOption>>> SearchMembersAsync(
        string moduleId,
        string pageKey,
        string commandKey,
        string fieldKey,
        string? query,
        ClaimsPrincipal user,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldKey);
        ArgumentNullException.ThrowIfNull(user);

        var resolved = ResolveProvider<IReadOnlyList<PluginMemberOption>>(moduleId, pageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            return resolved.NotFound;
        }

        var provider = lease.Instance;
        var module = resolved.Module;

        try
        {
            var definition = await _pluginRuntimeAdapter.InvokeAsync(
                module!,
                user,
                (bridge, token) => provider!.GetPageDefinitionAsync(bridge.Host, token),
                isolatedDelegate: provider!.GetPageDefinitionAsync,
                cancellationToken: ct);

            // The search is bound to a Member field of a declared command, so it cannot be used as
            // a general member directory: it needs exactly the permissions that running the command does.
            var command = definition.Commands.FirstOrDefault(c =>
                string.Equals(c.Key, commandKey, StringComparison.OrdinalIgnoreCase));
            var isMemberField = command?.Schema?.Any(field =>
                field.InputType == PluginSchemaFieldType.Member
                && string.Equals(field.Key, fieldKey, StringComparison.OrdinalIgnoreCase)) == true;
            if (!isMemberField)
            {
                return PluginPageResult<IReadOnlyList<PluginMemberOption>>.NotFound();
            }

            var searchBridge = _pluginRuntimeAdapter.CreateBridge(module!, user);
            if ((definition.ListPermission is not null && !await searchBridge.HasPermissionAsync(definition.ListPermission, ct))
                || (command!.RequiredPermission is not null && !await searchBridge.HasPermissionAsync(command.RequiredPermission, ct)))
            {
                return PluginPageResult<IReadOnlyList<PluginMemberOption>>.Forbidden();
            }

            var options = await searchBridge.Host.MemberSearch.SearchAsync(query, MemberSearchLimit, ct);
            return PluginPageResult<IReadOnlyList<PluginMemberOption>>.Success(options);
        }
        catch (PluginPermissionDeniedException)
        {
            return PluginPageResult<IReadOnlyList<PluginMemberOption>>.Forbidden();
        }
        catch (UserFriendlyException ex)
        {
            // Never the query: it is a name.
            _logger.LogWarning(ex, "SearchMembersAsync fehlgeschlagen fuer Modul {ModuleId}, Seite {PageKey}, Befehl {CommandKey}.", moduleId, pageKey, commandKey);
            return PluginPageResult<IReadOnlyList<PluginMemberOption>>.Error(ex.Message);
        }
    }

    /// <summary>
    /// CORE-02. How long the owning plugin may take to answer <see cref="IPluginPageProvider.CanReadFileAsync"/>
    /// before the download is denied. Settable for tests only.
    /// </summary>
    internal TimeSpan FileReadCheckTimeout { get; init; } = TimeSpan.FromSeconds(5);

    public async Task<PluginPageResult<PluginFileDownload>> OpenFileAsync(
        string reference,
        ClaimsPrincipal user,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var file = await _fileStorageService.FindAsync(reference, ct);
        if (file is null)
        {
            return PluginPageResult<PluginFileDownload>.NotFound();
        }

        // Fail closed: nobody can answer the read check for an inactive plugin or a missing provider.
        var resolved = ResolveProvider<PluginFileDownload>(file.OwnerModuleId, file.PageKey, user);
        await using var lease = resolved.Lease;
        if (resolved.NotFound is not null)
        {
            _logger.LogInformation(
                "Datei {Reference} nicht ausgeliefert: kein aktiver Seiten-Provider fuer Modul {ModuleId}, Seite {PageKey}.",
                file.Reference, file.OwnerModuleId, file.PageKey);
            return resolved.NotFound;
        }

        var provider = lease.Instance!;
        bool allowed;
        try
        {
            // ponytail: one plugin call per download; batch or cache the decision if pages start
            // rendering many thumbnails per request.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(FileReadCheckTimeout);

            // WaitAsync also abandons a plugin that ignores the token.
            allowed = await _pluginRuntimeAdapter.InvokeAsync(
                    resolved.Module!,
                    user,
                    (bridge, token) => provider.CanReadFileAsync(bridge.Host, file.Reference, token),
                    isolatedDelegate: provider.CanReadFileAsync,
                    cancellationToken: timeout.Token)
                .WaitAsync(timeout.Token);
        }
        catch (Exception exception)
        {
            // Exception, timeout, isolation violation, deactivation in progress: all deny.
            _logger.LogWarning(
                exception,
                "Lesepruefung fuer Datei {Reference} in Modul {ModuleId} fehlgeschlagen; Zugriff verweigert.",
                file.Reference, file.OwnerModuleId);
            return PluginPageResult<PluginFileDownload>.NotFound();
        }

        if (!allowed)
        {
            _logger.LogInformation(
                "Datei {Reference} nicht ausgeliefert: Modul {ModuleId} verweigert den Lesezugriff.",
                file.Reference, file.OwnerModuleId);
            return PluginPageResult<PluginFileDownload>.NotFound();
        }

        Stream? content;
        try
        {
            content = await _fileStorageService.OpenReadAsync(file, ct);
        }
        catch (FileStorageBackendUnavailableException exception)
        {
            _logger.LogError(
                exception,
                "Datei {Reference}: der aufgezeichnete Dateispeicher {Backend} ist nicht verfuegbar.",
                file.Reference, exception.Backend);
            return PluginPageResult<PluginFileDownload>.Error(exception.Message);
        }

        if (content is null)
        {
            _logger.LogWarning(
                "Datei {Reference}: der Dateispeicher {Backend} haelt keine Daten.",
                file.Reference, file.Backend);
            return PluginPageResult<PluginFileDownload>.NotFound();
        }

        return PluginPageResult<PluginFileDownload>.Success(
            new PluginFileDownload(file.FileName, file.ContentType, content));
    }

    /// <summary>
    /// CORE-02. Checks the uploads against the command's File fields before anything is stored:
    /// only declared File keys, required fields present, at most the field's (and the host's) count.
    /// Size and type are checked per file when it is stored.
    /// </summary>
    private static PluginCommandResult? ValidateUploads(
        IReadOnlyDictionary<string, PluginFieldSchema> fileFields,
        IReadOnlyList<PluginPageUpload> uploads)
    {
        var errors = new List<PluginFieldError>();

        foreach (var key in uploads.Select(u => u.FieldKey).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!fileFields.ContainsKey(key))
            {
                errors.Add(new PluginFieldError(key, "Dieses Feld nimmt keine Dateien an.", "file-field-unknown"));
            }
        }

        foreach (var field in fileFields.Values)
        {
            var count = uploads.Count(u => string.Equals(u.FieldKey, field.Key, StringComparison.OrdinalIgnoreCase));
            var maxFiles = Math.Clamp(field.File?.MaxFiles ?? 1, 1, FileStorageLimits.MaxFilesPerField);

            if (field.Required && count == 0)
            {
                errors.Add(new PluginFieldError(field.Key, "Bitte eine Datei auswählen.", "required"));
            }
            else if (count > maxFiles)
            {
                errors.Add(new PluginFieldError(field.Key, $"Höchstens {maxFiles} Datei(en) erlaubt.", "file-count"));
            }
        }

        return errors.Count == 0 ? null : ValidationFailed([.. errors]);
    }

    private static PluginCommandResult ValidationFailed(params PluginFieldError[] errors)
        => new(false, "validation", "Bitte prüfe die hervorgehobenen Felder.", errors);

    /// <summary>
    /// CORE-02 compensation: files stored for a command that then failed are removed again. A file
    /// that cannot be removed is logged by reference and does not hide the command's own outcome.
    /// </summary>
    private async Task DeleteStoredAsync(string moduleId, IReadOnlyList<PluginFileReference> stored, ClaimsPrincipal user)
    {
        foreach (var file in stored)
        {
            try
            {
                await _fileStorageService.DeleteAsync(moduleId, file.Reference, user.Identity?.Name, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Datei {Reference} aus einem fehlgeschlagenen Befehl konnte nicht entfernt werden.", file.Reference);
            }
        }
    }

    public bool HasPage(string moduleId, string pageKey)
    {
        if (string.IsNullOrWhiteSpace(moduleId) || string.IsNullOrWhiteSpace(pageKey))
        {
            return false;
        }

        var module = _pluginRegistryReader.GetModule(moduleId);
        return module is not null && FindPageContribution(module, pageKey) is not null;
    }

    private (PluginContributionLease<IPluginPageProvider> Lease, IPluginModule? Module, PluginPageResult<T>? NotFound)
        ResolveProvider<T>(string moduleId, string pageKey, ClaimsPrincipal user)
    {
        var module = _pluginRegistryReader.GetModule(moduleId);
        if (module is null)
        {
            return (PluginContributionLease<IPluginPageProvider>.Empty(moduleId, pageKey, "Plugin nicht aktiv."), null, PluginPageResult<T>.NotFound());
        }

        var contribution = FindPageContribution(module, pageKey);

        if (contribution is null)
        {
            return (
                PluginContributionLease<IPluginPageProvider>.Empty(moduleId, pageKey, "Kein Seiten-Provider deklariert."),
                null,
                PluginPageResult<T>.NotFound());
        }

        var lease = _contributionActivator.Rent<IPluginPageProvider>(moduleId, contribution.ProviderType, user);
        if (lease.Instance is null)
        {
            // CORE-18. The page still reports "not found" so a broken plugin cannot take the page
            // down, but the reason no longer disappears.
            _logger.LogWarning(
                "Seiten-Provider '{ProviderType}' aus Modul {ModuleId} konnte nicht erzeugt werden: {Reason}",
                contribution.ProviderType,
                moduleId,
                lease.Error);
            return (lease, null, PluginPageResult<T>.NotFound());
        }

        return (lease, module, null);
    }

    private static PluginPageProviderContribution? FindPageContribution(IPluginModule module, string pageKey)
    {
        var contributions = GetPageProviderContributions(module);

        // A module serving one page key per provider is matched by key. A module that never
        // declared PageKey (pre-1.14.0 shape: exactly one provider for the whole module) keeps
        // resolving the same way it always did, regardless of which page key was requested.
        return contributions
            .Where(c => string.Equals(c.PageKey, pageKey, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Order)
            .ThenBy(c => c.ProviderType, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault()
            ?? contributions
                .Where(c => c.PageKey is null)
                .OrderBy(c => c.Order)
                .ThenBy(c => c.ProviderType, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
    }

    private static IReadOnlyList<PluginPageProviderContribution> GetPageProviderContributions(IPluginModule module)
    {
        var sink = new ContributionSink();
        module.RegisterContributions(sink);
        return sink.PageProviders;
    }

    private sealed class ContributionSink : IPluginContributionSink
    {
        private readonly List<PluginPageProviderContribution> _pageProviders = new();

        public IReadOnlyList<PluginPageProviderContribution> PageProviders => _pageProviders;

        public void AddRoute(PluginRouteContribution contribution)
        {
        }

        public void AddService(PluginServiceContribution contribution)
        {
        }

        public void AddMemberProvider(PluginMemberProviderContribution contribution)
        {
        }

        public void AddBackgroundJob(PluginBackgroundJobContribution contribution)
        {
        }

        public void AddAdminPanelProvider(PluginAdminPanelProviderContribution contribution)
        {
        }

        public void AddNavEntries(IReadOnlyList<PluginNavEntry> entries)
        {
        }

        public void AddPageProvider(PluginPageProviderContribution contribution)
        {
            ArgumentNullException.ThrowIfNull(contribution);
            _pageProviders.Add(contribution);
        }
    }
}
