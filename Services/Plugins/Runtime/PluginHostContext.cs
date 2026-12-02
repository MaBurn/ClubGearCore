using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Plugins.Runtime;

public sealed class PluginHostContext : IPluginHostContext
{
    public PluginHostContext(
        PluginManifest manifest,
        IMemberFeatureService memberFeatureService,
        IPluginDataStore persistence,
        Func<PluginMemberActionRequest, CancellationToken, Task<PluginMemberActionResult>>? executeMemberActionAsync = null,
        Func<string, CancellationToken, Task<bool>>? permissionResolver = null,
        Func<CancellationToken, Task<int?>>? actingMemberResolver = null,
        Func<string, CancellationToken, Task<bool>>? deleteFileAsync = null,
        Func<PluginNotificationRequest, CancellationToken, Task<PluginNotificationResult>>? notifyMemberAsync = null,
        Func<string, CancellationToken, Task<bool>>? isInRole = null,
        Func<CancellationToken, Task<IReadOnlyList<PluginRoleOption>>>? listRoles = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(memberFeatureService);
        ArgumentNullException.ThrowIfNull(persistence);

        Metadata = new PluginMetadataFacade(manifest);
        Members = new PluginMemberReader(memberFeatureService);
        MemberActions = new PluginMemberActionFacade(executeMemberActionAsync);
        Persistence = persistence;
        Permissions = permissionResolver is not null
            ? new PluginPermissionFacade(permissionResolver)
            : new NullPluginPermissionFacade();
        Actor = new PluginActorFacade(actingMemberResolver);
        Files = new PluginFileFacade(deleteFileAsync);
        Notifications = new PluginNotificationFacade(notifyMemberAsync);
        Roles = new PluginRoleFacade(isInRole, listRoles);
        MemberSearch = new PluginMemberSearch(memberFeatureService);
    }

    public IPluginMetadataFacade Metadata { get; }

    public IPluginMemberReader Members { get; }

    public IPluginMemberActionFacade MemberActions { get; }

    public IPluginDataStore Persistence { get; }

    public IPluginPermissionFacade Permissions { get; }

    public IPluginActorFacade Actor { get; }

    public IPluginFileFacade Files { get; }

    public IPluginNotificationFacade Notifications { get; }

    public IPluginRoleFacade Roles { get; }

    public IPluginMemberSearch MemberSearch { get; }

    private sealed class PluginMetadataFacade : IPluginMetadataFacade
    {
        private readonly PluginManifest _manifest;

        public PluginMetadataFacade(PluginManifest manifest)
        {
            _manifest = manifest;
        }

        public PluginHostMetadata GetCurrent()
        {
            return new PluginHostMetadata(
                _manifest.ModuleId,
                _manifest.DisplayName,
                _manifest.License,
                _manifest.RequiredCoreVersion,
                _manifest.Permissions.ToArray(),
                _manifest.ExtensionPoints.ToArray());
        }
    }

    private sealed class PluginMemberReader : IPluginMemberReader
    {
        private readonly IMemberFeatureService _memberFeatureService;

        public PluginMemberReader(IMemberFeatureService memberFeatureService)
        {
            _memberFeatureService = memberFeatureService;
        }

        public async Task<IReadOnlyList<PluginMemberSummary>> GetListAsync(string? search = null, CancellationToken cancellationToken = default)
        {
            var members = await _memberFeatureService.GetListAsync(search, cancellationToken);
            return members.Select(MapSummary).ToArray();
        }

        public async Task<PluginMemberDetail?> GetByIdAsync(int memberId, CancellationToken cancellationToken = default)
        {
            var member = await _memberFeatureService.GetByIdAsync(memberId, cancellationToken);
            return member is null ? null : MapDetail(member);
        }

        private static PluginMemberSummary MapSummary(Member member)
        {
            return new PluginMemberSummary(
                member.Id,
                member.MemberNumber ?? string.Empty,
                member.FullName,
                member.IsActive,
                member.Email,
                member.MembershipTypeId);
        }

        private static PluginMemberDetail MapDetail(Member member)
        {
            return new PluginMemberDetail(
                member.Id,
                member.MemberNumber ?? string.Empty,
                member.FullName,
                member.FirstName,
                member.LastName,
                member.Email,
                member.PhoneNumber,
                member.IsActive,
                member.MembershipTypeId,
                member.MembershipType?.Name,
                member.MembershipType?.FeeAmount,
                member.MembershipType?.BillingInterval);
        }
    }

    /// <summary>CORE-56. Id and display name only; the query text is never logged.</summary>
    private sealed class PluginMemberSearch : IPluginMemberSearch
    {
        private readonly IMemberFeatureService _memberFeatureService;

        public PluginMemberSearch(IMemberFeatureService memberFeatureService)
        {
            _memberFeatureService = memberFeatureService;
        }

        public async Task<IReadOnlyList<PluginMemberOption>> SearchAsync(string? query, int limit = 10, CancellationToken cancellationToken = default)
        {
            var options = await _memberFeatureService.SearchForPickerAsync(query, limit, cancellationToken);
            return options.Select(option => new PluginMemberOption(option.Id, option.Label)).ToArray();
        }

        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> memberIds, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(memberIds);
            return _memberFeatureService.GetDisplayNamesAsync(memberIds, cancellationToken);
        }
    }

    private sealed class PluginMemberActionFacade : IPluginMemberActionFacade
    {
        private readonly Func<PluginMemberActionRequest, CancellationToken, Task<PluginMemberActionResult>>? _executeMemberActionAsync;

        public PluginMemberActionFacade(
            Func<PluginMemberActionRequest, CancellationToken, Task<PluginMemberActionResult>>? executeMemberActionAsync)
        {
            _executeMemberActionAsync = executeMemberActionAsync;
        }

        public Task<PluginMemberActionResult> ExecuteAsync(PluginMemberActionRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (_executeMemberActionAsync is null)
            {
                return Task.FromResult(new PluginMemberActionResult(false, "not-supported", "Plugin-Mitgliedsaktionen sind im aktuellen Host-Kontext nicht verfuegbar."));
            }

            return _executeMemberActionAsync(request, cancellationToken);
        }
    }

    private sealed class PluginPermissionFacade : IPluginPermissionFacade
    {
        private readonly Func<string, CancellationToken, Task<bool>> _resolver;

        public PluginPermissionFacade(Func<string, CancellationToken, Task<bool>> resolver)
        {
            _resolver = resolver;
        }

        public Task<bool> HasPermissionAsync(string permissionKey, CancellationToken cancellationToken = default)
            => _resolver(permissionKey, cancellationToken);
    }

    private sealed class NullPluginPermissionFacade : IPluginPermissionFacade
    {
        public Task<bool> HasPermissionAsync(string permissionKey, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class PluginActorFacade : IPluginActorFacade
    {
        private readonly Func<CancellationToken, Task<int?>>? _resolver;

        public PluginActorFacade(Func<CancellationToken, Task<int?>>? resolver)
        {
            _resolver = resolver;
        }

        public Task<int?> GetMemberIdAsync(CancellationToken cancellationToken = default)
            => _resolver is null ? Task.FromResult<int?>(null) : _resolver(cancellationToken);
    }

    /// <summary>CORE-02. The delegate is bound to this context's module id by whoever builds it.</summary>
    private sealed class PluginFileFacade : IPluginFileFacade
    {
        private readonly Func<string, CancellationToken, Task<bool>>? _deleteAsync;

        public PluginFileFacade(Func<string, CancellationToken, Task<bool>>? deleteAsync)
        {
            _deleteAsync = deleteAsync;
        }

        public Task<bool> DeleteAsync(string reference, CancellationToken cancellationToken = default)
            => _deleteAsync is null ? Task.FromResult(false) : _deleteAsync(reference, cancellationToken);
    }

    /// <summary>CORE-04. The delegate is bound to this context's module id by whoever builds it.</summary>
    private sealed class PluginNotificationFacade : IPluginNotificationFacade
    {
        private readonly Func<PluginNotificationRequest, CancellationToken, Task<PluginNotificationResult>>? _notifyAsync;

        public PluginNotificationFacade(Func<PluginNotificationRequest, CancellationToken, Task<PluginNotificationResult>>? notifyAsync)
        {
            _notifyAsync = notifyAsync;
        }

        public Task<PluginNotificationResult> NotifyMemberAsync(PluginNotificationRequest request, CancellationToken cancellationToken = default)
        {
            if (request is null)
            {
                return Task.FromResult(new PluginNotificationResult(false, PluginNotificationStatus.InvalidRequest));
            }

            return _notifyAsync is null
                ? Task.FromResult(new PluginNotificationResult(false, PluginNotificationStatus.NotSupported))
                : _notifyAsync(request, cancellationToken);
        }
    }

    /// <summary>CORE-54. The delegates are bound to this context's acting user by whoever builds it.</summary>
    private sealed class PluginRoleFacade : IPluginRoleFacade
    {
        private readonly Func<string, CancellationToken, Task<bool>>? _isInRole;
        private readonly Func<CancellationToken, Task<IReadOnlyList<PluginRoleOption>>>? _listRoles;

        public PluginRoleFacade(
            Func<string, CancellationToken, Task<bool>>? isInRole,
            Func<CancellationToken, Task<IReadOnlyList<PluginRoleOption>>>? listRoles)
        {
            _isInRole = isInRole;
            _listRoles = listRoles;
        }

        public Task<bool> IsInRoleAsync(string roleKey, CancellationToken cancellationToken = default)
            => _isInRole is null ? Task.FromResult(false) : _isInRole(roleKey, cancellationToken);

        public Task<IReadOnlyList<PluginRoleOption>> GetRolesAsync(CancellationToken cancellationToken = default)
            => _listRoles is null
                ? Task.FromResult<IReadOnlyList<PluginRoleOption>>([])
                : _listRoles(cancellationToken);
    }
}
