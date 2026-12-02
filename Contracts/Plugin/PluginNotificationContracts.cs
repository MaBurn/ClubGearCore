namespace ClubGear.Plugin.Contracts;

/// <summary>
/// A notification kind a plugin declares in its manifest (contract 1.19.0, CORE-04). The key is
/// stable and unique within the plugin; members choose their channels per kind. The inbox always
/// receives a notification, so <see cref="DefaultChannels"/> only lists extra channels such as
/// <see cref="PluginNotificationChannels.Email"/>.
/// </summary>
public sealed record PluginNotificationKind(string Key, string DisplayName, IReadOnlyList<string> DefaultChannels);

/// <summary>Channel ids a plugin may name in <see cref="PluginNotificationKind.DefaultChannels"/>.</summary>
public static class PluginNotificationChannels
{
    public const string Email = "email";
}

/// <summary>
/// Contract 1.19.0 (CORE-04). Notifies one member on behalf of the calling plugin. The host bounds
/// the call to the plugin's own module id: it only accepts kinds the manifest declares, links only to
/// the plugin's own declared pages, treats title and text as plain text, and applies hourly limits.
/// The inbox always receives the notification; extra channels follow the member's preferences.
/// </summary>
public interface IPluginNotificationFacade
{
    /// <summary>
    /// Never throws for a rejected or failed delivery; the outcome is in
    /// <see cref="PluginNotificationResult.Status"/> (see <see cref="PluginNotificationStatus"/>).
    /// </summary>
    Task<PluginNotificationResult> NotifyMemberAsync(PluginNotificationRequest request, CancellationToken cancellationToken = default);
}

/// <param name="MemberId">The addressed member. The host resolves the address; a plugin never sees or passes one.</param>
/// <param name="Kind">A key from the manifest's <see cref="PluginManifest.NotificationKinds"/>.</param>
/// <param name="Title">Plain text, at most 200 characters after normalisation.</param>
/// <param name="Text">Plain text, at most 4000 characters after normalisation. Never rendered as markup.</param>
public sealed record PluginNotificationRequest(int MemberId, string Kind, string Title, string Text)
{
    public PluginNotificationPriority Priority { get; init; } = PluginNotificationPriority.Normal;

    /// <summary>Optional link to a detail row on one of the calling plugin's own pages.</summary>
    public PluginNotificationLink? Link { get; init; }
}

/// <summary>Points to <c>/plugin-pages/{moduleId}/{PageKey}/detail/{EntityKey}</c>; the host fills in its own module id.</summary>
public sealed record PluginNotificationLink(string PageKey, string EntityKey);

public enum PluginNotificationPriority
{
    Normal = 0,
    High = 1,
}

/// <param name="Success"><c>true</c> for <see cref="PluginNotificationStatus.Sent"/> and <see cref="PluginNotificationStatus.Partial"/>.</param>
public sealed record PluginNotificationResult(bool Success, string Status, string? Message = null);

/// <summary>The status strings <see cref="IPluginNotificationFacade"/> answers with.</summary>
public static class PluginNotificationStatus
{
    public const string Sent = "sent";
    public const string Partial = "partial";
    public const string NotSupported = "not-supported";
    public const string PluginInactive = "plugin-inactive";
    public const string KindNotDeclared = "kind-not-declared";
    public const string InvalidRequest = "invalid-request";
    public const string InvalidLink = "invalid-link";
    public const string MemberUnavailable = "member-unavailable";
    public const string RateLimited = "rate-limited";
    public const string DeliveryFailed = "delivery-failed";
}

/// <summary>The default for hosts and test doubles that offer no notifications.</summary>
internal sealed class NoPluginNotifications : IPluginNotificationFacade
{
    public static readonly NoPluginNotifications Instance = new();

    private NoPluginNotifications()
    {
    }

    public Task<PluginNotificationResult> NotifyMemberAsync(PluginNotificationRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new PluginNotificationResult(false, PluginNotificationStatus.NotSupported));
}
