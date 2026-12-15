using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Joining a course: by a 6-character code (typed or scanned from the projector QR), by a shared link,
/// or by a personal invitation letter. Someone without an account signs up first and lands in the course right after.
/// Students also see and answer their personal invitations here (/Invites).
/// </summary>
public class JoinController(AppDbContext db, InviteService invites, LangService L, AuditLog audit) : Controller
{
    private int? MyId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>"Enter the course code" form.</summary>
    [HttpGet("/join")]
    public IActionResult Code(string? code) => View("Code", code);

    [HttpPost("/join"), ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public IActionResult CodePost(string? code)
    {
        var c = InviteService.NormalizeCode(code);
        if (c.Length != 6)
        {
            TempData["Error"] = L.T("Код состоит из 6 букв и цифр.", "Код 6 әріп пен цифрдан тұрады.", "The code has 6 letters and digits.");
            return Redirect("/join");
        }
        return Redirect($"/join/{c}");
    }

    /// <summary>A shared link / code: shows the course and a "Join" button (joining is a POST, so a link preview can't enrol anyone).</summary>
    [HttpGet("/join/{code:length(6)}"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Link(string code)
    {
        var link = await invites.FindLinkAsync(code);
        if (link == null)
        {
            TempData["Error"] = L.T("Такого кода нет. Проверьте буквы и цифры.", "Мұндай код жоқ. Әріптер мен цифрларды тексеріңіз.", "There's no such code. Check the letters and digits.");
            return Redirect("/join");
        }
        ViewData["Problem"] = InviteService.LinkProblem(link) ?? (link.Course.Status != "published" ? "closed" : null);
        ViewData["Already"] = MyId is int uid && await db.Enrollments.AnyAsync(e => e.UserId == uid && e.CourseId == link.CourseId);
        ViewData["Pending"] = MyId is int u2 && await db.CourseInvites.AnyAsync(i => i.CourseId == link.CourseId && i.UserId == u2 && i.Status == CourseInvite.Pending);
        return View("Link", link);
    }

    [HttpPost("/join/{code:length(6)}"), Authorize, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> LinkPost(string code)
    {
        var link = await invites.FindLinkAsync(code);
        var user = await db.Users.FindAsync(MyId);
        if (link == null || user == null) return NotFound();
        var r = await invites.JoinByLinkAsync(user, link);
        if (r.Outcome == "joined") await audit.LogAsync("role", "course_joined", $"{link.Course.Title} · {link.Code}");
        switch (r.Outcome)
        {
            case "joined":
            case "already":
                TempData["Success"] = L.T("Вы записаны на курс.", "Сіз курсқа жазылдыңыз.", "You're enrolled in the course.");
                return Redirect($"/Student/CourseDetails/{r.CourseId}");
            case "pending":
                TempData["Success"] = L.T("Заявка отправлена преподавателю. Курс появится после одобрения.", "Өтінім оқытушыға жіберілді. Курс мақұлданғаннан кейін пайда болады.", "Request sent to the teacher. The course appears once approved.");
                return Redirect($"/join/{link.Code}");
            case "role":
                TempData["Error"] = L.T("Записаться на курс может только студент.", "Курсқа тек студент жазыла алады.", "Only students can join a course.");
                return Redirect($"/join/{link.Code}");
            default:
                return Redirect($"/join/{link.Code}");
        }
    }

    /// <summary>Personal invitation from a letter. The visit counts as "opened"; then sign in / sign up / accept.</summary>
    [HttpGet("/join/i/{token}"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Personal(string token)
    {
        var inv = await invites.FindByTokenAsync(token);
        if (inv == null) return NotFound();
        await invites.ExpireAsync(inv.CourseId);
        await db.Entry(inv).ReloadAsync();
        if (inv.Status == CourseInvite.Sent) await invites.MarkOpenedAsync(inv);
        ViewData["Me"] = MyId is int uid ? await db.Users.FindAsync(uid) : null;
        ViewData["HasAccount"] = await db.Users.AnyAsync(u => u.Email == inv.Email && u.EmailConfirmed);
        return View("Personal", inv);
    }

    [HttpPost("/join/i/{token}"), Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(string token, bool accept)
    {
        var inv = await invites.FindByTokenAsync(token);
        var user = await db.Users.FindAsync(MyId);
        if (inv == null || user == null) return NotFound();
        if (!await invites.RespondAsync(inv, user, accept))
        {
            TempData["Error"] = L.T("Это приглашение нельзя принять: оно для другого адреса, уже закрыто или истекло.", "Бұл шақыруды қабылдау мүмкін емес: ол басқа мекенжайға арналған, жабылған немесе мерзімі өткен.", "This invitation can't be used: it's for another address, already closed or expired.");
            return Redirect($"/join/i/{token}");
        }
        await audit.LogAsync("role", accept ? "invite_accepted" : "invite_declined", $"{inv.Course.Title} · {user.Email}");
        if (accept)
        {
            TempData["Success"] = L.T("Приглашение принято — курс открыт.", "Шақыру қабылданды — курс ашық.", "Invitation accepted — the course is open.");
            return Redirect($"/Student/CourseDetails/{inv.CourseId}");
        }
        TempData["Success"] = L.T("Приглашение отклонено.", "Шақырудан бас тартылды.", "Invitation declined.");
        return Redirect("/Invites");
    }

    /// <summary>A student's own invitations and join requests.</summary>
    [HttpGet("/Invites"), Authorize(Roles = "student,admin")]
    public async Task<IActionResult> Mine()
    {
        var me = await db.Users.FindAsync(MyId);
        if (me == null) return Challenge();
        var list = await db.CourseInvites.Include(i => i.Course).Include(i => i.Section)
            .Where(i => i.UserId == me.Id || i.Email == me.Email).OrderByDescending(i => i.CreatedAt).Take(100).ToListAsync();
        foreach (var i in list.Where(i => i.ExpiresAt < DateTime.UtcNow && i.Status is CourseInvite.Sent or CourseInvite.Opened or CourseInvite.Registered))
            i.Status = CourseInvite.Expired;
        await db.SaveChangesAsync();
        var inviters = await db.Users.Where(u => list.Select(i => i.InvitedById).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        ViewData["Inviters"] = inviters;
        return View("Mine", list);
    }
}
