using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Abstractions;

/// <summary>
/// CORE-04 (K-02). Delivers a plugin's notification to one member: the inbox always, within the
/// declared kinds, the plugin's own pages and the hourly limits. The module id comes from
/// <paramref name="manifest"/>, never from the plugin's request.
/// </summary>
public interface IPluginNotificationService
{
    /// <param name="actor">The acting principal's name for the audit row, e.g. <c>system.plugin-job-runner</c>.</param>
    Task<PluginNotificationResult> NotifyMemberAsync(
        PluginManifest manifest,
        PluginNotificationRequest request,
        string? actor,
        CancellationToken cancellationToken = default);
}
