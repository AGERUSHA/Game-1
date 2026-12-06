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
/// Tournaments of 1-on-1 party matches on a course: a teacher creates one, students of the course register,
/// the teacher starts it (seeding by Glicko-2), each ready match gets its own private room, the bracket updates live.
/// Bracket logic lives in Services/TournamentService.
/// </summary>
[Authorize(Roles = "student,teacher,admin")]
public class TournamentsController(AppDbContext db, TournamentService tours, PartyRooms rooms, AccessService access,
    CourseLang courseLang, ContentText content, AuditLog audit, LangService L) : Controller
{
    /// <summary>Duel games only: both work with 2 players.</summary>
    public static readonly string[] DuelGames = ["buzz", "fake", "run", "memory"];

    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole("teacher") || User.IsInRole("admin");
    private string NavKey => IsStaff ? "t-tournaments" : "tournaments";

    private IQueryable<CourseEntity> PlayableCourses() =>
        (IsStaff ? access.TaughtCourses(MyId) : db.Courses.Where(c => db.Enrollments.Any(e => e.UserId == MyId && e.CourseId == c.Id)))
        .Where(c => c.Status == "published" && db.Questions.Any(q => q.Test.CourseId == c.Id && q.Topic != ""));

    /// <summary>Admins, the teacher who created the tournament and the owner of its course — not every section teacher.</summary>
    private async Task<bool> CanManageAsync(Tournament t) =>
        User.IsInRole("admin") || (User.IsInRole("teacher") && (t.CreatedById == MyId || await access.OwnedCourseAsync(t.CourseId) != null));

    public record IndexModel(List<Tournament> Items, Dictionary<int, string> Courses, Dictionary<int, string> Winners, HashSet<int> Mine,
        List<(int Id, string Title)> CreateCourses, List<(int Id, string Name)> Groups);

    [HttpGet("/Tournaments")]
    public async Task<IActionResult> Index()
    {
        var ids = await PlayableCourses().Select(c => c.Id).ToListAsync();
        if (IsStaff) ids = await access.TaughtCourses(MyId).Select(c => c.Id).ToListAsync();
        var items = await db.Tournaments.Include(t => t.Entries).Where(t => ids.Contains(t.CourseId))
            .OrderBy(t => t.Status == "running" ? 0 : t.Status == "registration" ? 1 : 2).ThenByDescending(t => t.StartsAt).Take(60).ToListAsync();
        var courseIds = items.Select(t => t.CourseId).Distinct().ToList();
        var courses = (await db.Courses.Where(c => courseIds.Contains(c.Id)).Select(c => new { c.Id, c.Title }).ToListAsync())
            .ToDictionary(c => c.Id, c => content.X(c.Title, courseLang.For(c.Id)));
        var winIds = items.Where(t => t.WinnerId != null).Select(t => t.WinnerId!.Value).Distinct().ToList();
        var winners = await db.Users.Where(u => winIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        var mine = items.Where(t => t.Entries.Any(e => e.UserId == MyId)).Select(t => t.Id).ToHashSet();

        List<(int, string)> createCourses = [];
        List<(int, string)> groups = [];
        if (IsStaff)
        {
            createCourses = (await PlayableCourses().OrderBy(c => c.Title).Select(c => new { c.Id, c.Title }).ToListAsync())
                .Select(c => (c.Id, content.X(c.Title, courseLang.For(c.Id)))).ToList();
            var taught = access.TaughtCourses(MyId).Select(c => c.Id);
            groups = (await db.StudyGroups.Where(g => db.Users.Any(u => u.GroupId == g.Id && db.Enrollments.Any(e => e.UserId == u.Id && taught.Contains(e.CourseId))))
                .OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync()).Select(g => (g.Id, g.Name)).ToList();
        }
        ViewData["Nav"] = NavKey;
        return View(new IndexModel(items, courses, winners, mine, createCourses, groups));
    }

    [HttpPost("/Tournaments/Create"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? title, string? game, int courseId, string? format, int? groupId, int maxPlayers = 16, int prizeXp = 100, DateTime? startsAt = null)
    {
        title = (title ?? "").Trim();
        if (title.Length is < 3 or > 120 || !DuelGames.Contains(game) || format is not ("single" or "round")
            || !await PlayableCourses().AnyAsync(c => c.Id == courseId))
        {
            TempData["Error"] = L.T("Заполните название (3–120 символов), игру, формат и курс.", "Атауын (3–120 таңба), ойынды, форматты және курсты толтырыңыз.", "Fill in the title (3–120 characters), game, format and course.");
            return Redirect("/Tournaments");
        }
        if (groupId != null && !await db.StudyGroups.AnyAsync(g => g.Id == groupId)) groupId = null;
        var t = new Tournament
        {
            Title = title, GameId = game!, CourseId = courseId, Format = format!, GroupId = groupId, CreatedById = MyId,
            MaxPlayers = Math.Clamp(maxPlayers, 2, format == "round" ? 12 : 64), PrizeXp = Math.Clamp(prizeXp, 0, 500),
            StartsAt = (startsAt ?? DateTime.Now.AddDays(1)).ToUniversalTime(),
        };
        db.Tournaments.Add(t);
        await db.SaveChangesAsync();
        await audit.LogAsync("course", "tournament_created", $"#{t.Id} {t.Title}");
        TempData["Success"] = L.T("Турнир создан — студенты курса уже могут записаться.", "Турнир құрылды — курс студенттері енді жазыла алады.", "Tournament created — course students can register now.");
        return Redirect($"/Tournaments/{t.Id}");
    }

    public record DetailsModel(Tournament T, string Course, string? Group, Dictionary<int, string> Names, bool CanManage, bool Joined, bool CanJoin, string? JoinBlock,
        Dictionary<int, int> Present);

    [HttpGet("/Tournaments/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var t = await db.Tournaments.Include(x => x.Entries).Include(x => x.Matches).FirstOrDefaultAsync(x => x.Id == id);
        if (t == null || !await CanSeeAsync(t)) return NotFound();

        // technical losses are settled whenever someone looks at the bracket
        if (t.Status == "running")
        {
            await tours.ForfeitsAsync(t, Present);
            await db.Entry(t).ReloadAsync();
            await db.Entry(t).Collection(x => x.Matches).LoadAsync();
            await db.Entry(t).Collection(x => x.Entries).LoadAsync();
        }

        var userIds = t.Entries.Select(e => e.UserId).Append(t.CreatedById).Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        var course = await db.Courses.Where(c => c.Id == t.CourseId).Select(c => c.Title).FirstAsync();
        var group = t.GroupId is int g ? await db.StudyGroups.Where(x => x.Id == g).Select(x => x.Name).FirstOrDefaultAsync() : null;
        var joined = t.Entries.Any(e => e.UserId == MyId);
        string? block = null;
        if (!joined && User.IsInRole("student"))
        {
            var me = await db.Users.FindAsync(MyId);
            if (t.Status != "registration") block = "closed";
            else if (t.GroupId != null && me!.GroupId != t.GroupId) block = "group";
            else if (t.Entries.Count >= t.MaxPlayers) block = "full";
        }
        var present = t.Matches.Where(m => m.RoomCode != null).ToDictionary(m => m.Id, m => Present(m.RoomCode).Count);
        ViewData["Nav"] = NavKey;
        return View(new DetailsModel(t, content.X(course, courseLang.For(t.CourseId)), group, names, await CanManageAsync(t), joined,
            User.IsInRole("student") && !joined && block == null, block, present));
    }

    private async Task<bool> CanSeeAsync(Tournament t) =>
        User.IsInRole("admin")
        || await access.TaughtCourses(MyId).AnyAsync(c => c.Id == t.CourseId)
        || await db.Enrollments.AnyAsync(e => e.UserId == MyId && e.CourseId == t.CourseId);

    /// <summary>Players connected to a room right now.</summary>
    private IReadOnlyCollection<int> Present(string? code)
    {
        if (rooms.Get(code) is not { } room) return [];
        lock (room.Gate) return room.Players.Where(p => p.Connected).Select(p => p.UserId).ToList();
    }

    [HttpPost("/Tournaments/{id:int}/Join"), Authorize(Roles = "student"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Join(int id)
    {
        var t = await db.Tournaments.FindAsync(id);
        var me = await db.Users.FindAsync(MyId);
        if (t == null || me == null) return NotFound();
        var (ok, error) = await tours.JoinAsync(t, me);
        if (ok) TempData["Success"] = L.T("Вы в турнире! Мы пришлём уведомление, когда матч будет готов.", "Сіз турнирдесіз! Матч дайын болғанда хабарлама жібереміз.", "You're in! We'll notify you when your match is ready.");
        else TempData["Error"] = JoinError(error);
        return Redirect($"/Tournaments/{id}");
    }

    [HttpPost("/Tournaments/{id:int}/Leave"), Authorize(Roles = "student"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(int id)
    {
        var t = await db.Tournaments.FindAsync(id);
        if (t == null) return NotFound();
        if (t.Status != "registration")
        {
            TempData["Error"] = L.T("Турнир уже начался — выйти нельзя.", "Турнир басталып кетті — шығуға болмайды.", "The tournament has started — you can't leave now.");
            return Redirect($"/Tournaments/{id}");
        }
        await db.TournamentEntries.Where(e => e.TournamentId == id && e.UserId == MyId).ExecuteDeleteAsync();
        await tours.PushAsync(id);
        TempData["Success"] = L.T("Вы вышли из турнира.", "Сіз турнирден шықтыңыз.", "You left the tournament.");
        return Redirect($"/Tournaments/{id}");
    }

    [HttpPost("/Tournaments/{id:int}/Start"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id)
    {
        var t = await db.Tournaments.FindAsync(id);
        if (t == null || !await CanManageAsync(t)) return NotFound();
        var (ok, error) = await tours.StartAsync(t);
        if (ok)
        {
            await audit.LogAsync("course", "tournament_started", $"#{t.Id} {t.Title}");
            TempData["Success"] = L.T("Турнир начался! Сетка построена по рейтингу.", "Турнир басталды! Тор рейтинг бойынша құрылды.", "The tournament is on! The bracket is seeded by rating.");
        }
        else TempData["Error"] = error == "few"
            ? L.T("Нужно минимум 2 участника.", "Кемінде 2 қатысушы керек.", "At least 2 players are needed.")
            : L.T("Турнир уже идёт.", "Турнир жүріп жатыр.", "The tournament is already running.");
        return Redirect($"/Tournaments/{id}");
    }

    [HttpPost("/Tournaments/{id:int}/Delete"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await db.Tournaments.FindAsync(id);
        if (t == null || !await CanManageAsync(t)) return NotFound();
        if (t.Status == "running")
        {
            TempData["Error"] = L.T("Идущий турнир нельзя удалить — дождитесь окончания.", "Жүріп жатқан турнирді жоюға болмайды — аяқталуын күтіңіз.", "A running tournament can't be deleted — wait for it to finish.");
            return Redirect($"/Tournaments/{id}");
        }
        db.Tournaments.Remove(t);
        await db.SaveChangesAsync();
        await audit.LogAsync("course", "tournament_deleted", $"#{t.Id} {t.Title}");
        TempData["Success"] = L.T("Турнир удалён.", "Турнир жойылды.", "Tournament deleted.");
        return Redirect("/Tournaments");
    }

    /// <summary>A player of a ready match opens (or reopens) its private room; the other player gets the same room.</summary>
    [HttpPost("/Tournaments/{id:int}/Play/{matchId:int}"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Play(int id, int matchId)
    {
        var m = await db.TournamentMatches.Include(x => x.Tournament).FirstOrDefaultAsync(x => x.Id == matchId && x.TournamentId == id);
        if (m == null || m.Tournament.Status != "running" || m.Status is not ("ready" or "live") || m.PlayerA == null || m.PlayerB == null)
        {
            TempData["Error"] = L.T("Этот матч сейчас не играется.", "Бұл матч қазір ойналмайды.", "This match isn't playable right now.");
            return Redirect($"/Tournaments/{id}");
        }
        var player = MyId == m.PlayerA || MyId == m.PlayerB;
        if (!player)
        {
            if (m.RoomCode != null && rooms.Get(m.RoomCode) != null && await CanSeeAsync(m.Tournament)) return Redirect($"/Party/Room/{m.RoomCode}?watch=true");
            return NotFound();
        }
        var room = rooms.Get(m.RoomCode);
        if (room == null || room.Status == "finished")
        {
            var lang = courseLang.For(m.Tournament.CourseId);
            var questions = await rooms.QuestionsAsync(m.Tournament.CourseId, lang);
            if (questions.Count < 3)
            {
                TempData["Error"] = L.T("В курсе слишком мало вопросов для игры.", "Курста ойынға сұрақтар тым аз.", "The course has too few questions for a game.");
                return Redirect($"/Tournaments/{id}");
            }
            var title = await db.Courses.Where(c => c.Id == m.Tournament.CourseId).Select(c => c.Title).FirstAsync();
            room = rooms.Create(m.Tournament.GameId, m.PlayerA.Value, m.Tournament.CourseId, content.X(title, lang), lang, questions, m.Id, [m.PlayerA.Value, m.PlayerB.Value]);
            m.RoomCode = room.Code;
            m.Status = "live";
            await db.SaveChangesAsync();
            await tours.PushAsync(id);
        }
        return Redirect($"/Party/Room/{room.Code}");
    }

    private string JoinError(string? e) => e switch
    {
        "closed" => L.T("Регистрация закрыта.", "Тіркеу жабық.", "Registration is closed."),
        "role" => L.T("Участвуют только студенты.", "Тек студенттер қатысады.", "Only students take part."),
        "course" => L.T("Турнир только для студентов этого курса.", "Турнир тек осы курс студенттеріне арналған.", "This tournament is for students of the course."),
        "group" => L.T("Турнир только для определённой группы.", "Турнир белгілі бір топқа ғана арналған.", "This tournament is for one group only."),
        "full" => L.T("Мест больше нет.", "Орын қалмады.", "No seats left."),
        _ => L.T("Не удалось записаться.", "Жазылу мүмкін болмады.", "Could not register."),
    };
}
