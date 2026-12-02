namespace ClubGear.Plugin.Contracts;

public interface IPluginContributionSink
{
    void AddRoute(PluginRouteContribution contribution);

    void AddService(PluginServiceContribution contribution);

    void AddMemberProvider(PluginMemberProviderContribution contribution);

    void AddBackgroundJob(PluginBackgroundJobContribution contribution);

    void AddAdminPanelProvider(PluginAdminPanelProviderContribution contribution)
    {
        ArgumentNullException.ThrowIfNull(contribution);
    }

    void AddNavEntries(IReadOnlyList<PluginNavEntry> entries) { }

    void AddPageProvider(PluginPageProviderContribution contribution) { }

    void AddAuditSink(PluginAuditSinkContribution contribution) { }

    void AddIdentityProvider(PluginIdentityProviderContribution contribution) { }

    void AddSelfServiceProfileSection(PluginSelfServiceProfileProviderContribution contribution) { }
}

public sealed record PluginRouteContribution(string RoutePattern, string PermissionKey);

public sealed record PluginServiceContribution(string Key, string ServiceType);

public enum PluginMemberSlotKind
{
    DetailCard,
    EditTab,
    StatusBadge,
    Action
}

public sealed record PluginMemberProviderContribution(
    PluginMemberSlotKind SlotKind,
    string ProviderType,
    int Order = 0)
{
    /// <summary>
    /// Contract 1.18.0. The permission a user needs before the host asks this provider for its
    /// slots at all. The key must be one of the manifest's declared permissions, or the plugin is
    /// rejected at load time. Without the permission the slot stays empty and the provider is not
    /// constructed. <c>null</c> keeps the pre-1.18.0 behaviour: the host checks nothing, and the
    /// provider must enforce its own permission. Action slots additionally keep their per-action
    /// <c>PermissionKey</c> check.
    /// </summary>
    public string? RequiredPermission { get; init; }
}

public sealed record PluginBackgroundJobContribution(string Key, string JobType);

public sealed record PluginAdminPanelProviderContribution(
    string ProviderType,
    int Order = 0);

public sealed record PluginPageProviderContribution(string ProviderType, int Order = 0)
{
    /// <summary>
    /// Contract 1.14.0. The page key this provider serves. <c>null</c> keeps the pre-1.14.0
    /// behaviour of one provider answering for the module regardless of the requested page key.
    /// A module registering more than one page provider must give each a distinct <see cref="PageKey"/>
    /// so the host can route <c>/plugin-pages/{moduleId}/{pageKey}</c> to the right one.
    /// </summary>
    public string? PageKey { get; init; }
}

public sealed record PluginAuditSinkContribution(string ProviderType, int Order = 0);

public sealed record PluginIdentityProviderContribution(string ProviderKey, string ProviderType);

public sealed record PluginSelfServiceProfileProviderContribution(string ProviderType, int Order = 0);