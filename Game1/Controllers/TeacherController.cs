using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>Teacher area. Grading works on real submissions from SQL Server; the rest is still mock data.</summary>
[Authorize(Roles = "teacher,admin")]
public class TeacherController(IEduDataService data, AssignmentStore assignments, AppDbContext db, LangService L, CourseStudio studio) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("admin");

    public IActionResult Index() => RedirectToAction(nameof(Dashboard));

    public IActionResult Dashboard() => View(data);

    public IActionResult Students() => View(data.GetStudents());

    /// <summary>The teacher's own courses (editable) and colleagues' published courses (view only).</summary>
    public async Task<IActionResult> Courses()
    {
        var uid = MyId;
        ViewData["Others"] = await studio.CardsAsync(db.Courses.Where(c => c.TeacherId != uid && c.Status == "published"));
        return View(await studio.CardsAsync(db.Courses.Where(c => c.TeacherId == uid)));
    }

    public IActionResult CreateCourse() => RedirectToAction("Create", "Studio");

    public IActionResult Analytics() => View(data);

    public IActionResult Reports() => View(data.GetReports());

    /// <summary>Grading queue: list on the left, selected work on the right. An empty queue shows no work.</summary>
    public IActionResult Review(int id = 0)
    {
        var queue = data.GetSubmissions();
        ViewData["Queue"] = queue;
        ViewData["Stats"] = data.GetReviewStats();

        var pick = id > 0 ? id : (queue.FirstOrDefault(s => s.Status == "new") ?? queue.FirstOrDefault())?.Id;
        if (pick is not int sid) return View((SubmissionDetail?)null);
        var current = data.GetSubmission(sid);
        if (current is null) return NotFound();
        return View(current);
    }

    /// <summary>A submission on a course this teacher owns (an admin may grade any).</summary>
    private Task<SubmissionEntity?> GradableAsync(int id) =>
        assignments.Reviewable(MyId, IsAdmin).Include(s => s.Assignment).FirstOrDefaultAsync(s => s.Id == id);

    private async Task<string> MyNameAsync() =>
        await db.Users.Where(u => u.Id == MyId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstAsync();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Grade(int id, int score, string? feedback)
    {
        if (await GradableAsync(id) is not { } sub) return NotFound();
        await assignments.GradeAsync(sub, score, feedback, MyId, await MyNameAsync());
        TempData["Success"] = L.T("Оценка утверждена, студент получил уведомление", "Баға бекітілді, студентке хабарлама жіберілді", "Grade approved, the student was notified");
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, string? reason)
    {
        if (await GradableAsync(id) is not { } sub) return NotFound();
        await assignments.ReturnAsync(sub, reason, MyId, await MyNameAsync());
        TempData["Success"] = L.T("Работа возвращена студенту", "Жұмыс студентке қайтарылды", "Work returned to the student");
        return RedirectToAction(nameof(Review), new { id });
    }

    /// <summary>Download of a submitted file, for the teacher whose course it was handed in on.</summary>
    public async Task<IActionResult> SubmissionFile(int id)
    {
        var f = await db.SubmissionFiles
            .Include(x => x.Submission).ThenInclude(s => s.Assignment).ThenInclude(a => a.Course)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (f == null || !(IsAdmin || f.Submission.Assignment.Course.TeacherId == MyId)) return NotFound();
        var path = assignments.PathOf(f);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", f.FileName);
    }
}
