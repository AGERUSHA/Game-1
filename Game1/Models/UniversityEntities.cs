using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

// University structure: Faculty → Department (programme) → Group (with its intake year = cohort / поток).
// Staff roles come from this tree: a dean runs a faculty, a curator looks after groups, a class leader is a
// student of one group (see Services/AccessService).

public class Faculty
{
    public int Id { get; set; }
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(20)] public string Code { get; set; } = "";
    /// <summary>Account with the role "dean" that runs this faculty (one dean per faculty, a dean may run several).</summary>
    public int? DeanId { get; set; }
    public User? Dean { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Department> Departments { get; set; } = [];
    public List<StudyGroup> Groups { get; set; } = [];
}

/// <summary>Department or educational programme of a faculty.</summary>
public class Department
{
    public int Id { get; set; }
    public int FacultyId { get; set; }
    public Faculty Faculty { get; set; } = null!;
    [MaxLength(200)] public string Name { get; set; } = "";
    public List<StudyGroup> Groups { get; set; } = [];
}

/// <summary>Study group (e.g. IT-2101). Year = intake year: all groups of a faculty with the same year form a cohort.</summary>
public class StudyGroup
{
    public int Id { get; set; }
    public int FacultyId { get; set; }
    public Faculty Faculty { get; set; } = null!;
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [MaxLength(30)] public string Name { get; set; } = "";
    /// <summary>Intake year (cohort), e.g. 2024.</summary>
    public int Year { get; set; }
    /// <summary>Teacher who looks after the group.</summary>
    public int? CuratorId { get; set; }
    public User? Curator { get; set; }
    /// <summary>Student of the group who helps the curator.</summary>
    public int? LeaderId { get; set; }
    public User? Leader { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Academic period. Exactly one is current; past ones are kept as the archive.</summary>
public class Semester
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    public DateTime StartsOn { get; set; }
    public DateTime EndsOn { get; set; }
    public bool IsCurrent { get; set; }
}

// ------------------------------------------------------------------ course sections

/// <summary>
/// A course split into sections: each has its own groups, teachers and deadlines; the content is shared.
/// A student belongs to at most one section of a course (Enrollment.SectionId).
/// </summary>
public class CourseSection
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    [MaxLength(100)] public string Name { get; set; } = "";
    /// <summary>0 = no limit.</summary>
    public int Capacity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<SectionTeacher> Teachers { get; set; } = [];
    public List<SectionGroup> Groups { get; set; } = [];
}

/// <summary>Kind: lecturer | practice | assistant.</summary>
public class SectionTeacher
{
    public int Id { get; set; }
    public int SectionId { get; set; }
    public CourseSection Section { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(20)] public string Kind { get; set; } = "practice";
}

public class SectionGroup
{
    public int Id { get; set; }
    public int SectionId { get; set; }
    public CourseSection Section { get; set; } = null!;
    public int GroupId { get; set; }
    public StudyGroup Group { get; set; } = null!;
}

/// <summary>A section's own deadline for an assignment (overrides AssignmentEntity.DueAt / DueDays).</summary>
public class SectionDeadline
{
    public int Id { get; set; }
    public int SectionId { get; set; }
    public CourseSection Section { get; set; } = null!;
    public int AssignmentId { get; set; }
    public AssignmentEntity Assignment { get; set; } = null!;
    public DateTime DueAt { get; set; }
}

/// <summary>One student's extended deadline for one assignment (Teacher → Gradebook → Extend).</summary>
public class DeadlineExtension
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public AssignmentEntity Assignment { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime DueAt { get; set; }
    [MaxLength(300)] public string? Reason { get; set; }
    public int GrantedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ------------------------------------------------------------------ invitations

/// <summary>
/// A reusable join link / 6-character code for a course (optionally one section).
/// Expiry, a seat limit, "needs approval" and revoke are checked on every use.
/// </summary>
public class CourseInviteLink
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    public int? SectionId { get; set; }
    public CourseSection? Section { get; set; }
    /// <summary>Six characters from an unambiguous alphabet (no 0/O, 1/I) — typed from the projector.</summary>
    [MaxLength(6)] public string Code { get; set; } = "";
    public DateTime? ExpiresAt { get; set; }
    /// <summary>0 = no limit.</summary>
    public int MaxUses { get; set; }
    public int Uses { get; set; }
    public bool NeedsApproval { get; set; }
    public bool Revoked { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// A personal invitation (by email or by picking groups). Status flow:
/// sent → opened → registered → accepted | declined | expired; pending = asked to join via a link that needs approval.
/// </summary>
public class CourseInvite
{
    public const string Sent = "sent", Opened = "opened", Registered = "registered", Accepted = "accepted",
        Declined = "declined", Expired = "expired", Pending = "pending", Rejected = "rejected";

    public int Id { get; set; }
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    public int? SectionId { get; set; }
    public CourseSection? Section { get; set; }
    [MaxLength(256)] public string Email { get; set; } = "";
    public int? UserId { get; set; }
    public User? User { get; set; }
    /// <summary>Secret part of the personal link (/join/i/{token}); only its owner can accept.</summary>
    [MaxLength(40)] public string Token { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = Sent;
    /// <summary>Link the request came from (for "needs approval" links).</summary>
    public int? LinkId { get; set; }
    [MaxLength(500)] public string? Message { get; set; }
    public int InvitedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? OpenedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public DateTime? RemindedAt { get; set; }
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(30);
    /// <summary>Email waiting in the background queue (null = sent or not needed).</summary>
    public DateTime? EmailQueuedAt { get; set; }
    /// <summary>Interface language of the teacher at the moment of inviting — the letter is written in it.</summary>
    [MaxLength(5)] public string Lang { get; set; } = "ru";
    /// <summary>Public address of the site when the invitation was made (the background mailer has no request).</summary>
    [MaxLength(200)] public string BaseUrl { get; set; } = "";
}
