namespace ClubGear.Services.Abstractions;

public interface INotificationService
{
    Task<NotificationResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}

public interface INotificationChannel
{
    string ChannelName { get; }

    /// <summary>The German label members see, for example on the self-service preferences page.</summary>
    string DisplayName => ChannelName;

    Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}

public sealed record NotificationMessage(
    string Recipient,
    string Subject,
    string Body,
    string Channel,
    string? CorrelationId = null,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    /// <summary>The addressed member. The in-app channel prefers it over the metadata and the address.</summary>
    public int? MemberId { get; init; }

    /// <summary>
    /// The body carries a secret (a password-reset link). The delivery row then keeps a placeholder
    /// instead of the text, so the secret is never stored at rest in the notification log.
    /// </summary>
    public bool RedactBody { get; init; }

    /// <summary>Set for a plugin-originated send. Such delivery rows store neither body nor address.</summary>
    public string? SourceModuleId { get; init; }

    /// <summary>Opaque id of this delivery. <see cref="INotificationService"/> assigns one when it is unset.</summary>
    public string? DeliveryId { get; init; }

    /// <summary>The inbox message an extra-channel delivery belongs to, so every delivery shares one message id.</summary>
    public long? InboxMessageId { get; init; }

    /// <summary>The declared notification kind of a plugin-originated send.</summary>
    public string? Kind { get; init; }

    /// <summary>A host-built <c>/plugin-pages/</c> link the in-app channel stores with the message.</summary>
    public string? LinkUrl { get; init; }
}

/// <param name="MessageId">The inbox message the channel wrote, if any.</param>
public sealed record NotificationResult(bool Success, string Channel, string Recipient, string? Error = null, long? MessageId = null);
