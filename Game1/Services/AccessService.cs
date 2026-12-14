using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// One place for "who may see / do what", instead of scattered ifs:
/// - teacher: own courses (all sections) plus sections they teach in other courses (only those students);
/// - curator: a teacher assigned to groups — sees those students' progress;
/// - class leader: a student assigned to a group — sees a summary of the group without grades;
/// - dean: an account with the role "dean" — sees and manages only the faculties they run;
/// - admin: everything.
/// The permission matrix on Admin → Roles (Rbac) is applied on top: a cell set to "n" takes the right away.
/// </summary>
public class AccessService(AppDbContext db, IHttpContextAccessor http)
{
    private ClaimsPrincipal? Principal => http.HttpContext?.User;
    public int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public string Role => Principal?.FindFirstValue(ClaimTypes.Role) ?? "";
    public bool IsAdmin => Role == "admin";

    // ------------------------------------------------------------------ derived roles

    /// <summary>Groups the user curates (empty for non-curators).</summary>
    public IQueryable<StudyGroup> CuratedGroups(int uid) => db.StudyGroups.Where(g => g.CuratorId == uid);

    /// <summary>Group the user is class leader of, if any.</summary>
    public Task<StudyGroup?> LedGroupAsync(int uid) => db.StudyGroups.Include(g => g.Faculty).FirstOrDefaultAsync(g => g.LeaderId == uid);

    /// <summary>Faculties a dean runs (all of them for an admin).</summary>
    public IQueryable<Faculty> DeanFaculties(int uid) => IsAdmin ? db.Faculties : db.Faculties.Where(f => f.DeanId == uid);

    /// <summary>Every role key that applies to the user: the account role plus curator / leader from the structure.</summary>
    public async Task<List<string>> RolesAsync(int uid, string role)
    {
        var list = new List<string> { role };
        if (await db.StudyGroups.AnyAsync(g => g.CuratorId == uid)) list.Add("curator");
        if (await db.StudyGroups.AnyAsync(g => g.LeaderId == uid)) list.Add("leader");
        return list;
    }

    /// <summary>The Admin → Roles matrix: true when any of the user's roles has this permission (full or limited).</summary>
    public async Task<bool> CanAsync(string perm)
    {
        if (UserId is not int uid) return false;
        if (IsAdmin) return true;
        var p = Rbac.Perms.FirstOrDefault(x => x.Key == perm);
        if (p == null) return false;
        foreach (var r in await RolesAsync(uid, Role))
            if (Rbac.Cell(PlatformSettings.Current, p, r) != "n") return true;
        return false;
    }

    // ------------------------------------------------------------------ teaching scope

    /// <summary>Enrollments a teacher may see: own courses, and their sections in someone else's course.</summary>
    public IQueryable<Enrollment> TaughtEnrollments(int uid) =>
        IsAdmin ? db.Enrollments
        : db.Enrollments.Where(e => e.Course.TeacherId == uid
            || (e.SectionId != null && db.SectionTeachers.Any(t => t.SectionId == e.SectionId && t.UserId == uid)));

    /// <summary>Courses a teacher works in (owner or section teacher).</summary>
    public IQueryable<CourseEntity> TaughtCourses(int uid) =>
        IsAdmin ? db.Courses
        : db.Courses.Where(c => c.TeacherId == uid || db.CourseSections.Any(s => s.CourseId == c.Id && s.Teachers.Any(t => t.UserId == uid)));

    /// <summary>Course owner (or admin): manages sections, invitations and every student of the course.</summary>
    public Task<CourseEntity?> OwnedCourseAsync(int courseId) =>
        UserId is int uid ? db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && (IsAdmin || c.TeacherId == uid)) : Task.FromResult<CourseEntity?>(null);

    /// <summary>Submissions a teacher may grade: on own courses, or by students of their sections.</summary>
    public IQueryable<SubmissionEntity> Gradable(int uid) =>
        IsAdmin ? db.Submissions
        : db.Submissions.Where(s => s.Assignment.Course.TeacherId == uid
            || db.Enrollments.Any(e => e.UserId == s.UserId && e.CourseId == s.Assignment.CourseId && e.SectionId != null
                && db.SectionTeachers.Any(t => t.SectionId == e.SectionId && t.UserId == uid)));

    // ------------------------------------------------------------------ people

    /// <summary>Students a staff member may look at: taught, curated, or in a faculty they run.</summary>
    public IQueryable<User> VisibleStudents(int uid)
    {
        if (IsAdmin) return db.Users.Where(u => u.Role == "student");
        var taught = TaughtEnrollments(uid).Select(e => e.UserId);
        var curated = CuratedGroups(uid).Select(g => g.Id);
        var faculties = db.Faculties.Where(f => f.DeanId == uid).Select(f => f.Id);
        return db.Users.Where(u => u.Role == "student" && (taught.Contains(u.Id)
            || (u.GroupId != null && curated.Contains(u.GroupId.Value))
            || (u.GroupId != null && faculties.Contains(u.StudyGroup!.FacultyId))));
    }

    public Task<bool> CanSeeStudentAsync(int viewerId, int studentId) =>
        VisibleStudents(viewerId).AnyAsync(u => u.Id == studentId);

    /// <summary>A dean may manage this group (it belongs to one of their faculties).</summary>
    public Task<bool> ManagesGroupAsync(int uid, int groupId) =>
        IsAdmin ? db.StudyGroups.AnyAsync(g => g.Id == groupId) : db.StudyGroups.AnyAsync(g => g.Id == groupId && g.Faculty.DeanId == uid);

    /// <summary>
    /// Before an account is deleted: clear the places that point at it without cascading
    /// (curator / leader of a group, invitations it received). Faculties drop their dean by themselves (SET NULL).
    /// </summary>
    public static async Task ReleaseUserAsync(AppDbContext db, int userId)
    {
        await db.StudyGroups.Where(g => g.CuratorId == userId).ExecuteUpdateAsync(s => s.SetProperty(g => g.CuratorId, (int?)null));
        await db.StudyGroups.Where(g => g.LeaderId == userId).ExecuteUpdateAsync(s => s.SetProperty(g => g.LeaderId, (int?)null));
        await db.CourseInvites.Where(i => i.UserId == userId).ExecuteDeleteAsync();
        // party-game rows that keep only the user id (no foreign key, so no cascade)
        await db.PartyMistakes.Where(m => m.UserId == userId).ExecuteDeleteAsync();
        await db.PlayerReports.Where(r => r.ReporterId == userId).ExecuteDeleteAsync();
        // friends and island likes pointing at the user (the second key has no cascade)
        await db.Friendships.Where(f => f.FriendId == userId).ExecuteDeleteAsync();
        await db.IslandLikes.Where(l => l.OwnerId == userId).ExecuteDeleteAsync();
    }
}

/// <summary>
/// [RequirePermission("grade")]: the action runs only when the Admin → Roles matrix gives one of the user's roles that right.
/// Without it the user gets 403 (the friendly "no access" page).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string perm) : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var access = context.HttpContext.RequestServices.GetRequiredService<AccessService>();
        if (!await access.CanAsync(perm)) { context.Result = new ForbidResult(); return; }
        await next();
    }
}
