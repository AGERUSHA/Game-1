using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Dean's office: sees only the faculties it runs (an admin sees all). Faculty dashboard with groups, at-risk students
/// and engagement, the student list and one-click reports (CSV for Excel, printable page → PDF).
/// The structure itself (groups, curators, students) is managed on /Structure with the same scope.
/// </summary>
[Authorize(Roles = "dean,admin")]
[Route("Dean")]
public class DeanController(AppDbContext db, AccessService access, CohortStats stats, LangService L, AuditLog audit) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public record DashboardModel(List<Faculty> Faculties, int? FacultyId, List<CohortStats.Row> Students, List<CohortStats.GroupRow> Groups,
        int Teachers, int Courses, Semester? Semester, int[] Activity, string[] ActivityLabels);

    private async Task<(List<Faculty> All, List<Faculty> Picked)> ScopeAsync(int? facultyId)
    {
        var all = await access.DeanFaculties(MyId).Include(f => f.Groups).OrderBy(f => f.Name).ToListAsync();   // Group.Faculty is fixed up by EF
        var picked = facultyId is int fid ? all.Where(f => f.Id == fid).ToList() : all;
        return (all, picked);
    }

    [HttpGet(""), HttpGet("Dashboard")]
    public async Task<IActionResult> Index(int? faculty)
    {
        var (all, picked) = await ScopeAsync(faculty);
        var groupIds = picked.SelectMany(f => f.Groups).Select(g => g.Id).ToList();
        var students = await stats.StudentsAsync(db.Users.Where(u => u.GroupId != null && groupIds.Contains(u.GroupId.Value)));
        var studentIds = students.Select(s => s.Id).ToList();
        var courseIds = await db.Enrollments.Where(e => studentIds.Contains(e.UserId)).Select(e => e.CourseId).Distinct().ToListAsync();
        var teachers = await db.Courses.Where(c => courseIds.Contains(c.Id) && c.TeacherId != null).Select(c => c.TeacherId).Distinct().CountAsync();

        // activity of the faculty's students over the last 8 weeks (distinct active students per week)
        var since = DateTime.UtcNow.Date.AddDays(-7 * 8);
        var events = await db.XpEvents.Where(x => studentIds.Contains(x.UserId) && x.CreatedAt >= since).Select(x => new { x.UserId, x.CreatedAt }).ToListAsync();
        var activity = Enumerable.Range(0, 8).Select(w => events.Where(e => e.CreatedAt >= since.AddDays(w * 7) && e.CreatedAt < since.AddDays(w * 7 + 7)).Select(e => e.UserId).Distinct().Count()).ToArray();
        var labels = Enumerable.Range(0, 8).Select(w => since.AddDays(w * 7).ToLocalTime().ToString("dd.MM")).ToArray();

        return View(new DashboardModel(all, faculty, students, CohortStats.Groups(picked.SelectMany(f => f.Groups), students),
            teachers, courseIds.Count, await db.Semesters.FirstOrDefaultAsync(s => s.IsCurrent), activity, labels));
    }

    [HttpGet("Students")]
    public async Task<IActionResult> Students(int? faculty, int? group, bool risk = false)
    {
        var (all, picked) = await ScopeAsync(faculty);
        var groupIds = picked.SelectMany(f => f.Groups).Select(g => g.Id).Where(id => group == null || id == group).ToList();
        var rows = await stats.StudentsAsync(db.Users.Where(u => u.GroupId != null && groupIds.Contains(u.GroupId.Value)));
        if (risk) rows = rows.Where(r => r.Risk).ToList();
        ViewData["Faculties"] = all;
        ViewData["Faculty"] = faculty;
        ViewData["Group"] = group;
        ViewData["RiskOnly"] = risk;
        return View(rows);
    }

    [HttpGet("Groups")]
    public IActionResult Groups() => Redirect("/Structure");

    [HttpGet("Reports")]
    public async Task<IActionResult> Reports(int? faculty)
    {
        var (all, _) = await ScopeAsync(faculty);
        ViewData["Faculties"] = all;
        ViewData["History"] = await db.AuditEvents.Where(e => e.ActorId == MyId && e.Action == "dean_report").OrderByDescending(e => e.Id).Take(10).ToListAsync();
        return View();
    }

    /// <summary>Faculty report: per-group summary + every student (CSV for Excel).</summary>
    [HttpGet("Report.csv"), RequirePermission("export")]
    public async Task<IActionResult> ReportCsv(int? faculty, bool riskOnly = false)
    {
        var (_, picked) = await ScopeAsync(faculty);
        var groupIds = picked.SelectMany(f => f.Groups).Select(g => g.Id).ToList();
        var rows = await stats.StudentsAsync(db.Users.Where(u => u.GroupId != null && groupIds.Contains(u.GroupId.Value)));
        if (riskOnly) rows = rows.Where(r => r.Risk).ToList();
        await audit.LogAsync("export", "dean_report", $"csv · {string.Join(", ", picked.Select(f => f.Name))}{(riskOnly ? " · risk" : "")}");
        return File(CohortStats.ToCsv(rows, L), "text/csv; charset=utf-8", $"faculty-report-{DateTime.Now:yyyy-MM-dd}.csv");
    }

    /// <summary>Printable accreditation summary (coverage, results, engagement) — the browser saves it as PDF.</summary>
    [HttpGet("Report"), RequirePermission("export")]
    public async Task<IActionResult> Report(int? faculty)
    {
        var (all, picked) = await ScopeAsync(faculty);
        var groupIds = picked.SelectMany(f => f.Groups).Select(g => g.Id).ToList();
        var students = await stats.StudentsAsync(db.Users.Where(u => u.GroupId != null && groupIds.Contains(u.GroupId.Value)));
        var studentIds = students.Select(s => s.Id).ToList();
        var courseIds = await db.Enrollments.Where(e => studentIds.Contains(e.UserId)).Select(e => e.CourseId).Distinct().ToListAsync();
        await audit.LogAsync("export", "dean_report", $"pdf · {string.Join(", ", picked.Select(f => f.Name))}");
        return View(new DashboardModel(all, faculty, students, CohortStats.Groups(picked.SelectMany(f => f.Groups), students),
            await db.Courses.Where(c => courseIds.Contains(c.Id) && c.TeacherId != null).Select(c => c.TeacherId).Distinct().CountAsync(), courseIds.Count,
            await db.Semesters.FirstOrDefaultAsync(s => s.IsCurrent), [], []));
    }
}
