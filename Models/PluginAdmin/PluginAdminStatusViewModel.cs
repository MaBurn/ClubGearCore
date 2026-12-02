using ClubGear.Plugin.Contracts;

namespace ClubGear.Models.PluginAdmin;

public sealed record PluginAdminStatusViewModel(
    string ModuleId,
    string DisplayName,
    Version PluginVersion,
    string Source,
    DateTimeOffset? InstalledAtUtc,
    string Author,
    string License,
    string RequiredCoreVersion,
    bool IsInstalled,
    bool IsActive,
    bool IsRuntimeRegistered,
    bool IsContractCompatible,
    string? ContractCompatibilityReason,
    string? LastError,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> ExtensionPoints,
    int RouteCount,
    int ServiceCount,
    int MemberProviderCount,
    int BackgroundJobCount,
    string? LoadContextName,
    string Category,
    string PackageHash,
    int AppliedMigrationCount,
    int NavEntryCount,
    int AuditSinkCount,
    int BackgroundJobRunningCount)
{
    // CORE-04. Init-only so existing positional callers stay valid.
    public IReadOnlyList<PluginNotificationKind> NotificationKinds { get; init; } = Array.Empty<PluginNotificationKind>();
}