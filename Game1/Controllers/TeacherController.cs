using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>Teacher area on SQL Server: own courses, enrolled students, their progress, activity and test
/// results, grading of real submissions, messages and invitations, and reports built from the database (Services/ReportBuilder).</summary>
[Authorize(Roles = "teacher,admin")]
public class TeacherController(IEduDataService data, AssignmentStore assignments, AppDbContext db, LangService L, CourseStudio studio, Notifier notifier,
    GameService games, AuditLog audit, EmailSender mail, ILogger<TeacherController> log,
    ReportBuilder reports, AiTutor aiTutor, AccessService access) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("admin");

    public IActionResult Index() => RedirectToAction(nameof(Dashboard));

    public IActionResult Dashboard() => View(data);

    public IActionResult Students()
    {
        ViewData["MyCourses"] = MyCourses().Where(c => c.Status == "published").OrderBy(c => c.Title).Select(c => new { c.Id, c.Title }).ToList()
            .Select(c => (c.Id, c.Title)).ToList();
        return View(data.GetStudents());
    }

    /// <summary>Courses I work in: my own and those where I teach a section (all for an admin).</summary>
    private IQueryable<CourseEntity> MyCourses() => access.TaughtCourses(MyId);

    /// <summary>A personal message to a student of one of my courses: a notification in their bell and an email.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Message(int id, string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Length is 0 or > 1000)
        {
            TempData["Error"] = L.T("Напишите сообщение (до 1000 символов).", "Хабарлама жазыңыз (1000 таңбаға дейін).", "Write a message (up to 1000 characters).");
            return RedirectToAction(nameof(Students));
        }
        var taught = access.TaughtEnrollments(MyId);
        var student = await db.Users.FirstOrDefaultAsync(u => u.Id == id && taught.Any(e => e.UserId == id));
        if (student == null) return NotFound();

        var from = await MyNameAsync();
        await notifier.NotifyAsync(id, "reminder", new { from, text }, "/Student/Dashboard");
        var name = PlatformSettings.Current.PlatformName;
        static string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        try
        {
            await mail.SendAsync(student.Email, L.T($"Сообщение от преподавателя {from}", $"Оқытушы {from} хабарламасы", $"Message from {from}"),
                $@"<div style=""font-family:Arial,sans-serif;font-size:15px;color:#1f2937""><p><b>{E(from)}</b>:</p><p style=""white-space:pre-wrap"">{E(text)}</p><p style=""color:#6b7280"">— {E(name)}</p></div>",
                $"{from}:\n\n{text}\n\n— {name}");
        }
        catch (Exception ex) { log.LogError(ex, "Message email to {Email} failed", student.Email); }
        await audit.LogAsync("role", "teacher_message", student.Email);
        TempData["Success"] = L.T($"Сообщение отправлено: {student.FirstName} {student.LastName}", $"Хабарлама жіберілді: {student.FirstName} {student.LastName}", $"Message sent to {student.FirstName} {student.LastName}");
        return RedirectToAction(nameof(Students));
    }

    /// <summary>
    /// Invites people to one of my published courses by email (no limit — letters go through the background queue).
    /// The status of every invitation is then on Teacher → My courses → Sections &amp; invitations.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(string? emails, int courseId, string? text, [FromServices] InviteService invites)
    {
        var course = await access.OwnedCourseAsync(courseId);
        if (course is not { Status: "published" }) return NotFound();
        var check = new System.ComponentModel.DataAnnotations.EmailAddressAttribute();
        var list = (emails ?? "").Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim().ToLowerInvariant()).Where(e => e.Length <= 256 && check.IsValid(e)).Distinct().ToList();
        if (list.Count is 0 or > 5000)
        {
            TempData["Error"] = L.T("Укажите от 1 до 5000 email-адресов.", "1-ден 5000-ға дейін email көрсетіңіз.", "Enter 1 to 5000 email addresses.");
            return RedirectToAction(nameof(Students));
        }
        var r = await invites.InviteEmailsAsync(course, null, list, text, MyId, L.Current, $"{Request.Scheme}://{Request.Host}{Request.PathBase}", await MyNameAsync());
        await audit.LogAsync("role", "course_invite", $"{course.Title}: {r.Created}");
        TempData["Success"] = L.T($"Приглашений создано: {r.Created}, пропущено: {r.Skipped}. Письма уходят в фоне.", $"Шақырулар жасалды: {r.Created}, өткізілді: {r.Skipped}. Хаттар фонда жіберіледі.", $"Invitations created: {r.Created}, skipped: {r.Skipped}. Letters are sent in the background.")
            + (mail.IsConfigured ? "" : " " + L.T("(Почта не настроена — письма записываются в лог сервера.)", "(Пошта бапталмаған — хаттар сервер логына жазылады.)", "(Email isn't set up — letters go to the server log.)"));
        return Redirect($"/Teacher/Invites/{course.Id}?tab=people");
    }

    /// <summary>The teacher's own courses (editable) and colleagues' published courses (view only).</summary>
    public async Task<IActionResult> Courses()
    {
        var uid = MyId;
        ViewData["Others"] = await studio.CardsAsync(db.Courses.Where(c => c.TeacherId != uid && c.Status == "published"));
        return View(await studio.CardsAsync(db.Courses.Where(c => c.TeacherId == uid)));
    }

    public IActionResult CreateCourse() => RedirectToAction("Create", "Studio");

    /// <summary>Nudges a student of one of the teacher's own courses: a real notification in their bell.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remind(int id)
    {
        if (!await access.TaughtEnrollments(MyId).AnyAsync(e => e.UserId == id)) return NotFound();

        await notifier.NotifyAsync(id, "reminder", new
        {
            from = await MyNameAsync(),
            text = L.T("Вы давно не заходили в курс — продолжите с того места, где остановились.",
                       "Курсқа кіргеніңізге көп болды — тоқтаған жеріңізден жалғастырыңыз.",
                       "You have not studied for a while — pick up where you left off."),
        }, "/Student/Courses");
        TempData["Success"] = L.T("Напоминание отправлено студенту", "Студентке еске салу жіберілді", "Reminder sent to the student");
        return RedirectToAction(nameof(Dashboard));
    }

    public async Task<IActionResult> Analytics()
    {
        // Game activity of the students of my courses (all students for an admin), last 30 days
        var me = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var students = await access.TaughtEnrollments(me).Where(e => e.User.Role == "student").Select(e => e.UserId).Distinct().ToListAsync();
        var since = DateTime.UtcNow.AddDays(-30);
        ViewData["Games"] = new GameStatsPanel(L.T("Игры студентов", "Студенттердің ойындары", "Students' games"),
            L.T("Ваши студенты за 30 дней", "Сіздің студенттеріңіз, 30 күн", "Your students, last 30 days"),
            await games.GameRowsAsync(students, since), [], await games.StudentRowsAsync(students, since));
        return View(data);
    }

    /// <summary>Report catalog with the teacher's export history (from the audit log).</summary>
    public async Task<IActionResult> Reports()
    {
        ViewData["History"] = await db.AuditEvents.Where(e => e.ActorId == MyId && (e.Action == "report_exported" || e.Action == "report_sent"))
            .OrderByDescending(e => e.Id).Take(10).ToListAsync();
        ViewData["Scope"] = await reports.ScopeAsync();
        return View(ReportBuilder.Kinds);
    }

    private static ReportBuilder.Filter F(string? kind, int days, int course, string[]? groups, string[]? cols) =>
        ReportBuilder.Normalize(new(kind ?? "progress", days, course, groups, cols));

    /// <summary>One report on screen with its filters; print = 1 opens the print dialog (save as PDF).</summary>
    public async Task<IActionResult> Report(string? kind, int days = 30, int course = 0, [FromQuery] string[]? groups = null,
        [FromQuery] string[]? cols = null, bool print = false, bool ai = false)
    {
        var f = F(kind, days, course, groups, cols);
        var r = await reports.BuildAsync(f);
        if (print)
        {
            await audit.LogAsync("export", "report_exported", ReportBuilder.Query(f) + "&format=pdf");
            if (ai && aiTutor.IsConfigured && r.Rows.Count > 0) ViewData["AiSummary"] = await AiSummaryAsync(r, f);
        }
        ViewData["Filter"] = f;
        ViewData["Print"] = print;
        ViewData["Scope"] = await reports.ScopeAsync();
        return View(r);
    }

    [RequirePermission("export")]
    public async Task<IActionResult> ReportCsv(string? kind, int days = 30, int course = 0, [FromQuery] string[]? groups = null, [FromQuery] string[]? cols = null)
    {
        var f = F(kind, days, course, groups, cols);
        var r = await reports.BuildAsync(f);
        await audit.LogAsync("export", "report_exported", ReportBuilder.Query(f) + "&format=csv");
        return File(ReportBuilder.ToCsv(r), "text/csv; charset=utf-8", $"report-{f.Kind}-{DateTime.Now:yyyy-MM-dd}.csv");
    }

    /// <summary>Emails the report as CSV to the dean's office address set in Admin → Settings.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    [RequirePermission("export")]
    public async Task<IActionResult> SendReport(string? kind, int days = 30, int course = 0, string[]? groups = null, string[]? cols = null, string? back = null)
    {
        var to = PlatformSettings.Current.DeanEmail;
        var goBack = back != null && Url.IsLocalUrl(back) ? back : Url.Action(nameof(Reports))!;
        if (to.Length == 0)
        {
            TempData["Error"] = L.T("Email деканата не задан — его указывает администратор в настройках.", "Деканат email-і берілмеген — оны әкімші баптауларда көрсетеді.", "The dean's office email isn't set — an administrator sets it in Settings.");
            return LocalRedirect(goBack);
        }
        var f = F(kind, days, course, groups, cols);
        var r = await reports.BuildAsync(f);
        var from = await MyNameAsync();
        var period = reports.PeriodName(f.Days);
        static string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        var intro = L.T($"{from} отправляет отчёт «{r.Title}» ({period}). Файл CSV во вложении, открывается в Excel.",
            $"{from} «{r.Title}» есебін жібереді ({period}). CSV файлы тіркемеде, Excel-де ашылады.",
            $"{from} is sending the report “{r.Title}” ({period}). The CSV file is attached and opens in Excel.");
        var stats = string.Join("; ", r.Stats.Select(s => $"{s.Label}: {s.Value}"));
        try
        {
            await mail.SendAsync(to, $"{r.Title} — {from}",
                $@"<div style=""font-family:Arial,sans-serif;font-size:15px;color:#1f2937""><p>{E(intro)}</p><p>{E(stats)}</p></div>",
                $"{intro}\n\n{stats}", ($"report-{f.Kind}-{DateTime.Now:yyyy-MM-dd}.csv", ReportBuilder.ToCsv(r), "text/csv"));
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Report email to {Email} failed", to);
            TempData["Error"] = L.T("Не удалось отправить письмо. Попробуйте позже.", "Хат жіберілмеді. Кейінірек көріңіз.", "The email couldn't be sent. Please try later.");
            return LocalRedirect(goBack);
        }
        await audit.LogAsync("export", "report_sent", ReportBuilder.Query(f) + "&format=csv&to=" + Uri.EscapeDataString(to));
        TempData["Success"] = L.T($"Отчёт отправлен в деканат ({to}).", $"Есеп деканатқа жіберілді ({to}).", $"Report sent to the dean's office ({to}).")
            + (mail.IsConfigured ? "" : " " + L.T("(Почта не настроена — письмо записано в лог сервера.)", "(Пошта бапталмаған — хат сервер логына жазылды.)", "(Email isn't set up — the letter went to the server log.)"));
        return LocalRedirect(goBack);
    }

    /// <summary>A short AI reading of the report for the printed version (names are left out of the prompt).</summary>
    private async Task<string?> AiSummaryAsync(ReportBuilder.Report r, ReportBuilder.Filter f)
    {
        var numeric = r.Headers.Select((h, i) => (h, i)).Where(x => r.Numeric[x.i]).ToList();
        var lines = r.Rows.Take(60).Select((row, n) => $"#{n + 1}: " + string.Join(", ", numeric.Select(x => $"{x.h}={row[x.i]}")));
        var prompt = $"Отчёт «{r.Title}», период: {reports.PeriodName(f.Days)}.\nИтоги: {string.Join("; ", r.Stats.Select(s => $"{s.Label}: {s.Value}"))}\n"
            + $"Строки (студенты обезличены):\n{string.Join("\n", lines)}\n\nНапиши 4–6 предложений для преподавателя: общая картина, кто отстаёт (по номерам), что сделать на следующей неделе. Без таблиц и списков.";
        var lang = L.Current switch { "kk" => "казахском", "en" => "английском", _ => "русском" };
        var reply = await aiTutor.AskAsync($"Ты — аналитик учебной платформы. Отвечай на {lang} языке, кратко и по делу.", [new(true, prompt)], maxTokens: 700);
        return reply.Text;
    }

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
    [RequirePermission("grade")]
    public async Task<IActionResult> Grade(int id, int score, string? feedback)
    {
        if (await GradableAsync(id) is not { } sub) return NotFound();
        await assignments.GradeAsync(sub, score, feedback, MyId, await MyNameAsync());
        var student = await db.Users.Where(u => u.Id == sub.UserId).Select(u => u.Email).FirstOrDefaultAsync();
        await audit.LogAsync("grade", "graded", $"{sub.Score}/{sub.Assignment.MaxScore} · {student} · {sub.Assignment.Title}");
        TempData["Success"] = L.T("Оценка утверждена, студент получил уведомление", "Баға бекітілді, студентке хабарлама жіберілді", "Grade approved, the student was notified");
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequirePermission("grade")]
    public async Task<IActionResult> Return(int id, string? reason)
    {
        if (await GradableAsync(id) is not { } sub) return NotFound();
        await assignments.ReturnAsync(sub, reason, MyId, await MyNameAsync());
        var student = await db.Users.Where(u => u.Id == sub.UserId).Select(u => u.Email).FirstOrDefaultAsync();
        await audit.LogAsync("grade", "returned", $"{student} · {sub.Assignment.Title}");
        TempData["Success"] = L.T("Работа возвращена студенту", "Жұмыс студентке қайтарылды", "Work returned to the student");
        return RedirectToAction(nameof(Review), new { id });
    }

    /// <summary>Download of a submitted file, for the teacher whose course it was handed in on.</summary>
    public async Task<IActionResult> SubmissionFile(int id)
    {
        var f = await db.SubmissionFiles
            .Include(x => x.Submission).ThenInclude(s => s.Assignment).ThenInclude(a => a.Course)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (f == null || !await assignments.Reviewable(MyId, IsAdmin).AnyAsync(s => s.Id == f.SubmissionId)) return NotFound();
        var path = assignments.PathOf(f);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", f.FileName);
    }
}
