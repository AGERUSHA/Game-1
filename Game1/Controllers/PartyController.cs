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
/// "Altybakan" — the hub of real-time party games: create a room (game + course), join by code, the room screen,
/// match history with replays and the rating table. Tournaments live in TournamentsController.
/// </summary>
[Authorize(Roles = "student,teacher,admin")]
public class PartyController(AppDbContext db, PartyRooms rooms, Matchmaker matchmaker, AccessService access, CourseLang courseLang, ContentText content, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole("teacher") || User.IsInRole("admin");

    /// <summary>Courses I can play on: enrolled (student) or taught (teacher).</summary>
    private async Task<List<(int Id, string Title)>> MyCoursesAsync()
    {
        var q = IsStaff ? access.TaughtCourses(MyId) : db.Courses.Where(c => db.Enrollments.Any(e => e.UserId == MyId && e.CourseId == c.Id));
        var list = await q.Where(c => c.Status == "published" && db.Questions.Any(x => x.Test.CourseId == c.Id && x.Topic != ""))
            .OrderBy(c => c.Title).Select(c => new { c.Id, c.Title }).ToListAsync();
        return list.Select(c => (c.Id, content.X(c.Title, courseLang.For(c.Id)))).ToList();
    }

    public record LobbyModel(List<(int Id, string Title)> Courses, List<PartyRoom> Open, List<PlayerRating> Top, Dictionary<int, string> Names, PlayerRating? Mine, string? CurrentRoom);

    [HttpGet("/Party")]
    public async Task<IActionResult> Index()
    {
        var courses = await MyCoursesAsync();
        var ids = courses.Select(c => c.Id).ToHashSet();
        var open = rooms.All.Where(r => r.Status == "lobby" && r.TournamentMatchId == null && r.CourseId is int c && ids.Contains(c)).OrderByDescending(r => r.CreatedAt).Take(12).ToList();
        var top = await db.PlayerRatings.Where(r => r.Mode == "party" && r.Games > 0).OrderByDescending(r => r.Rating - 2 * r.Rd).Take(10).ToListAsync();
        var names = await db.Users.Where(u => top.Select(t => t.UserId).Contains(u.Id) || open.Select(o => o.HostId).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        var mine = await db.PlayerRatings.FirstOrDefaultAsync(r => r.UserId == MyId && r.Mode == "party");
        var cur = rooms.RoomOf(MyId) is { } code && rooms.Get(code) is { Status: not "finished" } ? code : null;
        return View(new LobbyModel(courses, open, top, names, mine, cur));
    }

    [HttpPost("/Party/Create"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Create(string? game, int courseId)
    {
        var info = PartyCatalog.Find(game);
        var courses = await MyCoursesAsync();
        if (info == null || !courses.Any(c => c.Id == courseId))
        {
            TempData["Error"] = L.T("Выберите игру и курс.", "Ойын мен курсты таңдаңыз.", "Pick a game and a course.");
            return Redirect("/Party");
        }
        var lang = courseLang.For(courseId);
        var questions = await rooms.QuestionsAsync(courseId, lang);
        if (questions.Count < 3)
        {
            TempData["Error"] = L.T("В курсе слишком мало вопросов для игры.", "Курста ойынға сұрақтар тым аз.", "The course has too few questions for a game.");
            return Redirect("/Party");
        }
        var room = rooms.Create(info.Id, MyId, courseId, courses.First(c => c.Id == courseId).Title, lang, questions);
        return Redirect($"/Party/Room/{room.Code}");
    }

    // ------------------------------------------------------------------ quick match (1-on-1 by rating)

    /// <summary>Joins the queue for a duel on a course; pairs at once if a close-rated opponent is waiting.</summary>
    [HttpPost("/Party/Quick"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Quick(string? game, int courseId)
    {
        var courses = await MyCoursesAsync();
        if (!Matchmaker.Games.Contains(game) || !courses.Any(c => c.Id == courseId)) return BadRequest(new { error = "pick" });
        var lang = courseLang.For(courseId);
        var questions = await rooms.QuestionsAsync(courseId, lang);
        if (questions.Count < 3) return BadRequest(new { error = "questions" });
        var rating = await db.PlayerRatings.Where(r => r.UserId == MyId && r.Mode == "party").Select(r => (double?)r.Rating).FirstOrDefaultAsync() ?? 1500;
        var title = courses.First(c => c.Id == courseId).Title;
        var me = new Matchmaker.Ticket(MyId, game!, courseId, rating, DateTime.UtcNow);
        // two students who blocked each other are never paired: the one who would match is simply left waiting
        var blocked = (await db.Friendships.Where(f => f.Status == "blocked" && (f.UserId == MyId || f.FriendId == MyId))
            .Select(f => f.UserId == MyId ? f.FriendId : f.UserId).ToListAsync()).ToHashSet();
        var status = matchmaker.Enqueue(me, (host, guest) =>
            rooms.Create(game!, host.UserId, courseId, title, lang, questions, allowed: [host.UserId, guest.UserId], autoStart: true).Code,
            DateTime.UtcNow, other => !blocked.Contains(other),
            group => rooms.Create(game!, group[0], courseId, title, lang, questions, allowed: [.. group], autoStart: true).Code,
            await CanMeetAsync());
        return Json(status);
    }

    /// <summary>Whether two players may share a team room: no block between them in either direction.</summary>
    private async Task<Func<int, int, bool>> CanMeetAsync()
    {
        var pairs = (await db.Friendships.AsNoTracking().Where(f => f.Status == "blocked").Select(f => new { f.UserId, f.FriendId }).ToListAsync())
            .Select(f => (Math.Min(f.UserId, f.FriendId), Math.Max(f.UserId, f.FriendId))).ToHashSet();
        return (a, b) => !pairs.Contains((Math.Min(a, b), Math.Max(a, b)));
    }

    [HttpGet("/Party/Quick/Status")]
    public IActionResult QuickStatus()
    {
        var s = matchmaker.Poll(MyId, DateTime.UtcNow);
        if (s.State == "matched") matchmaker.Arrived(MyId);
        return Json(s);
    }

    /// <summary>Nobody came: a duel against the ghost of another student's best recorded match (XP yes, rating no).</summary>
    [HttpPost("/Party/Quick/Ghost"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> QuickGhost(string? game, int courseId)
    {
        var courses = await MyCoursesAsync();
        if (!Matchmaker.Games.Contains(game) || !courses.Any(c => c.Id == courseId)) return BadRequest(new { error = "pick" });
        var lang = courseLang.For(courseId);
        var questions = await rooms.QuestionsAsync(courseId, lang);
        if (questions.Count < 3) return BadRequest(new { error = "questions" });
        var profile = await Ghost.FindAsync(db, game!, courseId, MyId);
        var title = courses.First(c => c.Id == courseId).Title;
        if (Matchmaker.SizeOf(game!) > 2)
        {
            // 3×3: everyone still waiting for this battle comes along, ghosts take the empty seats
            var canMeet = await CanMeetAsync();
            var code = matchmaker.TakeGroup(MyId, game!, courseId, DateTime.UtcNow, group =>
            {
                var r = rooms.Create(game!, MyId, courseId, title, lang, questions, allowed: [.. group], autoStart: true);
                lock (r.Gate)
                    for (var seat = group.Count; seat < Matchmaker.SizeOf(game!); seat++)
                        r.Players.Add(Ghost.Player(profile, lang, Ghost.UserId - (seat - group.Count)));
                return r.Code;
            }, canMeet);
            return Json(new { code, ghost = profile.SourceName });
        }
        matchmaker.Cancel(MyId);
        var room = rooms.Create(game!, MyId, courseId, title, lang, questions, allowed: [MyId], autoStart: true);
        lock (room.Gate) room.Players.Add(Ghost.Player(profile, lang));
        return Json(new { code = room.Code, ghost = profile.SourceName });
    }

    [HttpPost("/Party/Quick/Cancel"), ValidateAntiForgeryToken]
    public IActionResult QuickCancel() { matchmaker.Cancel(MyId); return Json(new { ok = true }); }

    [HttpPost("/Party/Join"), ValidateAntiForgeryToken]
    public IActionResult Join(string? code)
    {
        var c = InviteService.NormalizeCode(code);
        if (rooms.Get(c) == null)
        {
            TempData["Error"] = L.T("Комнаты с таким кодом нет или она закрылась.", "Мұндай кодты бөлме жоқ немесе жабылды.", "No room with this code, or it has closed.");
            return Redirect("/Party");
        }
        return Redirect($"/Party/Room/{c}");
    }

    [HttpGet("/Party/Room/{code}")]
    public async Task<IActionResult> Room(string code, bool watch = false)
    {
        var room = rooms.Get(code);
        // the same scope as GameHub: students and teachers of the room's course, admins
        var allowed = room != null && (User.IsInRole("admin")
            || (room.CourseId is int cid && (await db.Enrollments.AnyAsync(e => e.UserId == MyId && e.CourseId == cid)
                || await access.TaughtCourses(MyId).AnyAsync(c => c.Id == cid))));
        if (room == null || !allowed)
        {
            TempData["Error"] = L.T("Комната закрылась.", "Бөлме жабылды.", "The room has closed.");
            return Redirect("/Party");
        }
        ViewData["Watch"] = watch;
        ViewData["Info"] = PartyCatalog.Find(room.GameId);
        ViewData["Turn"] = TurnConfig();
        ViewData["Tournament"] = room.TournamentMatchId is int tm ? await db.TournamentMatches.Where(m => m.Id == tm).Select(m => (int?)m.TournamentId).FirstOrDefaultAsync() : null;
        return View(room);
    }

    /// <summary>ICE servers for WebRTC voice (STUN, and TURN from appsettings / user-secrets "Voice:Turn*").</summary>
    private object TurnConfig()
    {
        var cfg = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var list = new List<object> { new { urls = cfg["Voice:Stun"] is { Length: > 0 } s ? s : "stun:stun.l.google.com:19302" } };
        if (cfg["Voice:TurnUrl"] is { Length: > 0 } turn)
            list.Add(new { urls = turn, username = cfg["Voice:TurnUser"] ?? "", credential = cfg["Voice:TurnPassword"] ?? "" });
        return list;
    }

    /// <summary>My finished matches; staff also see matches on their courses.</summary>
    [HttpGet("/Party/History")]
    public async Task<IActionResult> History()
    {
        var mine = $"\"UserId\":{MyId},";
        var q = db.PartyMatches.Include(m => m.Course).AsQueryable();
        if (!User.IsInRole("admin"))
        {
            var taught = access.TaughtCourses(MyId).Select(c => (int?)c.Id);
            q = q.Where(m => m.Results.Contains(mine) || (IsStaff && taught.Contains(m.CourseId)));
        }
        return View(await q.OrderByDescending(m => m.Id).Take(50).ToListAsync());
    }

    [HttpGet("/Party/Match/{id:int}")]
    public async Task<IActionResult> Match(int id)
    {
        var m = await db.PartyMatches.Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return NotFound();
        var mine = m.Results.Contains($"\"UserId\":{MyId},");
        var staff = User.IsInRole("admin") || (m.CourseId is int c && await access.TaughtCourses(MyId).AnyAsync(x => x.Id == c));
        if (!mine && !staff) return NotFound();
        ViewData["Mistakes"] = await db.PartyMistakes.Where(x => x.MatchId == id).ToListAsync();
        return View(m);
    }
}
