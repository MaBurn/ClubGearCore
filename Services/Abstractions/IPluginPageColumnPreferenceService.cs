namespace ClubGear.Services.Abstractions;

/// <summary>
/// Per-user column preference for a generic plugin list page
/// (<see cref="ClubGear.Controllers.PluginPageController"/>). Null from <see cref="GetAsync"/>
/// means the user never customised that page. The service never consults the plugin: unknown keys
/// and locked columns are enforced at render time by
/// <see cref="ClubGear.Services.Core.PluginPageRenderRules.ResolveColumns"/>.
/// </summary>
public interface IPluginPageColumnPreferenceService
{
    Task<PluginPageColumnPreferenceState?> GetAsync(
        string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the signed-in user's choice. Input is sanitised: trimmed, distinct, empty and
    /// over-long keys dropped, at most <see cref="PluginPageColumnPreferenceState.MaxKeys"/> keys.
    /// </summary>
    Task SetAsync(
        string userId, string moduleId, string pageKey,
        IReadOnlyCollection<string> hidden, IReadOnlyCollection<string>? order,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the signed-in user's preference for that page, so the next render uses the plugin's
    /// defaults ("Standard wiederherstellen"). No-op when none is stored.
    /// </summary>
    Task ResetAsync(string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default);
}

/// <summary>
/// One stored preference. <see cref="Order"/> is null for a preference saved before contract
/// 1.20.0; a key in it is "known", so its visibility follows <see cref="Hidden"/> alone.
/// </summary>
public sealed record PluginPageColumnPreferenceState(
    IReadOnlySet<string> Hidden,
    IReadOnlyList<string>? Order)
{
    public const int MaxKeys = 200;
    public const int MaxKeyLength = 200;
}
