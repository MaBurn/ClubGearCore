using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Abstractions;

/// <summary>
/// CORE-04 (K-02). A member's notification channels per plugin notification kind. The inbox is
/// always on; the service only deals with the extra channels (every registered channel except
/// <c>inapp</c>). A channel is on when the member's exact choice says so, else when the member's
/// baseline (<c>'*', '*'</c>) says so, else when the kind lists it as a default channel.
/// </summary>
public interface IMemberNotificationPreferenceService
{
    /// <summary>Every declared kind of every active plugin, with the member's effective choice per extra channel.</summary>
    Task<MemberNotificationPreferencesView> GetAsync(int memberId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the choices as exact rows. Choices for an inactive plugin, an undeclared kind, an
    /// unregistered channel or the inbox are dropped.
    /// </summary>
    Task SaveAsync(int memberId, IReadOnlyList<MemberNotificationChoice> choices, CancellationToken cancellationToken = default);

    /// <summary>The extra channels a notification of <paramref name="kind"/> from <paramref name="moduleId"/> goes to.</summary>
    Task<IReadOnlyList<string>> ResolveExtraChannelsAsync(
        int memberId,
        string moduleId,
        PluginNotificationKind kind,
        CancellationToken cancellationToken = default);
}

public sealed record MemberNotificationChannelView(string Channel, string DisplayName);

/// <param name="Enabled">Effective value per extra channel id, in the order of <see cref="MemberNotificationPreferencesView.Channels"/>.</param>
public sealed record MemberNotificationKindView(
    string ModuleId,
    string ModuleDisplayName,
    string Kind,
    string DisplayName,
    IReadOnlyDictionary<string, bool> Enabled);

public sealed record MemberNotificationPreferencesView(
    IReadOnlyList<MemberNotificationChannelView> Channels,
    IReadOnlyList<MemberNotificationKindView> Kinds)
{
    public static MemberNotificationPreferencesView Empty { get; } = new([], []);
}

/// <summary>One posted grid cell (<c>Choices[i]</c>). Carries no member id: the member is always the signed-in one.</summary>
public sealed class MemberNotificationChoice
{
    public string? ModuleId { get; set; }

    public string? Kind { get; set; }

    public string? Channel { get; set; }

    public bool Enabled { get; set; }
}
