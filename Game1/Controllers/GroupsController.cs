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
/// Curator (a teacher assigned to groups): progress, risk warnings and messages for the curated groups.
/// Class leader (a student assigned to one group): a summary of the group without grades and announcements to it.
/// </summary>
[Authorize]
public class GroupsController(AppDbContext db, AccessService access, CohortStats stats, Notifier notifier, LangService L, AuditLog audit) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/Curator"), Authorize(Roles = "teacher,admin")]
    public async Task<IActionResult> Curator(int? group)
    {
        var groups = await access.CuratedGroups(MyId).Include(g => g.Faculty).OrderBy(g => g.Name).ToListAsync();
        var ids = groups.Where(g => group == null || g.Id == group).Select(g => g.Id).ToList();
        var rows = await stats.StudentsAsync(db.Users.Where(u => u.GroupId != null && ids.Contains(u.GroupId.Value)));
        ViewData["Groups"] = groups;
        ViewData["Group"] = group;
        ViewData["Summary"] = CohortStats.Groups(groups, rows);
        return View(rows);
    }

    /// <summary>A curator writes to one student or to the whole group (bell notification).</summary>
    [HttpPost("/Curator/Message"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> CuratorMessage(int? studentId, int? groupId, string? text)
    {
        text = (text ?? "").Trim();
        if (text.Length is 0 or > 1000)
        {
            TempData["Error"] = L.T("Напишите сообщение (до 1000 символов).", "Хабарлама жазыңыз (1000 таңбаға дейін).", "Write a message (up to 1000 characters).");
            return Redirect("/Curator");
        }
        var curated = access.CuratedGroups(MyId).Select(g => g.Id);
        var targets = await db.Users.Where(u => u.Role == "student" && u.GroupId != null && curated.Contains(u.GroupId.Value)
            && (studentId != null ? u.Id == studentId : groupId != null && u.GroupId == groupId)).Select(u => u.Id).ToListAsync();
        if (targets.Count == 0) return NotFound();
        var from = await db.Users.Where(u => u.Id == MyId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstAsync();
        foreach (var t in targets) await notifier.NotifyAsync(t, "reminder", new { from, text }, "/Student/Dashboard");
        await audit.LogAsync("role", "curator_message", $"{targets.Count}");
        TempData["Success"] = L.T($"Сообщение отправлено: {targets.Count}.", $"Хабарлама жіберілді: {targets.Count}.", $"Message sent: {targets.Count}.");
        return Redirect("/Curator" + (groupId != null ? "?group=" + groupId : ""));
    }

    [HttpGet("/Leader"), Authorize(Roles = "student")]
    public async Task<IActionResult> Leader()
    {
        var g = await access.LedGroupAsync(MyId);
        if (g == null) return NotFound();
        var rows = await stats.StudentsAsync(db.Users.Where(u => u.GroupId == g.Id));
        ViewData["Group"] = g;
        ViewData["Curator"] = g.CuratorId is int c ? await db.Users.Where(u => u.Id == c).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync() : null;
        return View(rows);
    }

    /// <summary>The class leader posts an announcement to every student of the group (at most 5 a day).</summary>
    [HttpPost("/Leader/Announce"), Authorize(Roles = "student"), ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Announce(string? title, string? text)
    {
        var g = await access.LedGroupAsync(MyId);
        if (g == null) return NotFound();
        title = (title ?? "").Trim(); text = (text ?? "").Trim();
        if (title.Length is 0 or > 120 || text.Length > 1000)
        {
            TempData["Error"] = L.T("Нужен заголовок (до 120 символов) и текст до 1000.", "Тақырып (120 таңбаға дейін) және 1000-ға дейін мәтін керек.", "A title (up to 120 characters) and text up to 1000 are needed.");
            return Redirect("/Leader");
        }
        var today = DateTime.UtcNow.Date;
        if (await db.AuditEvents.CountAsync(e => e.ActorId == MyId && e.Action == "leader_announcement" && e.CreatedAt >= today) >= 5)
        {
            TempData["Error"] = L.T("Не больше 5 объявлений в день.", "Күніне 5 хабарландырудан артық емес.", "No more than 5 announcements a day.");
            return Redirect("/Leader");
        }
        var ids = await db.Users.Where(u => u.GroupId == g.Id && u.Id != MyId && u.Status == "active").Select(u => u.Id).ToListAsync();
        foreach (var id in ids) await notifier.NotifyAsync(id, "announcement", new { title = $"{g.Name}: {title}", text }, "/Student/Dashboard");
        await audit.LogAsync("role", "leader_announcement", $"{g.Name}: {title}");
        TempData["Success"] = L.T($"Объявление отправлено группе ({ids.Count}).", $"Хабарландыру топқа жіберілді ({ids.Count}).", $"Announcement sent to the group ({ids.Count}).");
        return Redirect("/Leader");
    }
}
