using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

/// <summary>
/// One line of the audit log (Admin → Audit): who did what, from which IP, when.
/// <see cref="Action"/> is a code (login, role_changed…); the page translates it, <see cref="Detail"/> holds the specifics.
/// </summary>
public class AuditEvent
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>auth | role | grade | export | security — the filter tabs on the audit page.</summary>
    [MaxLength(20)] public string Kind { get; set; } = "";
    [MaxLength(40)] public string Action { get; set; } = "";
    [MaxLength(500)] public string? Detail { get; set; }

    public int? ActorId { get; set; }
    [MaxLength(256)] public string? ActorEmail { get; set; }
    [MaxLength(64)] public string? Ip { get; set; }

    /// <summary>Highlighted on the audit page (lockouts, …).</summary>
    public bool Alert { get; set; }
}

/// <summary>Platform settings saved by an administrator: one row per section, the value is JSON (see Services/PlatformSettings).</summary>
public class PlatformSetting
{
    [Key, MaxLength(50)] public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Admin → Audit: latest events, counters and the latest sign-ins.</summary>
public record AuditPage(List<AuditEvent> Events, int EventsToday, int FailedToday, int AlertsMonth, int ActiveWeek, List<User> RecentLogins);
