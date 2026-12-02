namespace ClubGear.Models;

/// <summary>
/// CORE-04 (K-02). A member's choice for one extra notification channel of one plugin notification
/// kind. The inbox is always on and has no row. <see cref="Any"/> in both <see cref="SourceModuleId"/>
/// and <see cref="Kind"/> is the member's baseline for a channel (seeded once from the retired
/// <c>Members.NotifyViaEmail</c> flag). <see cref="Channel"/> is an opaque channel id.
/// </summary>
public class MemberNotificationPreference
{
    public const string Any = "*";

    public int Id { get; set; }

    public int MemberId { get; set; }

    public string SourceModuleId { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public string Channel { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
