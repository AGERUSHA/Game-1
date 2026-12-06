using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Admin → Moderation: player reports from party rooms (chat, voice, nickname) and the sanctions in force.
/// A decision closes every open report about the same player; a mute also takes effect in the room they are in right now.
/// </summary>
[Authorize(Roles = "admin")]
public class ModerationController(AppDbContext db, PartyRooms rooms, Notifier notifier, AuditLog audit, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public record ReportRow(PlayerReport Report, string Reporter, string Target, string TargetEmail, int TargetReports, List<string> Chat);
    public record SanctionRow(PlayerSanction Sanction, string User, string By);
    public record PageModel(List<ReportRow> Open, List<ReportRow> Recent, List<SanctionRow> Active);

    [HttpGet("/Admin/Moderation")]
    public async Task<IActionResult> Index()
    {
        var open = await db.PlayerReports.Where(r => r.Status == "open").OrderBy(r => r.CreatedAt).Take(100).ToListAsync();
        var recent = await db.PlayerReports.Where(r => r.Status != "open").OrderByDescending(r => r.HandledAt).Take(30).ToListAsync();
        var now = DateTime.UtcNow;
        var sanctions = await db.PlayerSanctions.Where(s => s.Until > now).OrderBy(s => s.Until).ToListAsync();
        var ids = open.Concat(recent).SelectMany(r => new[] { r.ReporterId, r.TargetId }).Concat(sanctions.SelectMany(s => new[] { s.UserId, s.ById })).Distinct().ToList();
        var users = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (Name: (u.FirstName + " " + u.LastName).Trim(), u.Email));
        var targetIds = open.Select(r => r.TargetId).Distinct().ToList();
        var counts = await db.PlayerReports.Where(r => targetIds.Contains(r.TargetId)).GroupBy(r => r.TargetId).ToDictionaryAsync(g => g.Key, g => g.Count());

        // the last chat lines of the reported player in that room, if the room is still alive
        List<string> Chat(PlayerReport r)
        {
            if (rooms.Get(r.RoomCode) is not { } room) return [];
            lock (room.Gate) return room.Chat.Where(c => c.UserId == r.TargetId && c.Text.Length > 0).TakeLast(5).Select(c => c.Text).ToList();
        }
        ReportRow Row(PlayerReport r) => new(r, users.GetValueOrDefault(r.ReporterId).Name ?? "—", users.GetValueOrDefault(r.TargetId).Name ?? "—",
            users.GetValueOrDefault(r.TargetId).Email ?? "", counts.GetValueOrDefault(r.TargetId), r.Status == "open" ? Chat(r) : []);
        ViewData["Nav"] = "a-moderation";
        return View(new PageModel(open.Select(Row).ToList(), recent.Select(Row).ToList(),
            sanctions.Select(s => new SanctionRow(s, users.GetValueOrDefault(s.UserId).Name ?? "—", users.GetValueOrDefault(s.ById).Name ?? "—")).ToList()));
    }

    /// <summary>decision: dismiss | warn | mute | ban; days for mute / ban (1–30).</summary>
    [HttpPost("/Admin/Moderation/{id:int}/Resolve"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, string? decision, int days = 1, string? reason = null)
    {
        var r = await db.PlayerReports.FindAsync(id);
        if (r == null) return NotFound();
        if (decision is not ("dismiss" or "warn" or "mute" or "ban")) return BadRequest();
        days = Math.Clamp(days, 1, 30);
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(300, reason.Trim().Length)];
        var now = DateTime.UtcNow;
        var status = decision switch { "dismiss" => "dismissed", "warn" => "warned", "mute" => "muted", _ => "banned" };

        // one decision closes every open report about this player
        var same = await db.PlayerReports.Where(x => x.TargetId == r.TargetId && x.Status == "open").ToListAsync();
        foreach (var x in same) { x.Status = status; x.HandledById = MyId; x.HandledAt = now; }

        if (decision is "mute" or "ban")
        {
            db.PlayerSanctions.Add(new PlayerSanction { UserId = r.TargetId, Kind = decision, Until = now.AddDays(days), Reason = reason, ById = MyId });
            ApplyLive(r.TargetId, decision);
        }
        await db.SaveChangesAsync();
        if (decision != "dismiss")
            await notifier.NotifyAsync(r.TargetId, "moderation", new
            {
                title = L.T("Модерация командных игр", "Командалық ойындар модерациясы", "Team games moderation"),
                text = decision switch
                {
                    "warn" => L.T("Предупреждение за поведение в игре. Пожалуйста, уважайте других игроков.", "Ойындағы мінез-құлық үшін ескерту. Басқа ойыншыларды құрметтеңіз.", "A warning for your behaviour in a game. Please respect other players."),
                    "mute" => L.T($"Чат и голос в командных играх выключены на {days} дн.", $"Командалық ойындарда чат пен дауыс {days} күнге өшірілді.", $"Chat and voice in team games are off for {days} day(s)."),
                    _ => L.T($"Командные игры недоступны {days} дн.", $"Командалық ойындар {days} күн қолжетімсіз.", $"Team games are unavailable for {days} day(s)."),
                } + (reason != null ? " " + reason : ""),
            }, "/Party", $"mod:{r.Id}");
        await audit.LogAsync("security", "moderation_" + status, $"user #{r.TargetId} · report #{r.Id}" + (decision is "mute" or "ban" ? $" · {days}d" : ""));
        TempData["Success"] = L.T($"Решение принято, закрыто жалоб: {same.Count}.", $"Шешім қабылданды, жабылған шағымдар: {same.Count}.", $"Done — reports closed: {same.Count}.");
        return Redirect("/Admin/Moderation");
    }

    [HttpPost("/Admin/Moderation/Sanction/{id:int}/Lift"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Lift(int id)
    {
        var s = await db.PlayerSanctions.FindAsync(id);
        if (s == null) return NotFound();
        s.Until = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (s.Kind == "mute" && rooms.RoomOf(s.UserId) is { } code && rooms.Get(code) is { } room)
        {
            lock (room.Gate) if (room.Player(s.UserId) is { } p) { p.ChatMuted = false; p.VoiceMuted = false; room.Changed(); }
            await rooms.PushAsync(room);
        }
        await audit.LogAsync("security", "sanction_lifted", $"user #{s.UserId} · {s.Kind}");
        TempData["Success"] = L.T("Ограничение снято.", "Шектеу алынды.", "Restriction lifted.");
        return Redirect("/Admin/Moderation");
    }

    /// <summary>A sanction takes effect in the room the player is in right now.</summary>
    private void ApplyLive(int userId, string kind)
    {
        if (rooms.RoomOf(userId) is not { } code || rooms.Get(code) is not { } room) return;
        lock (room.Gate)
        {
            if (room.Player(userId) is not { } p) return;
            p.ChatMuted = true; p.VoiceMuted = true;
            if (kind == "ban" && room.Status == "lobby") room.Players.Remove(p);
            room.Changed();
        }
        _ = rooms.PushAsync(room);
    }
}
