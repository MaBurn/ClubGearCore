using System.Net;
using System.Text;
using ClubGear.Data;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Channels;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Services.Core;

/// <summary>CORE-04 (K-02). See <see cref="IPluginNotificationService"/>.</summary>
public sealed class PluginNotificationService : IPluginNotificationService
{
    public const string ConfigSection = "Notifications";
    public const string MaxPerHourPerModuleKey = "PluginMaxPerHourPerModule";
    public const string MaxPerHourPerMemberKey = "PluginMaxPerHourPerMember";
    public const int DefaultMaxPerHourPerModule = 500;
    public const int DefaultMaxPerHourPerMember = 20;
    public const int MaxTitleLength = 200;
    public const int MaxTextLength = 4000;
    public const int MaxEntityKeyLength = 200;
    public const string AuditAction = "plugin.notification.sent";
    public const string EmailFooter = "<hr><p>Diese Benachrichtigung findest du auch in deinem Posteingang in ClubGear.</p>";

    private readonly IPluginRegistryReader _registry;
    private readonly IPluginPageService _pageService;
    private readonly ApplicationDbContext _dbContext;
    private readonly ISystemConfigService _config;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly IMemberNotificationPreferenceService _preferences;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PluginNotificationService> _logger;

    public PluginNotificationService(
        IPluginRegistryReader registry,
        IPluginPageService pageService,
        ApplicationDbContext dbContext,
        ISystemConfigService config,
        INotificationService notifications,
        IAuditLogService audit,
        IMemberNotificationPreferenceService preferences,
        TimeProvider timeProvider,
        ILogger<PluginNotificationService> logger)
    {
        _registry = registry;
        _pageService = pageService;
        _dbContext = dbContext;
        _config = config;
        _notifications = notifications;
        _audit = audit;
        _preferences = preferences;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PluginNotificationResult> NotifyMemberAsync(
        PluginManifest manifest,
        PluginNotificationRequest request,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var moduleId = manifest.ModuleId;

        if (request is null)
        {
            return Reject(moduleId, null, PluginNotificationStatus.InvalidRequest);
        }

        // 1. Only an active plugin notifies.
        if (_registry.GetModule(moduleId) is null)
        {
            return Reject(moduleId, request.Kind, PluginNotificationStatus.PluginInactive);
        }

        // 2. Only a kind the manifest declares, so the admin saw it before activation.
        var kind = manifest.NotificationKinds.FirstOrDefault(
            k => string.Equals(k.Key, request.Kind, StringComparison.OrdinalIgnoreCase));
        if (kind is null)
        {
            return Reject(moduleId, request.Kind, PluginNotificationStatus.KindNotDeclared);
        }

        // 3. Plain text only, bounded.
        var title = Truncate(StripControl(request.Title, keepLineBreaks: false), MaxTitleLength);
        var text = Truncate(StripControl(request.Text?.Replace("\r\n", "\n"), keepLineBreaks: true), MaxTextLength);
        if (title.Length == 0 || text.Length == 0)
        {
            return Reject(moduleId, kind.Key, PluginNotificationStatus.InvalidRequest);
        }

        // 4. The host builds the link from its own module id: a plugin can only point at its own page.
        string? linkUrl = null;
        if (request.Link is not null)
        {
            var pageKey = request.Link.PageKey;
            var entityKey = request.Link.EntityKey;
            if (string.IsNullOrWhiteSpace(pageKey)
                || string.IsNullOrWhiteSpace(entityKey)
                || entityKey.Length > MaxEntityKeyLength
                || !_pageService.HasPage(moduleId, pageKey))
            {
                return Reject(moduleId, kind.Key, PluginNotificationStatus.InvalidLink);
            }

            linkUrl = $"/plugin-pages/{Uri.EscapeDataString(moduleId)}/{Uri.EscapeDataString(pageKey)}/detail/{Uri.EscapeDataString(entityKey)}";
        }

        // 5. Unknown and inactive members get the same answer. The host reads the address itself;
        //    the plugin never sees or supplies it.
        var member = await _dbContext.Members
            .AsNoTracking()
            .Where(m => m.Id == request.MemberId && m.IsActive)
            .Select(m => new { m.Email })
            .FirstOrDefaultAsync(cancellationToken);
        if (member is null)
        {
            return Reject(moduleId, kind.Key, PluginNotificationStatus.MemberUnavailable);
        }

        // 6. Batch cap per module and rate cap per member, counted from persisted inbox deliveries,
        //    so the limits survive a restart.
        var moduleCap = await ReadCapAsync(MaxPerHourPerModuleKey, DefaultMaxPerHourPerModule, cancellationToken);
        var memberCap = await ReadCapAsync(MaxPerHourPerMemberKey, DefaultMaxPerHourPerMember, cancellationToken);
        var since = _timeProvider.GetUtcNow().UtcDateTime.AddHours(-1);
        var recent = _dbContext.NotificationRecords.AsNoTracking().Where(r =>
            r.SourceModuleId == moduleId
            && r.Channel == InAppNotificationChannel.Name
            && r.Status == NotificationService.SentStatus
            && r.CreatedAtUtc >= since);
        if (await recent.CountAsync(cancellationToken) >= moduleCap
            || await recent.CountAsync(r => r.MemberId == request.MemberId, cancellationToken) >= memberCap)
        {
            return Reject(moduleId, kind.Key, PluginNotificationStatus.RateLimited);
        }

        // 7. The inbox always receives it; without the inbox message nothing else can correlate.
        var inbox = await _notifications.NotifyAsync(
            new NotificationMessage(string.Empty, title, text, InAppNotificationChannel.Name)
            {
                MemberId = request.MemberId,
                SourceModuleId = moduleId,
                LinkUrl = linkUrl,
                Kind = kind.Key,
            },
            cancellationToken);
        if (!inbox.Success)
        {
            _logger.LogWarning(
                "Plugin-Benachrichtigung von {ModuleId} ({Kind}) konnte nicht in den Posteingang zugestellt werden.",
                moduleId,
                kind.Key);
            return new PluginNotificationResult(false, PluginNotificationStatus.DeliveryFailed);
        }

        // 8. Extra channels the member's preference (or the kind's default) enables. A failing channel
        //    never undoes the inbox delivery; it only makes the result partial.
        var priority = request.Priority == PluginNotificationPriority.High ? "high" : "normal";
        var channels = new List<string> { InAppNotificationChannel.Name };
        var failedChannels = new List<string>();
        IReadOnlyList<string> extraChannels;
        try
        {
            extraChannels = await _preferences.ResolveExtraChannelsAsync(request.MemberId, moduleId, kind, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The extra channels are unknown, so "*" stands for all of them: the inbox delivery stands
            // and the result is partial, like a failed channel.
            extraChannels = Array.Empty<string>();
            failedChannels.Add(MemberNotificationPreference.Any);
            _logger.LogError(
                "Kanalauswahl für die Plugin-Benachrichtigung von {ModuleId} ({Kind}) fehlgeschlagen: {ExceptionType}",
                moduleId,
                kind.Key,
                ex.GetType().Name);
        }

        foreach (var channel in extraChannels)
        {
            var isEmail = string.Equals(channel, SmtpEmailNotificationChannel.Name, StringComparison.OrdinalIgnoreCase);
            if (isEmail && string.IsNullOrWhiteSpace(member.Email))
            {
                continue;
            }

            var delivered = false;
            try
            {
                var result = await _notifications.NotifyAsync(
                    new NotificationMessage(
                        isEmail ? member.Email!.Trim() : string.Empty,
                        title,
                        isEmail ? HtmlEncodeWithBr(text) + EmailFooter : text,
                        channel,
                        Metadata: new Dictionary<string, string> { ["priority"] = priority })
                    {
                        MemberId = request.MemberId,
                        SourceModuleId = moduleId,
                        Kind = kind.Key,
                        InboxMessageId = inbox.MessageId,
                    },
                    cancellationToken);
                delivered = result.Success;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // A row that failed to save must not poison the audit write below.
                foreach (var entry in _dbContext.ChangeTracker.Entries<NotificationRecord>().Where(e => e.State == EntityState.Added).ToList())
                {
                    entry.State = EntityState.Detached;
                }

                _logger.LogError(
                    "Plugin-Benachrichtigung von {ModuleId} ({Kind}) über {Channel} fehlgeschlagen: {ExceptionType}",
                    moduleId,
                    kind.Key,
                    channel,
                    ex.GetType().Name);
            }

            (delivered ? channels : failedChannels).Add(channel);
        }

        // 9. Audit without title, text or address; a failing audit never fails the delivery.
        try
        {
            await _audit.LogAsync(
                new AuditLogRecord(
                    Action: AuditAction,
                    Actor: actor,
                    Source: $"plugin:{moduleId}",
                    TargetType: "Member",
                    TargetId: request.MemberId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Metadata: new
                    {
                        kind = kind.Key,
                        priority,
                        channels,
                        failedChannels,
                        messageId = inbox.MessageId,
                    }),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(
                "Audit für die Plugin-Benachrichtigung von {ModuleId} ({Kind}) fehlgeschlagen: {ExceptionType}",
                moduleId,
                kind.Key,
                ex.GetType().Name);
        }

        // 10.
        return failedChannels.Count == 0
            ? new PluginNotificationResult(true, PluginNotificationStatus.Sent)
            : new PluginNotificationResult(true, PluginNotificationStatus.Partial);
    }

    private PluginNotificationResult Reject(string moduleId, string? kind, string status)
    {
        // No audit row: a flooding plugin must not flood the audit log as well.
        _logger.LogWarning(
            "Plugin-Benachrichtigung von {ModuleId} ({Kind}) abgelehnt: {Status}",
            moduleId,
            kind,
            status);
        return new PluginNotificationResult(false, status);
    }

    private async Task<int> ReadCapAsync(string name, int fallback, CancellationToken cancellationToken)
    {
        var raw = await _config.GetValueAsync(ConfigSection, name, cancellationToken);
        return int.TryParse(raw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : fallback;
    }

    private static string HtmlEncodeWithBr(string text)
        => WebUtility.HtmlEncode(text).Replace("\n", "<br>", StringComparison.Ordinal);

    private static string StripControl(string? value, bool keepLineBreaks)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (!char.IsControl(c) || (keepLineBreaks && (c == '\n' || c == '\t')))
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Trim();
    }

    private static string Truncate(string value, int max)
    {
        if (value.Length <= max)
        {
            return value;
        }

        var cut = max - 1;
        if (char.IsHighSurrogate(value[cut - 1]))
        {
            cut--;
        }

        return value[..cut].TrimEnd() + "…";
    }
}
