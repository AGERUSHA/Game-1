using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Teacher → My courses → "Sections and invitations" for one course the teacher owns:
/// sections (groups, teachers, capacity), join links / codes with a projector QR, invitations by email or whole groups,
/// the acceptance funnel with per-invitation status, reminders and approval of join requests.
/// </summary>
[Authorize(Roles = "teacher,admin")]
[Route("Teacher/Invites/{id:int}")]
public class CourseManageController(AppDbContext db, AccessService access, InviteService invites, LangService L, AuditLog audit, ContentText content, IConfiguration config) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public record PageModel(CourseEntity Course, List<CourseSection> Sections, Dictionary<int, int> SectionCounts, List<CourseInviteLink> Links,
        List<CourseInvite> Invites, InviteService.Funnel Funnel, List<Faculty> Tree, Dictionary<int, int> GroupSizes, int Enrolled, Dictionary<int, string> UserNames);

    [HttpGet("")]
    public async Task<IActionResult> Index(int id, string? tab)
    {
        var course = await access.OwnedCourseAsync(id);
        if (course == null) return NotFound();
        await invites.ExpireAsync(id);
        var sections = await db.CourseSections.Where(s => s.CourseId == id).Include(s => s.Teachers).ThenInclude(t => t.User)
            .Include(s => s.Groups).ThenInclude(g => g.Group).OrderBy(s => s.Name).ToListAsync();
        var counts = await db.Enrollments.Where(e => e.CourseId == id && e.SectionId != null).GroupBy(e => e.SectionId!.Value)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var links = await db.CourseInviteLinks.Where(l => l.CourseId == id).Include(l => l.Section).OrderByDescending(l => l.CreatedAt).ToListAsync();
        var list = await db.CourseInvites.Where(i => i.CourseId == id).Include(i => i.Section).OrderByDescending(i => i.CreatedAt).Take(500).ToListAsync();
        var tree = await db.Faculties.Include(f => f.Groups.OrderBy(g => g.Name)).OrderBy(f => f.Name).AsSplitQuery().ToListAsync();
        var sizes = await db.Users.Where(u => u.Role == "student" && u.GroupId != null).GroupBy(u => u.GroupId!.Value)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var userIds = list.Where(i => i.UserId != null).Select(i => i.UserId!.Value).Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        ViewData["Tab"] = tab is "links" or "invite" or "people" or "requests" ? tab : "sections";
        return View(new PageModel(course, sections, counts, links, list, await invites.FunnelAsync(id), tree, sizes,
            await db.Enrollments.CountAsync(e => e.CourseId == id), names));
    }

    private IActionResult Back(int id, string tab, string msg, bool error = false)
    {
        TempData[error ? "Error" : "Success"] = msg;
        return Redirect($"/Teacher/Invites/{id}?tab={tab}");
    }

    private Task<CourseSection?> SectionAsync(int courseId, int? sectionId) =>
        sectionId is int s ? db.CourseSections.FirstOrDefaultAsync(x => x.Id == s && x.CourseId == courseId) : Task.FromResult<CourseSection?>(null);

    /// <summary>
    /// Links in invitation e-mails. A configured App:PublicBaseUrl wins: the Host header of a request can be forged,
    /// and a forged host must never end up in a link mailed to students.
    /// </summary>
    private string BaseUrl => config["App:PublicBaseUrl"] is { Length: > 0 } u ? u.TrimEnd('/') : $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
    private async Task<string> MyNameAsync() => await db.Users.Where(u => u.Id == MyId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstAsync();

    // ------------------------------------------------------------------ sections

    [HttpPost("Section"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSection(int id, string? name, int capacity, int[]? groups)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        name = (name ?? "").Trim();
        if (name.Length is 0 or > 100) return Back(id, "sections", L.T("Назовите секцию (до 100 символов).", "Секцияға атау беріңіз (100 таңбаға дейін).", "Name the section (up to 100 characters)."), true);
        if (await db.CourseSections.AnyAsync(s => s.CourseId == id && s.Name == name))
            return Back(id, "sections", L.T("Секция с таким названием уже есть.", "Мұндай атаулы секция бар.", "A section with this name already exists."), true);
        var section = new CourseSection { CourseId = id, Name = name, Capacity = Math.Clamp(capacity, 0, 10000) };
        db.CourseSections.Add(section);
        await db.SaveChangesAsync();
        await SetGroupsAsync(section.Id, groups);
        await audit.LogAsync("role", "section_created", $"{course.Title} · {name}");
        return Back(id, "sections", L.T("Секция создана.", "Секция жасалды.", "Section created."));
    }

    private async Task SetGroupsAsync(int sectionId, int[]? groups)
    {
        var valid = groups is { Length: > 0 } ? await db.StudyGroups.Where(g => groups.Contains(g.Id)).Select(g => g.Id).ToListAsync() : [];
        await db.SectionGroups.Where(g => g.SectionId == sectionId && !valid.Contains(g.GroupId)).ExecuteDeleteAsync();
        var have = await db.SectionGroups.Where(g => g.SectionId == sectionId).Select(g => g.GroupId).ToListAsync();
        foreach (var g in valid.Except(have)) db.SectionGroups.Add(new SectionGroup { SectionId = sectionId, GroupId = g });
        await db.SaveChangesAsync();
    }

    [HttpPost("Section/{sid:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSection(int id, int sid, string? name, int capacity, int[]? groups)
    {
        if (await access.OwnedCourseAsync(id) == null || await SectionAsync(id, sid) is not { } s) return NotFound();
        name = (name ?? "").Trim();
        if (name.Length is > 0 and <= 100) s.Name = name;
        s.Capacity = Math.Clamp(capacity, 0, 10000);
        await db.SaveChangesAsync();
        await SetGroupsAsync(sid, groups);
        return Back(id, "sections", L.T("Секция сохранена.", "Секция сақталды.", "Section saved."));
    }

    [HttpPost("Section/{sid:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSection(int id, int sid)
    {
        if (await access.OwnedCourseAsync(id) is not { } course || await SectionAsync(id, sid) is not { } s) return NotFound();
        // students stay in the course, just without a section; links and invitations of the section open the whole course
        await db.Enrollments.Where(e => e.SectionId == sid).ExecuteUpdateAsync(x => x.SetProperty(e => e.SectionId, (int?)null));
        await db.CourseInviteLinks.Where(l => l.SectionId == sid).ExecuteUpdateAsync(x => x.SetProperty(l => l.SectionId, (int?)null));
        await db.CourseInvites.Where(i => i.SectionId == sid).ExecuteUpdateAsync(x => x.SetProperty(i => i.SectionId, (int?)null));
        db.CourseSections.Remove(s);
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "section_deleted", $"{course.Title} · {s.Name}");
        return Back(id, "sections", L.T("Секция удалена, студенты остались в курсе.", "Секция жойылды, студенттер курста қалды.", "Section deleted; its students stay in the course."));
    }

    [HttpPost("Section/{sid:int}/Teacher"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTeacher(int id, int sid, string? email, string? kind)
    {
        if (await access.OwnedCourseAsync(id) is not { } course || await SectionAsync(id, sid) == null) return NotFound();
        var addr = (email ?? "").Trim().ToLowerInvariant();
        var t = await db.Users.FirstOrDefaultAsync(u => u.Email == addr && (u.Role == "teacher" || u.Role == "admin") && u.Status == "active");
        if (t == null) return Back(id, "sections", L.T("Преподаватель с таким email не найден.", "Мұндай email-мен оқытушы табылмады.", "No teacher with this email."), true);
        if (await db.SectionTeachers.AnyAsync(x => x.SectionId == sid && x.UserId == t.Id))
            return Back(id, "sections", L.T("Этот преподаватель уже в секции.", "Бұл оқытушы секцияда бар.", "This teacher is already in the section."), true);
        db.SectionTeachers.Add(new SectionTeacher { SectionId = sid, UserId = t.Id, Kind = kind is "lecturer" or "assistant" ? kind : "practice" });
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "section_teacher_added", $"{course.Title} · {t.Email}");
        return Back(id, "sections", L.T("Преподаватель добавлен в секцию.", "Оқытушы секцияға қосылды.", "Teacher added to the section."));
    }

    [HttpPost("Section/{sid:int}/Teacher/{tid:int}/Remove"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTeacher(int id, int sid, int tid)
    {
        if (await access.OwnedCourseAsync(id) == null) return NotFound();
        await db.SectionTeachers.Where(t => t.Id == tid && t.SectionId == sid && t.Section.CourseId == id).ExecuteDeleteAsync();
        return Back(id, "sections", L.T("Преподаватель убран из секции.", "Оқытушы секциядан алынды.", "Teacher removed from the section."));
    }

    // ------------------------------------------------------------------ links and codes

    [HttpPost("Link"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLink(int id, int? sectionId, int days = 14, int maxUses = 0, bool approval = false)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        if (course.Status != "published") return Back(id, "links", L.T("Сначала опубликуйте курс.", "Алдымен курсты жариялаңыз.", "Publish the course first."), true);
        var section = await SectionAsync(id, sectionId);
        var link = await invites.CreateLinkAsync(id, section?.Id, days, maxUses, approval, MyId);
        await audit.LogAsync("role", "invite_link_created", $"{course.Title} · {link.Code}");
        return Back(id, "links", L.T($"Код курса: {link.Code}", $"Курс коды: {link.Code}", $"Course code: {link.Code}"));
    }

    [HttpPost("Link/{lid:int}/Revoke"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeLink(int id, int lid)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        var n = await db.CourseInviteLinks.Where(l => l.Id == lid && l.CourseId == id).ExecuteUpdateAsync(x => x.SetProperty(l => l.Revoked, true));
        if (n == 0) return NotFound();
        await audit.LogAsync("role", "invite_link_revoked", course.Title);
        return Back(id, "links", L.T("Ссылка отозвана — по ней больше нельзя записаться.", "Сілтеме кері қайтарылды — енді ол арқылы жазылуға болмайды.", "Link revoked — nobody can join with it any more."));
    }

    /// <summary>Full-screen code + QR for the projector.</summary>
    [HttpGet("Qr/{lid:int}")]
    public async Task<IActionResult> Qr(int id, int lid)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        var link = await db.CourseInviteLinks.Include(l => l.Section).FirstOrDefaultAsync(l => l.Id == lid && l.CourseId == id);
        if (link == null) return NotFound();
        ViewData["Url"] = $"{BaseUrl}/join/{link.Code}";
        ViewData["Course"] = content.X(course.Title, L.Current);
        return View(link);
    }

    // ------------------------------------------------------------------ invitations

    [HttpPost("Emails"), ValidateAntiForgeryToken]
    public async Task<IActionResult> InviteEmails(int id, string? emails, int? sectionId, string? message)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        if (course.Status != "published") return Back(id, "invite", L.T("Сначала опубликуйте курс.", "Алдымен курсты жариялаңыз.", "Publish the course first."), true);
        var check = new System.ComponentModel.DataAnnotations.EmailAddressAttribute();
        var raw = (emails ?? "").Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim().ToLowerInvariant()).ToList();
        var valid = raw.Where(e => e.Length <= 256 && check.IsValid(e)).Distinct().ToList();
        if (valid.Count == 0) return Back(id, "invite", L.T("Укажите хотя бы один правильный email.", "Кемінде бір дұрыс email көрсетіңіз.", "Enter at least one valid email."), true);
        if (valid.Count > 5000) return Back(id, "invite", L.T("За один раз — до 5000 адресов.", "Бір рет — 5000 мекенжайға дейін.", "Up to 5000 addresses at a time."), true);
        var section = await SectionAsync(id, sectionId);
        var r = await invites.InviteEmailsAsync(course, section?.Id, valid, message, MyId, L.Current, BaseUrl, await MyNameAsync());
        await audit.LogAsync("role", "course_invite", $"{course.Title}: {r.Created}");
        var bad = raw.Distinct().Count() - valid.Count;
        return Back(id, "people", L.T($"Приглашений создано: {r.Created}. Пропущено (уже в курсе, уже приглашены или не студенты): {r.Skipped}.", $"Шақырулар жасалды: {r.Created}. Өткізілді (курста бар, шақырылған немесе студент емес): {r.Skipped}.", $"Invitations created: {r.Created}. Skipped (already in the course, already invited or not students): {r.Skipped}.")
            + (bad > 0 ? " " + L.T($"Неверных адресов: {bad}.", $"Қате мекенжайлар: {bad}.", $"Invalid addresses: {bad}.") : "")
            + " " + L.T("Письма уходят в фоне.", "Хаттар фонда жіберіледі.", "Letters are sent in the background."));
    }

    [HttpPost("Groups"), ValidateAntiForgeryToken]
    public async Task<IActionResult> InviteGroups(int id, int[]? groups, int[]? faculties, int? year, int? sectionId, string? mode, string? message)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        if (course.Status != "published") return Back(id, "invite", L.T("Сначала опубликуйте курс.", "Алдымен курсты жариялаңыз.", "Publish the course first."), true);
        // whole faculties (optionally one intake year = a cohort) expand to their groups
        var ids = new HashSet<int>(groups ?? []);
        if (faculties is { Length: > 0 })
            foreach (var g in await db.StudyGroups.Where(g => faculties.Contains(g.FacultyId) && (year == null || g.Year == year)).Select(g => g.Id).ToListAsync()) ids.Add(g);
        if (ids.Count == 0) return Back(id, "invite", L.T("Выберите группы, поток или факультет.", "Топтарды, ағынды немесе факультетті таңдаңыз.", "Pick groups, a cohort or a faculty."), true);
        var section = await SectionAsync(id, sectionId);
        var enroll = mode == "enroll";
        var r = await invites.InviteGroupsAsync(course, section?.Id, ids, enroll, message, MyId, L.Current, BaseUrl, await MyNameAsync());
        await audit.LogAsync("role", enroll ? "groups_enrolled" : "course_invite", $"{course.Title}: {ids.Count} groups, {(enroll ? r.Enrolled : r.Created)} students");
        return Back(id, enroll ? "sections" : "people", enroll
            ? L.T($"Зачислено студентов: {r.Enrolled} (уже были в курсе: {r.Skipped}).", $"Қабылданған студенттер: {r.Enrolled} (курста бұрыннан бар: {r.Skipped}).", $"Students enrolled: {r.Enrolled} (already in the course: {r.Skipped}).")
            : L.T($"Приглашений создано: {r.Created}, пропущено: {r.Skipped}.", $"Шақырулар жасалды: {r.Created}, өткізілді: {r.Skipped}.", $"Invitations created: {r.Created}, skipped: {r.Skipped}."));
    }

    [HttpPost("Remind"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Remind(int id, int[]? ids)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        var n = await invites.RemindAsync(id, ids);
        if (n > 0) await audit.LogAsync("role", "invite_reminded", $"{course.Title}: {n}");
        return Back(id, "people", n > 0
            ? L.T($"Напоминания поставлены в очередь: {n}.", $"Еске салулар кезекке қойылды: {n}.", $"Reminders queued: {n}.")
            : L.T("Некому напоминать: напомнить можно через сутки после приглашения и не чаще раза в день.", "Еске салатын ешкім жоқ: шақырудан бір тәуліктен кейін және күніне бір реттен жиі емес еске салуға болады.", "Nobody to remind: a reminder is possible a day after inviting and at most once a day."));
    }

    [HttpPost("Decide"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, int[]? ids, bool approve)
    {
        if (await access.OwnedCourseAsync(id) is not { } course) return NotFound();
        var n = await invites.DecideAsync(id, ids ?? [], approve);
        if (n > 0) await audit.LogAsync("role", approve ? "join_approved" : "join_rejected", $"{course.Title}: {n}");
        return Back(id, "requests", approve ? L.T($"Одобрено заявок: {n}.", $"Мақұлданған өтінімдер: {n}.", $"Requests approved: {n}.")
            : L.T($"Отклонено заявок: {n}.", $"Қабылданбаған өтінімдер: {n}.", $"Requests rejected: {n}."));
    }

    /// <summary>Withdraws an open invitation (the link in the letter stops working).</summary>
    [HttpPost("Cancel/{iid:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, int iid)
    {
        if (await access.OwnedCourseAsync(id) == null) return NotFound();
        await db.CourseInvites.Where(i => i.Id == iid && i.CourseId == id && i.Status != CourseInvite.Accepted)
            .ExecuteUpdateAsync(x => x.SetProperty(i => i.Status, CourseInvite.Expired).SetProperty(i => i.EmailQueuedAt, (DateTime?)null));
        return Back(id, "people", L.T("Приглашение отозвано.", "Шақыру кері қайтарылды.", "Invitation withdrawn."));
    }
}
