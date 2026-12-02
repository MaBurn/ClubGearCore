using System.Text.Json;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Services.Core;

public sealed class PluginPageColumnPreferenceService : IPluginPageColumnPreferenceService
{
    private readonly ApplicationDbContext _dbContext;

    public PluginPageColumnPreferenceService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PluginPageColumnPreferenceState?> GetAsync(
        string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
    {
        var stored = await _dbContext.PluginPageColumnPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.ModuleId == moduleId && p.PageKey == pageKey)
            .Select(p => new { p.HiddenColumnsJson, p.ColumnOrderJson })
            .FirstOrDefaultAsync(cancellationToken);

        if (stored is null)
        {
            return null;
        }

        var hidden = JsonSerializer.Deserialize<string[]>(stored.HiddenColumnsJson) ?? [];
        var order = stored.ColumnOrderJson is null
            ? null
            : JsonSerializer.Deserialize<string[]>(stored.ColumnOrderJson) ?? [];

        return new PluginPageColumnPreferenceState(hidden.ToHashSet(StringComparer.OrdinalIgnoreCase), order);
    }

    public async Task SetAsync(
        string userId, string moduleId, string pageKey,
        IReadOnlyCollection<string> hidden, IReadOnlyCollection<string>? order,
        CancellationToken cancellationToken = default)
    {
        var hiddenJson = JsonSerializer.Serialize(Sanitise(hidden));
        var orderJson = order is null ? null : JsonSerializer.Serialize(Sanitise(order));

        var existing = await _dbContext.PluginPageColumnPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleId == moduleId && p.PageKey == pageKey, cancellationToken);

        if (existing is null)
        {
            _dbContext.PluginPageColumnPreferences.Add(new PluginPageColumnPreference
            {
                UserId = userId,
                ModuleId = moduleId,
                PageKey = pageKey,
                HiddenColumnsJson = hiddenJson,
                ColumnOrderJson = orderJson,
                UpdatedAtUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.HiddenColumnsJson = hiddenJson;
            existing.ColumnOrderJson = orderJson;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task ResetAsync(string userId, string moduleId, string pageKey, CancellationToken cancellationToken = default)
        => _dbContext.PluginPageColumnPreferences
            .Where(p => p.UserId == userId && p.ModuleId == moduleId && p.PageKey == pageKey)
            .ExecuteDeleteAsync(cancellationToken);

    // Client input: the caps bound what one request can store, whatever the plugin declares.
    private static List<string> Sanitise(IEnumerable<string?> keys)
        => keys
            .Select(key => key?.Trim())
            .OfType<string>()
            .Where(key => key.Length is > 0 and <= PluginPageColumnPreferenceState.MaxKeyLength)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(PluginPageColumnPreferenceState.MaxKeys)
            .ToList();
}
