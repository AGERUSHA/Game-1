using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Admin → Structure: faculties, departments / programmes, groups (with intake year = cohort), semesters;
/// assigning deans, curators and class leaders; moving students between groups.
/// A dean manages the groups of their own faculties through the same actions (scope checked in each one).
/// </summary>
[Authorize(Roles = "admin,dean")]
[Route("Structure")]
public class StructureController(AppDbContext db, AccessService access, LangService L, AuditLog audit) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("admin");

    public record PageModel(List<Faculty> Faculties, Dictionary<int, int> GroupSizes, List<Semester> Semesters,
        List<(int Id, string Name, string Email)> Deans, List<(int Id, string Name, string Email)> Teachers, int Ungrouped);

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var faculties = await access.DeanFaculties(MyId)
            .Include(f => f.Dean).Include(f => f.Departments.OrderBy(d => d.Name))
            .Include(f => f.Groups.OrderBy(g => g.Name)).ThenInclude(g => g.Curator)
            .Include(f => f.Groups).ThenInclude(g => g.Leader)
            .Include(f => f.Groups).ThenInclude(g => g.Department)
            .OrderBy(f => f.Name).AsSplitQuery().ToListAsync();
        var sizes = await db.Users.Where(u => u.Role == "student" && u.GroupId != null).GroupBy(u => u.GroupId!.Value)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var deans = (await db.Users.Where(u => u.Role == "dean" && u.Status == "active").OrderBy(u => u.LastName)
            .Select(u => new { u.Id, Name = (u.FirstName + " " + u.LastName).Trim(), u.Email }).ToListAsync()).Select(u => (u.Id, u.Name, u.Email)).ToList();
        var teachers = (await db.Users.Where(u => u.Role == "teacher" && u.Status == "active").OrderBy(u => u.LastName)
            .Select(u => new { u.Id, Name = (u.FirstName + " " + u.LastName).Trim(), u.Email }).ToListAsync()).Select(u => (u.Id, u.Name, u.Email)).ToList();
        return View(new PageModel(faculties, sizes, await db.Semesters.OrderByDescending(s => s.StartsOn).ToListAsync(), deans, teachers,
            IsAdmin ? await db.Users.CountAsync(u => u.Role == "student" && u.GroupId == null) : 0));
    }

    private IActionResult Back(string msg, bool error = false, string? anchor = null)
    {
        TempData[error ? "Error" : "Success"] = msg;
        return Redirect("/Structure" + (anchor != null ? "#" + anchor : ""));
    }

    private static string Clip(string? s, int n) => (s ?? "").Trim() is var t && t.Length > n ? t[..n] : (s ?? "").Trim();

    private Task<bool> ManagesFacultyAsync(int facultyId) =>
        IsAdmin ? db.Faculties.AnyAsync(f => f.Id == facultyId) : db.Faculties.AnyAsync(f => f.Id == facultyId && f.DeanId == MyId);

    // ------------------------------------------------------------------ faculties (admin)

    [HttpPost("Faculty"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> AddFaculty(string? name, string? code, int? deanId)
    {
        name = Clip(name, 200);
        if (name.Length == 0) return Back(L.T("Введите название факультета.", "Факультет атауын енгізіңіз.", "Enter the faculty name."), true);
        if (await db.Faculties.AnyAsync(f => f.Name == name)) return Back(L.T("Такой факультет уже есть.", "Мұндай факультет бар.", "This faculty already exists."), true);
        var f = new Faculty { Name = name, Code = Clip(code, 20).ToUpperInvariant(), DeanId = await ValidDeanAsync(deanId) };
        db.Faculties.Add(f);
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "faculty_created", name);
        return Back(L.T("Факультет создан.", "Факультет жасалды.", "Faculty created."), anchor: $"f{f.Id}");
    }

    private async Task<int?> ValidDeanAsync(int? id) =>
        id is int d && await db.Users.AnyAsync(u => u.Id == d && u.Role == "dean") ? d : null;

    [HttpPost("Faculty/{id:int}"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> EditFaculty(int id, string? name, string? code, int? deanId)
    {
        var f = await db.Faculties.FindAsync(id);
        if (f == null) return NotFound();
        name = Clip(name, 200);
        if (name.Length > 0 && name != f.Name)
        {
            if (await db.Faculties.AnyAsync(x => x.Name == name && x.Id != id)) return Back(L.T("Такой факультет уже есть.", "Мұндай факультет бар.", "This faculty already exists."), true);
            f.Name = name;
        }
        f.Code = Clip(code, 20).ToUpperInvariant();
        var oldDean = f.DeanId;
        f.DeanId = await ValidDeanAsync(deanId);
        await db.SaveChangesAsync();
        if (oldDean != f.DeanId) await audit.LogAsync("role", "dean_assigned", $"{f.Name}: {f.DeanId?.ToString() ?? "—"}");
        return Back(L.T("Факультет сохранён.", "Факультет сақталды.", "Faculty saved."), anchor: $"f{id}");
    }

    [HttpPost("Faculty/{id:int}/Delete"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> DeleteFaculty(int id)
    {
        var f = await db.Faculties.Include(x => x.Groups).FirstOrDefaultAsync(x => x.Id == id);
        if (f == null) return NotFound();
        var ids = f.Groups.Select(g => g.Id).ToList();
        if (await db.Users.AnyAsync(u => u.GroupId != null && ids.Contains(u.GroupId.Value)))
            return Back(L.T("В группах факультета есть студенты — сначала переведите их.", "Факультет топтарында студенттер бар — алдымен оларды ауыстырыңыз.", "The faculty's groups still have students — move them first."), true);
        await db.StudyGroups.Where(g => g.FacultyId == id).ExecuteDeleteAsync();
        db.Faculties.Remove(f);
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "faculty_deleted", f.Name);
        return Back(L.T("Факультет удалён.", "Факультет жойылды.", "Faculty deleted."));
    }

    // ------------------------------------------------------------------ departments

    [HttpPost("Faculty/{id:int}/Department"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDepartment(int id, string? name)
    {
        if (!await ManagesFacultyAsync(id)) return NotFound();
        name = Clip(name, 200);
        if (name.Length == 0) return Back(L.T("Введите название кафедры.", "Кафедра атауын енгізіңіз.", "Enter the department name."), true);
        if (await db.Departments.AnyAsync(d => d.FacultyId == id && d.Name == name)) return Back(L.T("Такая кафедра уже есть.", "Мұндай кафедра бар.", "This department already exists."), true);
        db.Departments.Add(new Department { FacultyId = id, Name = name });
        await db.SaveChangesAsync();
        return Back(L.T("Кафедра добавлена.", "Кафедра қосылды.", "Department added."), anchor: $"f{id}");
    }

    [HttpPost("Department/{id:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        var d = await db.Departments.FindAsync(id);
        if (d == null || !await ManagesFacultyAsync(d.FacultyId)) return NotFound();
        await db.StudyGroups.Where(g => g.DepartmentId == id).ExecuteUpdateAsync(s => s.SetProperty(g => g.DepartmentId, (int?)null));
        db.Departments.Remove(d);
        await db.SaveChangesAsync();
        return Back(L.T("Кафедра удалена, её группы остались на факультете.", "Кафедра жойылды, оның топтары факультетте қалды.", "Department deleted; its groups stay in the faculty."), anchor: $"f{d.FacultyId}");
    }

    // ------------------------------------------------------------------ groups

    [HttpPost("Faculty/{id:int}/Group"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddGroup(int id, string? name, int year, int? departmentId)
    {
        if (!await ManagesFacultyAsync(id)) return NotFound();
        name = Clip(name, 30);
        if (name.Length == 0) return Back(L.T("Введите название группы.", "Топ атауын енгізіңіз.", "Enter the group name."), true);
        if (await db.StudyGroups.AnyAsync(g => g.Name == name)) return Back(L.T("Группа с таким названием уже есть.", "Мұндай атаулы топ бар.", "A group with this name already exists."), true);
        var dep = departmentId is int d && await db.Departments.AnyAsync(x => x.Id == d && x.FacultyId == id) ? departmentId : null;
        db.StudyGroups.Add(new StudyGroup { FacultyId = id, Name = name, Year = year is >= 1990 and <= 2100 ? year : 0, DepartmentId = dep });
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "group_created", name);
        return Back(L.T("Группа создана.", "Топ жасалды.", "Group created."), anchor: $"f{id}");
    }

    [HttpPost("Group/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditGroup(int id, string? name, int year, int? departmentId, int? curatorId, string? leaderEmail)
    {
        var g = await db.StudyGroups.FindAsync(id);
        if (g == null || !await ManagesFacultyAsync(g.FacultyId)) return NotFound();
        name = Clip(name, 30);
        if (name.Length > 0 && name != g.Name)
        {
            if (await db.StudyGroups.AnyAsync(x => x.Name == name && x.Id != id)) return Back(L.T("Группа с таким названием уже есть.", "Мұндай атаулы топ бар.", "A group with this name already exists."), true);
            g.Name = name;
            await db.Users.Where(u => u.GroupId == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Group, name));
        }
        g.Year = year is >= 1990 and <= 2100 ? year : 0;
        g.DepartmentId = departmentId is int d && await db.Departments.AnyAsync(x => x.Id == d && x.FacultyId == g.FacultyId) ? departmentId : null;
        var oldCurator = g.CuratorId;
        g.CuratorId = curatorId is int c && await db.Users.AnyAsync(u => u.Id == c && u.Role == "teacher") ? curatorId : null;
        var leader = (leaderEmail ?? "").Trim().ToLowerInvariant();
        if (leader.Length == 0) g.LeaderId = null;
        else
        {
            var st = await db.Users.FirstOrDefaultAsync(u => u.Email == leader && u.Role == "student" && u.GroupId == id);
            if (st == null) return Back(L.T("Староста должен быть студентом этой группы.", "Топ басшысы осы топтың студенті болуы керек.", "The class leader must be a student of this group."), true, $"f{g.FacultyId}");
            g.LeaderId = st.Id;
        }
        await db.SaveChangesAsync();
        if (oldCurator != g.CuratorId) await audit.LogAsync("role", "curator_assigned", $"{g.Name}: {g.CuratorId?.ToString() ?? "—"}");
        return Back(L.T("Группа сохранена.", "Топ сақталды.", "Group saved."), anchor: $"f{g.FacultyId}");
    }

    [HttpPost("Group/{id:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGroup(int id)
    {
        var g = await db.StudyGroups.FindAsync(id);
        if (g == null || !await ManagesFacultyAsync(g.FacultyId)) return NotFound();
        if (await db.Users.AnyAsync(u => u.GroupId == id))
            return Back(L.T("В группе есть студенты — сначала переведите их.", "Топта студенттер бар — алдымен оларды ауыстырыңыз.", "The group still has students — move them first."), true, $"f{g.FacultyId}");
        db.StudyGroups.Remove(g);
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "group_deleted", g.Name);
        return Back(L.T("Группа удалена.", "Топ жойылды.", "Group deleted."), anchor: $"f{g.FacultyId}");
    }

    /// <summary>Students of one group, with a form to add students by email and to move them out.</summary>
    [HttpGet("Group/{id:int}")]
    public async Task<IActionResult> Group(int id)
    {
        var g = await db.StudyGroups.Include(x => x.Faculty).Include(x => x.Curator).Include(x => x.Leader).FirstOrDefaultAsync(x => x.Id == id);
        if (g == null || !await ManagesFacultyAsync(g.FacultyId)) return NotFound();
        ViewData["Students"] = await db.Users.Where(u => u.GroupId == id).OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToListAsync();
        ViewData["Targets"] = (await access.DeanFaculties(MyId).SelectMany(f => f.Groups).OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToListAsync())
            .Select(x => (x.Id, x.Name)).ToList();
        return View(g);
    }

    [HttpPost("Group/{id:int}/Students"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStudents(int id, string? emails)
    {
        var g = await db.StudyGroups.FindAsync(id);
        if (g == null || !await ManagesFacultyAsync(g.FacultyId)) return NotFound();
        var list = (emails ?? "").Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList();
        var students = await db.Users.Where(u => list.Contains(u.Email) && u.Role == "student").ToListAsync();
        // a dean may take students only from groups of their own faculties (or students without a group)
        var allowed = IsAdmin ? students : students.Where(s => s.GroupId == null).ToList();
        if (!IsAdmin)
        {
            var mine = await access.DeanFaculties(MyId).SelectMany(f => f.Groups).Select(x => x.Id).ToListAsync();
            allowed.AddRange(students.Where(s => s.GroupId is int sg && mine.Contains(sg)));
        }
        foreach (var s in allowed.Distinct()) { s.GroupId = id; s.Group = g.Name; }
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "group_students_added", $"{g.Name}: {allowed.Count}");
        var missing = list.Count - allowed.Count;
        TempData["Success"] = L.T($"Добавлено в группу: {allowed.Count}.", $"Топқа қосылды: {allowed.Count}.", $"Added to the group: {allowed.Count}.")
            + (missing > 0 ? " " + L.T($"Не найдено или нет доступа: {missing} (аккаунт студента должен существовать — используйте импорт).", $"Табылмады немесе рұқсат жоқ: {missing} (студент аккаунты болуы керек — импортты қолданыңыз).", $"Not found or no access: {missing} (the student account must exist — use the import).") : "");
        return Redirect($"/Structure/Group/{id}");
    }

    [HttpPost("Group/{id:int}/Move"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveStudents(int id, int[]? ids, int? target)
    {
        var g = await db.StudyGroups.FindAsync(id);
        if (g == null || !await ManagesFacultyAsync(g.FacultyId) || ids is not { Length: > 0 }) return NotFound();
        StudyGroup? to = null;
        if (target is int t)
        {
            to = await db.StudyGroups.FindAsync(t);
            if (to == null || !await ManagesFacultyAsync(to.FacultyId)) return NotFound();
        }
        int? toId = to?.Id;
        string? toName = to?.Name;
        var n = await db.Users.Where(u => u.GroupId == id && ids.Contains(u.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.GroupId, toId).SetProperty(u => u.Group, toName));
        if (to == null) await db.StudyGroups.Where(x => x.Id == id && x.LeaderId != null && ids.Contains(x.LeaderId.Value)).ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaderId, (int?)null));
        await audit.LogAsync("role", "group_students_moved", $"{g.Name} → {to?.Name ?? "—"}: {n}");
        TempData["Success"] = to == null ? L.T($"Убрано из группы: {n}.", $"Топтан алынды: {n}.", $"Removed from the group: {n}.")
            : L.T($"Переведено в {to.Name}: {n}.", $"{to.Name} тобына ауыстырылды: {n}.", $"Moved to {to.Name}: {n}.");
        return Redirect($"/Structure/Group/{id}");
    }

    // ------------------------------------------------------------------ semesters (admin)

    [HttpPost("Semester"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> AddSemester(string? name, DateTime startsOn, DateTime endsOn, bool current)
    {
        name = Clip(name, 100);
        if (name.Length == 0 || endsOn <= startsOn) return Back(L.T("Укажите название и даты (конец позже начала).", "Атауы мен күндерін көрсетіңіз (соңы басынан кейін).", "Enter a name and dates (the end after the start)."), true, "semesters");
        if (current) await db.Semesters.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsCurrent, false));
        db.Semesters.Add(new Semester { Name = name, StartsOn = startsOn.Date, EndsOn = endsOn.Date, IsCurrent = current || !await db.Semesters.AnyAsync() });
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "semester_created", name);
        return Back(L.T("Семестр добавлен.", "Семестр қосылды.", "Semester added."), anchor: "semesters");
    }

    [HttpPost("Semester/{id:int}/Current"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> MakeCurrent(int id)
    {
        if (!await db.Semesters.AnyAsync(s => s.Id == id)) return NotFound();
        await db.Semesters.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsCurrent, x => x.Id == id));
        return Back(L.T("Текущий семестр изменён; прошлые остаются в архиве.", "Ағымдағы семестр өзгертілді; өткендері мұрағатта қалады.", "Current semester changed; past ones stay in the archive."), anchor: "semesters");
    }

    [HttpPost("Semester/{id:int}/Delete"), ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> DeleteSemester(int id)
    {
        await db.Semesters.Where(s => s.Id == id && !s.IsCurrent).ExecuteDeleteAsync();
        return Back(L.T("Семестр удалён (текущий удалить нельзя).", "Семестр жойылды (ағымдағысын жоюға болмайды).", "Semester deleted (the current one can't be deleted)."), anchor: "semesters");
    }
}
