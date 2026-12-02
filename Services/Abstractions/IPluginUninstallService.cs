namespace ClubGear.Services.Abstractions;

public interface IPluginUninstallService
{
    /// <summary>
    /// Removes the plugin. Its data (tables and stored files) is deleted only when
    /// <paramref name="removeData"/> is set; that deletion is audited for <paramref name="actor"/>.
    /// </summary>
    Task<PluginUninstallResult> UninstallAsync(string moduleId, bool removeData, string? actor = null, CancellationToken ct = default);
}

public sealed record PluginUninstallResult(bool Success, string Status, string Message);
