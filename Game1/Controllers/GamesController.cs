using System.Security.Claims;
using Game1.Helpers;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Game1.Controllers;

/// <summary>
/// Game zone: hub, playable games and their history. Game content is generated client-side and changes every
/// round; a round is started and finished on the server, which stores it and computes its XP (Services/GameService).
/// </summary>
[Authorize(Roles = "student,admin")]
public class GamesController(GameCatalog games, GameService service, StudyStore study, AiTutor ai, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        ViewData["Stats"] = await service.StatsAsync(MyId);
        ViewData["XpToday"] = await service.XpTodayAsync(MyId);
        ViewData["Leaders"] = await service.WeeklyLeadersAsync();
        ViewData["KodlToday"] = await service.TodayRoundAsync(MyId, "kodl", "daily");
        ViewData["MyId"] = MyId;
        return View(games.All());
    }

    /// <summary>
    /// Prototype: "Deck of knowledge" — a roguelite card game where SQL clauses are cards and a query that makes sense
    /// multiplies the score. Runs in the browser; the traps before bosses use real questions of the SQL course.
    /// </summary>
    [HttpGet("/Games/Deck")]
    public async Task<IActionResult> Deck([FromServices] Game1.Data.AppDbContext db, [FromServices] PartyRooms rooms, [FromServices] CourseLang courseLang)
    {
        var sql = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
            db.Courses.Where(c => c.Status == "published" && c.Title.Contains("SQL")).Select(c => (int?)c.Id));
        var questions = sql is int id ? await rooms.QuestionsAsync(id, courseLang.For(id)) : [];
        ViewData["Questions"] = questions.Where(q => q.Options.Length is >= 2 and <= 4 && q.Text.Length <= 220)
            .OrderBy(_ => Random.Shared.Next()).Take(12)
            .Select(q => new { q = q.Text, o = q.Options, a = q.Correct, e = q.Explanation }).ToList();
        return View();
    }

    [Route("/Games/Play/{id}")]
    public async Task<IActionResult> Play(string id)
    {
        var game = games.Find(id);
        if (game == null) return NotFound();
        ViewData["GameOfDay"] = games.GameOfDay().Id == id;
        ViewData["History"] = await service.HistoryAsync(MyId, id, 20);
        ViewData["Stat"] = (await service.StatsAsync(MyId)).GetValueOrDefault(id);
        ViewData["Suggest"] = GameService.Suggest(ViewData["History"] as List<Game1.Models.GameSession> ?? []);
        return View(game);
    }

    // ------------------------------------------------------------------ rounds (fetch from games.js)

    /// <summary>Opens a round; the server's clock measures it.</summary>
    [HttpPost("/Games/Start/{id}"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Start(string id, string? mode)
    {
        if (await service.StartAsync(MyId, id, mode) is not { } s) return NotFound(new { ok = false });
        if (Match3.ParseMode(s.Mode) is { } m3)   // match-3: the board is dealt by the server
        {
            var best = await service.Match3BestAsync(MyId);
            return Json(new { ok = true, sessionId = s.Id, level = m3.Level, seed = m3.Seed, unlocked = Match3.Unlocked(best), best, cup = WorldService.IsCupMode(s.Mode) });
        }
        return Json(new { ok = true, sessionId = s.Id });
    }

    /// <summary>Closes a round with what happened in it; replies with the XP the server granted.</summary>
    [HttpPost("/Games/Finish"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Finish([FromBody] GameService.FinishInput input)
    {
        var r = await service.FinishAsync(MyId, input);
        return r.Ok ? Json(r) : Conflict(r);
    }

    /// <summary>Records and stars kept in the browser before history moved to the server (once, no XP).</summary>
    [HttpPost("/Games/Import"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Import([FromBody] ImportInput input)
    {
        await service.ImportAsync(MyId, input.Best, input.Stars);
        return Json(new { ok = true });
    }
    public record ImportInput(Dictionary<string, int>? Best, Dictionary<string, int>? Stars);

    // ------------------------------------------------------------------ history

    /// <summary>All my rounds across games, with a chart and totals.</summary>
    public async Task<IActionResult> History(string? game)
    {
        ViewData["Game"] = game is { } g && games.Find(g) != null ? g : null;
        ViewData["Stats"] = await service.StatsAsync(MyId);
        ViewData["Catalog"] = games.All();
        return View(await service.HistoryAsync(MyId, ViewData["Game"] as string, 200));
    }

    /// <summary>Review of one finished round: every step with the right answer and the explanation.</summary>
    [Route("/Games/Round/{id:int}")]
    public async Task<IActionResult> Round(int id)
    {
        var s = await service.SessionAsync(id);
        if (s == null || (s.UserId != MyId && !User.IsInRole("admin"))) return NotFound();
        ViewData["Game"] = games.Find(s.GameId);
        return View(s);
    }

    // ------------------------------------------------------------------ after a round

    /// <summary>"Ask AI to explain" on a missed question of the result dialog: short, in the interface language.</summary>
    [HttpPost("/Games/Explain"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Explain(string? game, string? question, string? answer, string? right, string? note)
    {
        if (string.IsNullOrWhiteSpace(question)) return BadRequest();
        string Clip(string? s, int n) => (s ?? "").Length > n ? s![..n] : s ?? "";
        var lang = L.Current switch { "kk" => "казахском", "en" => "английском", _ => "русском" };
        var prompt = $"""
            Игра «{Clip(games.Find(game ?? "")?.Title, 60)}» на учебной платформе EDU AI.
            Вопрос: {Clip(question, 1200)}
            Ответ студента: {(string.IsNullOrWhiteSpace(answer) ? "нет ответа" : Clip(answer, 300))}
            Правильный ответ: {Clip(right, 300)}
            {(string.IsNullOrWhiteSpace(note) ? "" : "Пояснение игры: " + Clip(note, 600))}
            Объясни коротко (3–6 предложений), почему правильный ответ именно такой и в чём ошибка студента. Можно маленький пример кода.
            """;
        var system = $"Ты — Мысықай, фиолетовая кошечка и AI-наставница EDU AI. Отвечай на {lang} языке, просто и дружелюбно, о себе говори в женском роде.";
        var reply = await ai.AskAsync(system, [new(true, prompt)], maxTokens: 900);
        return reply.Text == null
            ? Json(new { ok = false, error = AiTutor.ErrorText(reply.Error, L) })
            : Json(new { ok = true, html = RichText.Render(reply.Text) });
    }

    /// <summary>A missed question becomes a card of the student's own deck (spaced repetition).</summary>
    [HttpPost("/Games/Card"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Card(string? game, string? question, string? right, string? note)
    {
        if (string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(right)) return BadRequest();
        string Clip(string s, int n) => s.Length > n ? s[..n] : s;
        var title = L.T("Мои карточки", "Менің карточкаларым", "My cards");
        await study.AddCardAsync(MyId, title, Clip(question.Trim(), 900), Clip(right.Trim() + (string.IsNullOrWhiteSpace(note) ? "" : "\n\n" + note.Trim()), 1500),
            games.Find(game ?? "")?.Topic ?? L.T("Игры", "Ойындар", "Games"));
        return Json(new { ok = true });
    }
}
