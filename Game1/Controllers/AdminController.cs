using System.Security.Claims;
using Game1.Data;
using Game1.Helpers;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>Admin area on SQL Server: users, audit log, security policy, platform settings, AI guardrails and the permission matrix.</summary>
[Authorize(Roles = "admin")]
public class AdminController(IEduDataService data, AppDbContext db, IPasswordHasher<User> hasher, LangService L,
    EmailSender emailSender, AssignmentStore assignments, Notifier notifier, ILogger<AdminController> log, CourseStudio studio,
    GameService games, AuditLog audit, PasswordResetTokens resetTokens) : Controller
{
    private static readonly string[] AllowedRoles = ["student", "teacher", "dean", "admin"];

    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public IActionResult Index() => RedirectToAction(nameof(Dashboard));

    /// <summary>Game zone statistics: plays, scores, completion, hardest questions and rounds the anti-cheat rejected.</summary>
    public async Task<IActionResult> Games(int days = 30)
    {
        days = days is 7 or 30 or 90 or 365 ? days : 30;
        var since = DateTime.UtcNow.AddDays(-days);
        ViewData["Days"] = days;
        ViewData["Leaders"] = await games.WeeklyLeadersAsync(take: 10);
        return View(new GameStatsPanel(L.T("Все игры", "Барлық ойындар", "All games"),
            L.T($"Вся платформа за {days} дн.", $"Бүкіл платформа, {days} күн", $"Whole platform, last {days} days"),
            await games.GameRowsAsync(null, since), await games.HardestAsync(since), null, await games.FlaggedAsync(), true));
    }

    /// <summary>Overview: real counts with the change over the last 30 days, and the health checks of /health.</summary>
    public async Task<IActionResult> Dashboard([FromServices] Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckService health)
    {
        var monthAgo = DateTime.UtcNow.AddDays(-30);
        var today = DateTime.UtcNow.Date;
        ViewData["Counts"] = new AdminCounts(
            await db.Users.CountAsync(), await db.Users.CountAsync(u => u.CreatedAt >= monthAgo),
            await db.Users.CountAsync(u => u.Role == "teacher"), await db.Users.CountAsync(u => u.Role == "teacher" && u.CreatedAt >= monthAgo),
            await db.Courses.CountAsync(), await db.Courses.CountAsync(c => c.CreatedAt >= monthAgo),
            await db.Users.CountAsync(u => u.LastLoginAt >= today));
        ViewData["Health"] = await SystemHealth.RunAsync(health);
        return View(data);
    }
    public record AdminCounts(int Users, int UsersNew, int Teachers, int TeachersNew, int Courses, int CoursesNew, int ActiveToday);

    public IActionResult Users() => View(data.GetUsers());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model)
    {
        if (!AllowedRoles.Contains(model.Role)) model.Role = "student";
        if (!ModelState.IsValid)
            return Flash(L.T("Заполните все поля, пароль — минимум 8 символов.", "Барлық өрістерді толтырыңыз, құпиясөз — кемінде 8 таңба.", "Fill in all fields; password must be at least 8 characters."), error: true);

        var email = model.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Flash(L.T("Этот email уже зарегистрирован.", "Бұл email тіркелген.", "This email is already registered."), error: true);

        var user = new User { FirstName = model.FirstName.Trim(), LastName = model.LastName.Trim(), Email = email, Role = model.Role, EmailConfirmed = true };   // created by an admin → active, no approval
        user.PasswordHash = hasher.HashPassword(user, model.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "user_created", $"{user.Email} ({user.Role})");
        return Flash(L.T("Пользователь создан.", "Пайдаланушы жасалды.", "User created."));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(int id, string role)
    {
        if (id == MyId)
            return Flash(L.T("Нельзя изменить свою роль.", "Өз рөліңізді өзгертуге болмайды.", "You can't change your own role."), error: true);
        if (!AllowedRoles.Contains(role)) return BadRequest();

        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        var before = user.Role;
        user.Role = role;
        await db.SaveChangesAsync();
        if (before != role) await audit.LogAsync("role", "role_changed", $"{user.Email}: {before} → {role}");
        return Flash(L.T("Роль изменена.", "Рөл өзгертілді.", "Role updated."));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBlock(int id)
    {
        if (id == MyId)
            return Flash(L.T("Нельзя заблокировать себя.", "Өзіңізді бұғаттауға болмайды.", "You can't block yourself."), error: true);

        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.Status = user.Status == "blocked" ? "active" : "blocked";
        await db.SaveChangesAsync();
        await audit.LogAsync(user.Status == "blocked" ? "security" : "role", user.Status == "blocked" ? "user_blocked" : "user_unblocked", user.Email);
        return Flash(user.Status == "blocked"
            ? L.T("Пользователь заблокирован.", "Пайдаланушы бұғатталды.", "User blocked.")
            : L.T("Пользователь разблокирован.", "Пайдаланушы бұғаттан шығарылды.", "User unblocked."));
    }

    /// <summary>A self-registered teacher → active; the teacher is told by email.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        if (user.Status != "pending") return Flash(L.T("Пользователь не ждёт одобрения.", "Пайдаланушы мақұлдауды күтпейді.", "This user isn't waiting for approval."), error: true);
        user.Status = "active";
        await db.SaveChangesAsync();
        await audit.LogAsync("role", "teacher_approved", user.Email);
        await notifier.NotifyAsync(user.Id, "approved", new { }, "/Teacher/Courses", "approved");

        var login = Url.Action("Login", "Account", null, Request.Scheme)!;
        var hello = $"{L.T("Здравствуйте", "Сәлеметсіз бе", "Hello")}, {user.FirstName}!";
        var text = L.T("Администратор одобрил ваш аккаунт преподавателя EDU AI. Теперь можно войти:", "Әкімші EDU AI оқытушы аккаунтыңызды мақұлдады. Енді кіре аласыз:", "An administrator approved your EDU AI teacher account. You can sign in now:");
        static string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        try
        {
            await emailSender.SendAsync(user.Email, L.T("Аккаунт преподавателя одобрен", "Оқытушы аккаунты мақұлданды", "Teacher account approved"),
                $@"<div style=""font-family:Arial,sans-serif;font-size:15px;color:#1f2937""><p>{E(hello)}</p><p>{E(text)}</p><p><a href=""{E(login)}"">{E(login)}</a></p></div>",
                $"{hello}\n\n{text}\n{login}\n\n— EDU AI");
        }
        catch (Exception ex) { log.LogError(ex, "Approval email to {Email} failed", user.Email); }

        return Flash(L.T($"{user.Email} одобрен — кабинет преподавателя открыт.", $"{user.Email} мақұлданды — оқытушы кабинеті ашылды.", $"{user.Email} approved — the teacher account is open."));
    }

    /// <summary>The user can't get the code (typo in the mail server, spam filter…) — the admin vouches for the address.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmEmail(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.EmailConfirmed = true;
        await db.SaveChangesAsync();
        await db.EmailCodes.Where(c => c.UserId == id && c.Purpose == EmailCode.Confirm).ExecuteDeleteAsync();
        await audit.LogAsync("role", "email_confirmed", user.Email);
        return Flash(L.T($"Email {user.Email} подтверждён — пользователь может войти.", $"{user.Email} расталды — пайдаланушы кіре алады.", $"{user.Email} confirmed — the user can sign in now."));
    }

    /// <summary>Lost phone and recovery codes: after checking who the person is, the admin turns two-factor off;
    /// the user signs in with the password and may set it up again. Other sessions are signed out.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetTwoFactor(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.TotpEnabled = false; user.TotpSecret = null; user.TotpRecovery = null; user.TotpLastStep = 0;
        user.SessionVersion++;
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "2fa-reset-by-admin", null, user.Email, MyId, alert: true);
        return Flash(L.T($"Двухфакторный вход для {user.Email} сброшен.", $"{user.Email} үшін екі факторлы кіру тасталды.", $"Two-factor sign-in for {user.Email} was reset."));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(int id)
    {
        if (id == MyId)
            return Flash(L.T("Нельзя удалить себя.", "Өзіңізді жоюға болмайды.", "You can't delete yourself."), error: true);

        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        await assignments.DeleteUserFilesAsync(user.Id);
        await AccessService.ReleaseUserAsync(db, user.Id);
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "user_deleted", user.Email);
        return Flash(L.T("Пользователь удалён.", "Пайдаланушы жойылды.", "User deleted."));
    }

    public IActionResult Roles() => View(RoleHistory());

    public IActionResult Import() => View();

    public record ImportRow(string? First, string? Last, string? Email, string? Role, string? Group, string? Faculty = null, string? Department = null, int? Year = null);

    /// <summary>
    /// Bulk import (also a whole faculty from one file): creates accounts and emails each a link to set a password;
    /// faculty / department / group columns create the university structure on the way and put students into their groups.
    /// Existing addresses are not duplicated: a student already registered is only moved into the group from the file ("updated").
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportUsers([FromBody] List<ImportRow>? rows)
    {
        if (rows is not { Count: > 0 and <= 5000 }) return BadRequest();
        var emailCheck = new System.ComponentModel.DataAnnotations.EmailAddressAttribute();
        var wanted = rows.Select(r => r.Email?.Trim().ToLowerInvariant() ?? "").ToList();
        var existing = await db.Users.Where(u => wanted.Contains(u.Email)).ToDictionaryAsync(u => u.Email);
        var created = new List<User>();
        var updated = 0;
        var skipped = new List<object>();
        var seen = new HashSet<string>();

        // structure cache: names are unique, so look them up once
        var faculties = await db.Faculties.ToDictionaryAsync(f => f.Name.ToLower());
        var departments = await db.Departments.ToListAsync();
        var groups = await db.StudyGroups.ToDictionaryAsync(g => g.Name.ToLower());
        int facultiesNew = 0, groupsNew = 0, departmentsNew = 0;
        static string Cut(string? v, int n) => (v ?? "").Trim() is var t && t.Length > n ? t[..n] : (v ?? "").Trim();

        async Task<StudyGroup?> GroupFor(ImportRow r)
        {
            var name = Cut(r.Group, 30);
            if (name.Length == 0) return null;
            if (groups.TryGetValue(name.ToLower(), out var g)) return g;
            var fname = Cut(r.Faculty, 200);
            if (fname.Length == 0) fname = "Общий факультет";
            if (!faculties.TryGetValue(fname.ToLower(), out var f))
            {
                f = new Faculty { Name = fname, Code = fname == "Общий факультет" ? "GEN" : "" };
                db.Faculties.Add(f);
                await db.SaveChangesAsync();
                faculties[fname.ToLower()] = f;
                facultiesNew++;
            }
            Department? dep = null;
            var dname = Cut(r.Department, 200);
            if (dname.Length > 0)
            {
                dep = departments.FirstOrDefault(d => d.FacultyId == f.Id && string.Equals(d.Name, dname, StringComparison.OrdinalIgnoreCase));
                if (dep == null)
                {
                    dep = new Department { FacultyId = f.Id, Name = dname };
                    db.Departments.Add(dep);
                    await db.SaveChangesAsync();
                    departments.Add(dep);
                    departmentsNew++;
                }
            }
            g = new StudyGroup { FacultyId = f.Id, DepartmentId = dep?.Id, Name = name, Year = r.Year is >= 1990 and <= 2100 ? r.Year.Value : 0 };
            db.StudyGroups.Add(g);
            await db.SaveChangesAsync();
            groups[name.ToLower()] = g;
            groupsNew++;
            return g;
        }

        var line = 1;
        foreach (var r in rows)
        {
            line++;
            var email = r.Email?.Trim().ToLowerInvariant() ?? "";
            var first = (r.First ?? "").Trim();
            string? why = first.Length == 0 && !existing.ContainsKey(email) ? L.T("нет имени", "аты жоқ", "no name")
                : email.Length > 256 || !emailCheck.IsValid(email) || !email.Contains('.') ? L.T("неверный email", "email қате", "invalid email")
                : !seen.Add(email) ? L.T("повтор в файле", "файлда қайталанады", "duplicate in file")
                : null;
            if (why != null) { skipped.Add(new { line, email, reason = why }); continue; }

            var role = AllowedRoles.Contains(r.Role?.Trim().ToLowerInvariant()) ? r.Role!.Trim().ToLowerInvariant() : "student";
            var group = role == "student" ? await GroupFor(r) : null;
            if (existing.TryGetValue(email, out var known))
            {
                if (known.Role == "student" && group != null && known.GroupId != group.Id)
                {
                    known.GroupId = group.Id;
                    known.Group = group.Name;
                    updated++;
                }
                else skipped.Add(new { line, email, reason = L.T("уже зарегистрирован, менять нечего", "тіркелген, өзгертетін ештеңе жоқ", "already registered, nothing to change") });
                continue;
            }
            var user = new User
            {
                FirstName = Cut(first, 100), LastName = Cut(r.Last, 100),
                Email = email, Role = role, Status = "active", EmailConfirmed = false, PasswordHash = "",
                GroupId = group?.Id, Group = group?.Name,
            };
            db.Users.Add(user);
            created.Add(user);
        }
        await db.SaveChangesAsync();

        var emailed = 0;
        foreach (var u in created)
        {
            try { await SendInviteAsync(u); emailed++; }
            catch (Exception ex) { log.LogError(ex, "Invitation email to {Email} failed", u.Email); }
        }
        if (created.Count > 0 || updated > 0 || groupsNew > 0)
            await audit.LogAsync("role", "users_imported", L.T($"{created.Count} создано, {updated} обновлено, {skipped.Count} пропущено, групп +{groupsNew}", $"{created.Count} жасалды, {updated} жаңартылды, {skipped.Count} өткізілді, топ +{groupsNew}", $"{created.Count} created, {updated} updated, {skipped.Count} skipped, groups +{groupsNew}"));
        return Json(new { created = created.Count, updated, emailed, mailOn = emailSender.IsConfigured, skipped, facultiesNew, departmentsNew, groupsNew });
    }

    /// <summary>An Excel file (.xlsx) for the import: the first sheet comes back as CSV text, parsed and checked in the browser like a CSV.</summary>
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(10_000_000)]
    public IActionResult ImportXlsx(IFormFile? file)
    {
        if (file == null || file.Length == 0) return BadRequest();
        try
        {
            using var stream = file.OpenReadStream();
            return Content(XlsxReader.FirstSheetAsCsv(stream), "text/plain; charset=utf-8");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "XLSX import could not be read");
            return BadRequest();
        }
    }

    private async Task SendInviteAsync(User user)
    {
        var link = Url.Action("ResetPassword", "Account", new { token = resetTokens.Create(user, TimeSpan.FromDays(7)) }, Request.Scheme)!;
        var name = PlatformSettings.Current.PlatformName;
        static string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        var hello = $"{L.T("Здравствуйте", "Сәлеметсіз бе", "Hello")}, {user.FirstName}!";
        var text = L.T($"Для вас создан аккаунт на учебной платформе {name}. Задайте пароль по ссылке (действует 7 дней) или войдите через Google / Microsoft с этим адресом:",
            $"Сізге {name} оқу платформасында аккаунт жасалды. Сілтеме арқылы құпиясөз орнатыңыз (7 күн жарамды) немесе осы мекенжаймен Google / Microsoft арқылы кіріңіз:",
            $"An account was created for you on {name}. Set your password with this link (valid for 7 days) or sign in with Google / Microsoft using this address:");
        await emailSender.SendAsync(user.Email, L.T($"Приглашение в {name}", $"{name} платформасына шақыру", $"Invitation to {name}"),
            $@"<div style=""font-family:Arial,sans-serif;font-size:15px;color:#1f2937""><p>{E(hello)}</p><p>{E(text)}</p><p><a href=""{E(link)}"">{E(link)}</a></p></div>",
            $"{hello}\n\n{text}\n{link}\n\n— {name}");
    }

    public IActionResult Center() => View(data);

    /// <summary>Every course of the platform: drafts, review queue, published and archived.</summary>
    public async Task<IActionResult> Courses() => View(await studio.CardsAsync(db.Courses));

    public IActionResult Settings() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DemoCreate()
    {
        var n = await DemoSeed.CreateAsync(db);
        await audit.LogAsync("security", "demo_created", n.ToString());
        return Flash(L.T($"Создано демо-студентов: {n}.", $"Құрылған демо-студенттер: {n}.", $"Demo students created: {n}."), to: nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DemoDelete()
    {
        var n = await DemoSeed.DeleteAsync(db);
        await audit.LogAsync("security", "demo_deleted", n.ToString());
        return Flash(L.T($"Удалено демо-студентов: {n}.", $"Жойылған демо-студенттер: {n}.", $"Demo students deleted: {n}."), to: nameof(Settings));
    }

    // ------------------------------------------------------------------ audit log & security policy

    public async Task<IActionResult> Audit()
    {
        var now = DateTime.UtcNow;
        var day = now.AddDays(-1);
        var month = now.AddDays(-30);
        var week = now.AddDays(-7);
        var events = await db.AuditEvents.OrderByDescending(e => e.Id).Take(300).ToListAsync();
        var recent = await db.Users.Where(u => u.LastLoginAt != null).OrderByDescending(u => u.LastLoginAt).Take(6).ToListAsync();
        return View(new AuditPage(events,
            await db.AuditEvents.CountAsync(e => e.CreatedAt > day),
            await db.AuditEvents.CountAsync(e => e.CreatedAt > day && e.Action == "login_failed"),
            await db.AuditEvents.CountAsync(e => e.CreatedAt > month && e.Alert),
            await db.Users.CountAsync(u => u.LastLoginAt > week),
            recent));
    }

    /// <summary>The audit log as a CSV file (opens in Excel: UTF-8 with BOM, ";" separator).</summary>
    public async Task<IActionResult> AuditCsv(int days = 30)
    {
        days = Math.Clamp(days, 1, 365);
        var since = DateTime.UtcNow.AddDays(-days);
        var rows = await db.AuditEvents.Where(e => e.CreatedAt > since).OrderByDescending(e => e.Id).ToListAsync();
        await audit.LogAsync("export", "audit_exported", days.ToString());

        // Typed emails from failed sign-ins land here: a leading = + - @ would run as an Excel formula, so prefix it with '.
        static string Cell(string? v)
        {
            v ??= "";
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(";", new[] { L.T("Время", "Уақыт", "Time"), L.T("Тип", "Түрі", "Kind"), L.T("Событие", "Оқиға", "Event"),
            L.T("Пользователь", "Пайдаланушы", "User"), "IP", L.T("Внимание", "Назар", "Alert") }.Select(Cell)));
        foreach (var e in rows)
            sb.AppendLine(string.Join(";", new[] { e.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), e.Kind, AuditText.Describe(e, L).Text,
                e.ActorEmail, e.Ip, e.Alert ? "1" : "" }.Select(Cell)));
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"audit-{DateTime.Now:yyyy-MM-dd}.csv");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePolicy(bool lockoutEnabled, int lockoutAttempts, int lockoutMinutes)
    {
        var c = PlatformSettings.Copy();
        c.LockoutEnabled = lockoutEnabled;
        c.LockoutAttempts = Math.Clamp(lockoutAttempts, 3, 20);
        c.LockoutMinutes = Math.Clamp(lockoutMinutes, 1, 120);
        await PlatformSettings.SaveAsync(db, c);
        await audit.LogAsync("security", "policy_saved", c.LockoutEnabled
            ? L.T($"блокировка после {c.LockoutAttempts} попыток на {c.LockoutMinutes} мин", $"{c.LockoutAttempts} әрекеттен кейін {c.LockoutMinutes} мин бұғаттау", $"lock after {c.LockoutAttempts} attempts for {c.LockoutMinutes} min")
            : L.T("блокировка выключена", "бұғаттау өшірулі", "lockout off"));
        return Flash(L.T("Политика безопасности сохранена.", "Қауіпсіздік саясаты сақталды.", "Security policy saved."), to: nameof(Audit));
    }

    /// <summary>Signs the user out everywhere: the cookie's session version no longer matches (see Program.cs).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EndSessions(int id)
    {
        if (id == MyId)
            return Flash(L.T("Свою сессию завершите кнопкой «Выйти».", "Өз сессияңызды «Шығу» батырмасымен аяқтаңыз.", "End your own session with “Sign out”."), error: true, to: nameof(Audit));
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.SessionVersion++;
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "sessions_ended", user.Email);
        return Flash(L.T($"{user.Email}: все сессии завершены, нужно войти заново.", $"{user.Email}: барлық сессиялар аяқталды, қайта кіру керек.", $"{user.Email}: all sessions ended, they must sign in again."), to: nameof(Audit));
    }

    // ------------------------------------------------------------------ settings & AI guardrails

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSettings(string? platformName, string? defaultLanguage, bool openRegistration, bool teacherApproval,
        int lessonXp, int testPassBonus, bool showLeague, string? deanEmail)
    {
        var c = PlatformSettings.Copy();
        var name = platformName?.Trim() ?? "";
        c.PlatformName = name.Length == 0 ? "EDU AI" : name[..Math.Min(name.Length, 60)];
        c.DefaultLanguage = defaultLanguage is "kk" or "en" ? defaultLanguage : "ru";
        c.OpenRegistration = openRegistration;
        c.TeacherApproval = teacherApproval;
        c.LessonXp = Math.Clamp(lessonXp, 0, 500);
        c.TestPassBonus = Math.Clamp(testPassBonus, 0, 500);
        c.ShowLeague = showLeague;
        var dean = deanEmail?.Trim().ToLowerInvariant() ?? "";
        c.DeanEmail = dean.Length <= 256 && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(dean) ? dean : "";
        await PlatformSettings.SaveAsync(db, c);
        await audit.LogAsync("security", "settings_saved");
        return Flash(L.T("Настройки сохранены и уже действуют.", "Баптаулар сақталды және күшіне енді.", "Settings saved and already in effect."), to: nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAiRules(bool noReadySolutions, bool injectionGuard, bool examLockdown)
    {
        var c = PlatformSettings.Copy();
        c.AiNoReadySolutions = noReadySolutions;
        c.AiInjectionGuard = injectionGuard;
        c.AiExamLockdown = examLockdown;
        await PlatformSettings.SaveAsync(db, c);
        string On(bool b) => b ? L.T("вкл", "қосулы", "on") : L.T("выкл", "өшірулі", "off");
        await audit.LogAsync("security", "ai_rules_saved",
            $"{L.T("без готовых решений", "дайын шешімсіз", "no ready answers")} {On(noReadySolutions)}, prompt-injection {On(injectionGuard)}, {L.T("режим экзамена", "емтихан режимі", "exam lockdown")} {On(examLockdown)}");
        return Flash(L.T("Правила AI сохранены — тьютор уже работает по ним.", "AI ережелері сақталды — тьютор енді солар бойынша жұмыс істейді.", "AI guardrails saved — the tutor follows them now."), to: nameof(Center));
    }

    // ------------------------------------------------------------------ roles & permission matrix

    /// <summary>Changed cells from the matrix: {"perm|role": "y" | "l" | "n"}.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRbac(string? cells)
    {
        Dictionary<string, string>? changed = null;
        try { changed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(cells ?? "{}"); }
        catch (System.Text.Json.JsonException) { }
        if (changed == null) return BadRequest();

        var c = PlatformSettings.Copy();
        var n = 0;
        foreach (var (key, value) in changed)
        {
            var parts = key.Split('|');
            if (parts.Length != 2 || !Rbac.IsPerm(parts[0]) || !Rbac.IsRole(c, parts[1]) || value is not ("y" or "n" or "l")) continue;
            c.Permissions[key] = value;
            n++;
        }
        if (n == 0) return Flash(L.T("Изменений нет.", "Өзгеріс жоқ.", "Nothing changed."), to: nameof(Roles));
        await PlatformSettings.SaveAsync(db, c);
        await audit.LogAsync("role", "rbac_saved", n.ToString());
        return Flash(L.T("Права сохранены и записаны в журнал.", "Құқықтар сақталып, журналға жазылды.", "Permissions saved and logged."), to: nameof(Roles));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRole(string? name, string? basedOn, string? scope)
    {
        name = name?.Trim() ?? "";
        var c = PlatformSettings.Copy();
        if (name.Length is 0 or > 40)
            return Flash(L.T("Введите название роли (до 40 символов).", "Рөл атауын енгізіңіз (40 таңбаға дейін).", "Enter a role name (up to 40 characters)."), error: true, to: nameof(Roles));
        if (Rbac.Roles(c).Any(r => r.Name.Contains(name, StringComparer.OrdinalIgnoreCase)))
            return Flash(L.T("Такая роль уже есть.", "Мұндай рөл бар.", "This role already exists."), error: true, to: nameof(Roles));
        if (c.CustomRoles.Count >= 10)
            return Flash(L.T("Не больше 10 своих ролей.", "Өз рөлдеріңіз 10-нан аспауы керек.", "At most 10 custom roles."), error: true, to: nameof(Roles));

        var baseRole = basedOn != null && Rbac.Roles(c).Any(r => r.Key == basedOn) ? basedOn : "student";
        var key = "c" + Guid.NewGuid().ToString("N")[..8];
        // Start as a copy of the base role's current column; the admin then adjusts it in the matrix.
        foreach (var p in Rbac.Perms) c.Permissions[$"{p.Key}|{key}"] = Rbac.Cell(c, p, baseRole);
        c.CustomRoles.Add(new CustomRole(key, name, baseRole, scope is "course" or "cohort" or "department" ? scope : "platform"));
        await PlatformSettings.SaveAsync(db, c);
        await audit.LogAsync("role", "role_created", name);
        return Flash(L.T($"Роль «{name}» создана — настройте права в матрице.", $"«{name}» рөлі жасалды — құқықтарды матрицада баптаңыз.", $"Role “{name}” created — set its rights in the matrix."), to: nameof(Roles));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRole(string key)
    {
        var c = PlatformSettings.Copy();
        var role = c.CustomRoles.FirstOrDefault(r => r.Key == key);
        if (role == null) return NotFound();
        c.CustomRoles.Remove(role);
        foreach (var k in c.Permissions.Keys.Where(k => k.EndsWith("|" + key)).ToList()) c.Permissions.Remove(k);
        await PlatformSettings.SaveAsync(db, c);
        await audit.LogAsync("role", "role_deleted", role.Name);
        return Flash(L.T($"Роль «{role.Name}» удалена.", $"«{role.Name}» рөлі жойылды.", $"Role “{role.Name}” deleted."), to: nameof(Roles));
    }

    /// <summary>Last changes to roles and rights, for the "History" window on the Roles page.</summary>
    private List<AuditEvent> RoleHistory() =>
        db.AuditEvents.Where(e => e.Action == "rbac_saved" || e.Action == "role_created" || e.Action == "role_deleted" || e.Action == "role_changed")
            .OrderByDescending(e => e.Id).Take(15).ToList();

    private IActionResult Flash(string message, bool error = false, string to = nameof(Users))
    {
        TempData[error ? "Error" : "Success"] = message;
        return RedirectToAction(to);
    }
}
