namespace ClubGear.Plugin.Contracts;

public interface IPluginHostContext
{
    IPluginMetadataFacade Metadata { get; }

    IPluginMemberReader Members { get; }

    IPluginMemberActionFacade MemberActions { get; }

    IPluginDataStore Persistence { get; }

    IPluginPermissionFacade Permissions { get; }

    /// <summary>
    /// Contract 1.16.0. Who is acting in this call: the member linked to the signed-in user.
    /// The host binds it from the authenticated principal when it builds the context; a plugin
    /// cannot set it, and must never take an acting identity from command arguments instead.
    /// </summary>
    /// <remarks>
    /// The default implementation answers <c>null</c>, so plugin test doubles written against
    /// 1.15.0 keep compiling.
    /// </remarks>
    IPluginActorFacade Actor => NoPluginActor.Instance;

    /// <summary>
    /// Contract 1.17.0 (CORE-02). The files the host stored for this plugin, bound to its module id.
    /// </summary>
    /// <remarks>
    /// The default implementation deletes nothing and answers <c>false</c>, so plugin test doubles
    /// written against 1.16.0 keep compiling.
    /// </remarks>
    IPluginFileFacade Files => NoPluginFiles.Instance;

    /// <summary>
    /// Contract 1.19.0 (CORE-04). Notifies members on behalf of this plugin, bound to its module id.
    /// </summary>
    /// <remarks>
    /// The default implementation answers <see cref="PluginNotificationStatus.NotSupported"/>, so
    /// plugin test doubles written against 1.18.0 keep compiling.
    /// </remarks>
    IPluginNotificationFacade Notifications => NoPluginNotifications.Instance;

    /// <summary>
    /// Contract 1.21.0 (CORE-54). The roles the acting user literally holds. Master-admin is no
    /// override here, so combine a role check with a permission check where an administrator must
    /// pass too. Host-initiated calls (background jobs) and API keys hold no roles.
    /// </summary>
    /// <remarks>
    /// The default implementation answers <c>false</c> and an empty list, so plugin test doubles
    /// written against 1.20.0 keep compiling.
    /// </remarks>
    IPluginRoleFacade Roles => NoPluginRoles.Instance;

    /// <summary>
    /// Contract 1.21.0 (CORE-56). Least-data member search for pickers: member id and display name
    /// only, never a member number or contact data. Use it instead of <see cref="Members"/> to fill
    /// a member picker.
    /// </summary>
    /// <remarks>
    /// The default implementation answers an empty list and an empty dictionary, so plugin test
    /// doubles written against 1.20.0 keep compiling.
    /// </remarks>
    IPluginMemberSearch MemberSearch => NoPluginMemberSearch.Instance;
}

/// <summary>Contract 1.21.0 (CORE-56). See <see cref="IPluginHostContext.MemberSearch"/>.</summary>
public interface IPluginMemberSearch
{
    /// <summary>
    /// Active, not deceased members whose first name, last name or member number contains every
    /// term of <paramref name="query"/>, ordered by last name, then first name. Empty unless one
    /// term has at least 3 characters. <paramref name="limit"/> is clamped to 1..20.
    /// </summary>
    Task<IReadOnlyList<PluginMemberOption>> SearchAsync(string? query, int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Display names by member id, for any member status, for example to validate a
    /// <see cref="PluginSchemaFieldType.Member"/> argument. Unknown ids are omitted. At most 200 ids
    /// per call; more throw <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> memberIds, CancellationToken cancellationToken = default);
}

/// <summary>Contract 1.21.0 (CORE-56). A picker entry: the member id and display name, nothing else.</summary>
public sealed record PluginMemberOption(int MemberId, string DisplayName);

internal sealed class NoPluginMemberSearch : IPluginMemberSearch
{
    public static readonly NoPluginMemberSearch Instance = new();

    public Task<IReadOnlyList<PluginMemberOption>> SearchAsync(string? query, int limit = 10, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<PluginMemberOption>>([]);

    public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> memberIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string>());
}

/// <summary>Contract 1.21.0 (CORE-54). See <see cref="IPluginHostContext.Roles"/>.</summary>
public interface IPluginRoleFacade
{
    /// <summary>
    /// <c>true</c> when the acting user holds the role, compared ignoring case. The key is the
    /// host's role name, as listed by <see cref="GetRolesAsync"/>.
    /// </summary>
    Task<bool> IsInRoleAsync(string roleKey, CancellationToken cancellationToken = default);

    /// <summary>All roles the host knows, ordered by key, for example to fill a role picker.</summary>
    Task<IReadOnlyList<PluginRoleOption>> GetRolesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Contract 1.21.0 (CORE-54). A host role. <c>DisplayName</c> equals <c>Key</c> for now.</summary>
public sealed record PluginRoleOption(string Key, string DisplayName);

internal sealed class NoPluginRoles : IPluginRoleFacade
{
    public static readonly NoPluginRoles Instance = new();

    public Task<bool> IsInRoleAsync(string roleKey, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public Task<IReadOnlyList<PluginRoleOption>> GetRolesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<PluginRoleOption>>([]);
}

/// <summary>Contract 1.16.0. See <see cref="IPluginHostContext.Actor"/>.</summary>
public interface IPluginActorFacade
{
    /// <summary>
    /// The id of the member linked to the signed-in user, usable with
    /// <see cref="IPluginMemberReader.GetByIdAsync"/>. <c>null</c> when nobody is signed in, when
    /// the user has no linked member, and in host-initiated calls such as background jobs.
    /// </summary>
    Task<int?> GetMemberIdAsync(CancellationToken cancellationToken = default);
}

internal sealed class NoPluginActor : IPluginActorFacade
{
    public static readonly NoPluginActor Instance = new();

    public Task<int?> GetMemberIdAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<int?>(null);
}

public interface IPluginPermissionFacade
{
    Task<bool> HasPermissionAsync(string permissionKey, CancellationToken cancellationToken = default);
}

public interface IPluginMetadataFacade
{
    PluginHostMetadata GetCurrent();
}

/// <remarks>
/// Returns contact data (e-mail, phone) and member numbers; not for pickers, use
/// <see cref="IPluginHostContext.MemberSearch"/>.
/// </remarks>
public interface IPluginMemberReader
{
    Task<IReadOnlyList<PluginMemberSummary>> GetListAsync(string? search = null, CancellationToken cancellationToken = default);

    Task<PluginMemberDetail?> GetByIdAsync(int memberId, CancellationToken cancellationToken = default);
}

public interface IPluginMemberActionFacade
{
    Task<PluginMemberActionResult> ExecuteAsync(PluginMemberActionRequest request, CancellationToken cancellationToken = default);
}

public sealed record PluginHostMetadata(
    string ModuleId,
    string DisplayName,
    string License,
    string RequiredCoreVersion,
    IReadOnlyList<string> DeclaredPermissions,
    IReadOnlyList<string> ExtensionPoints);

public sealed record PluginMemberActionRequest(
    int MemberId,
    string ActionKey,
    IReadOnlyDictionary<string, string>? Arguments = null);

public sealed record PluginMemberActionResult(
    bool Success,
    string Status,
    string? Message = null,
    IReadOnlyList<PluginFieldError>? FieldErrors = null);