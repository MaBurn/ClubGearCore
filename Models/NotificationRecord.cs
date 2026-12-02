namespace ClubGear.Models;

public class NotificationRecord
{
    public long Id { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Channel { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = "Queued";
    public string? Error { get; set; }
    public string? CorrelationId { get; set; }

    /// <summary>Opaque, unique id of this delivery (CORE-04). NULL on rows from before K-02.</summary>
    public string? DeliveryId { get; set; }

    /// <summary>The inbox message this delivery belongs to; the inbox row and every extra-channel row share it.</summary>
    public long? MessageId { get; set; }

    /// <summary>The plugin that originated the send; NULL for core sends.</summary>
    public string? SourceModuleId { get; set; }

    public int? MemberId { get; set; }
}
