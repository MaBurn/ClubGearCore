using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Channels;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Services.Core;

/// <summary>CORE-04 (K-02). See <see cref="IMemberNotificationPreferenceService"/>.</summary>
public sealed class MemberNotificationPreferenceService : IMemberNotificationPreferenceService
{
    private const string Any = MemberNotificationPreference.Any;

    private readonly ApplicationDbContext _dbContext;
    private readonly IPluginRegistryReader _registry;
    private readonly IReadOnlyList<MemberNotificationChannelView> _extraChannels;
    private readonly TimeProvider _timeProvider;

    public MemberNotificationPreferenceService(
        ApplicationDbContext dbContext,
        IPluginRegistryReader registry,
        IEnumerable<INotificationChannel> channels,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _registry = registry;
        _timeProvider = timeProvider;
        _extraChannels = channels
            .Where(c => !string.Equals(c.ChannelName, InAppNotificationChannel.Name, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(c => c.ChannelName, StringComparer.OrdinalIgnoreCase)
            .Select(c => new MemberNotificationChannelView(c.ChannelName, c.DisplayName))
            .ToList();
    }

    public async Task<MemberNotificationPreferencesView> GetAsync(int memberId, CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.MemberNotificationPreferences
            .AsNoTracking()
            .Where(p => p.MemberId == memberId)
            .ToListAsync(cancellationToken);

        var kinds = ActiveKinds()
            .Select(entry => new MemberNotificationKindView(
                entry.ModuleId,
                entry.ModuleDisplayName,
                entry.Kind.Key,
                entry.Kind.DisplayName,
                _extraChannels.ToDictionary(
                    c => c.Channel,
                    c => IsEnabled(rows, entry.ModuleId, entry.Kind, c.Channel),
                    StringComparer.OrdinalIgnoreCase)))
            .ToList();

        return new MemberNotificationPreferencesView(_extraChannels, kinds);
    }

    public async Task SaveAsync(int memberId, IReadOnlyList<MemberNotificationChoice> choices, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(choices);

        var declared = ActiveKinds().ToList();
        var accepted = new Dictionary<(string ModuleId, string Kind, string Channel), bool>();
        foreach (var choice in choices)
        {
            // The module id and kind key are taken from the declaration, so stored rows always carry
            // the declared spelling that resolution compares against.
            var match = declared.FirstOrDefault(d =>
                string.Equals(d.ModuleId, choice?.ModuleId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(d.Kind.Key, choice?.Kind, StringComparison.OrdinalIgnoreCase));
            var channel = _extraChannels.FirstOrDefault(c => string.Equals(c.Channel, choice?.Channel, StringComparison.OrdinalIgnoreCase));
            if (choice is null || match.Kind is null || channel is null)
            {
                continue;
            }

            accepted[(match.ModuleId, match.Kind.Key, channel.Channel)] = choice.Enabled;
        }

        if (accepted.Count == 0)
        {
            return;
        }

        var moduleIds = accepted.Keys.Select(k => k.ModuleId).Distinct().ToList();
        var existing = await _dbContext.MemberNotificationPreferences
            .Where(p => p.MemberId == memberId && moduleIds.Contains(p.SourceModuleId))
            .ToListAsync(cancellationToken);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var ((moduleId, kind, channel), enabled) in accepted)
        {
            var row = existing.FirstOrDefault(p => p.SourceModuleId == moduleId && p.Kind == kind && p.Channel == channel);
            if (row is null)
            {
                _dbContext.MemberNotificationPreferences.Add(new MemberNotificationPreference
                {
                    MemberId = memberId,
                    SourceModuleId = moduleId,
                    Kind = kind,
                    Channel = channel,
                    Enabled = enabled,
                    UpdatedAtUtc = now,
                });
            }
            else if (row.Enabled != enabled)
            {
                row.Enabled = enabled;
                row.UpdatedAtUtc = now;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ResolveExtraChannelsAsync(
        int memberId,
        string moduleId,
        PluginNotificationKind kind,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kind);
        if (_extraChannels.Count == 0)
        {
            return [];
        }

        var rows = await _dbContext.MemberNotificationPreferences
            .AsNoTracking()
            .Where(p => p.MemberId == memberId
                && ((p.SourceModuleId == moduleId && p.Kind == kind.Key) || (p.SourceModuleId == Any && p.Kind == Any)))
            .ToListAsync(cancellationToken);

        return _extraChannels
            .Where(c => IsEnabled(rows, moduleId, kind, c.Channel))
            .Select(c => c.Channel)
            .ToList();
    }

    private static bool IsEnabled(IReadOnlyList<MemberNotificationPreference> rows, string moduleId, PluginNotificationKind kind, string channel)
    {
        var exact = rows.FirstOrDefault(p => p.SourceModuleId == moduleId && p.Kind == kind.Key && Same(p.Channel, channel));
        var baseline = rows.FirstOrDefault(p => p.SourceModuleId == Any && p.Kind == Any && Same(p.Channel, channel));
        return exact?.Enabled
            ?? baseline?.Enabled
            ?? (kind.DefaultChannels ?? []).Contains(channel, StringComparer.OrdinalIgnoreCase);
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private IEnumerable<(string ModuleId, string ModuleDisplayName, PluginNotificationKind Kind)> ActiveKinds()
    {
        foreach (var runtime in _registry.GetRegisteredPlugins().OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase))
        {
            var kinds = _registry.GetModule(runtime.ModuleId)?.Manifest.NotificationKinds;
            foreach (var kind in kinds ?? [])
            {
                yield return (runtime.ModuleId, runtime.DisplayName, kind);
            }
        }
    }
}
