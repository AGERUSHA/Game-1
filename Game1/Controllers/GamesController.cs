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
public class GamesController(GameCatalog games, GameService service, StudyStore study, AiTutor ai, LangService L,
    Game1.Data.AppDbContext db, Notifier notifier) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        ViewData["Stats"] = await service.StatsAsync(MyId);
        ViewData["XpToday"] = await service.XpTodayAsync(MyId);
        ViewData["Leaders"] = await service.WeeklyLeadersAsync();
        ViewData["KodlToday"] = await service.TodayRoundAsync(MyId, "kodl", "daily");
        ViewData["MyId"] = MyId;
        await NotifyReleasedAsync();
        ViewData["Waiting"] = db.GameWaitlist.Where(w => w.UserId == MyId && w.NotifiedAt == null).Select(w => w.GameId).ToHashSet();
        return View(games.All());
    }

    /// <summary>"Let me know when it's out" on a coming-soon game — pressed again, it cancels.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Notify(string id)
    {
        if (games.Find(id) is not { Playable: false } game) return NotFound();
        var row = db.GameWaitlist.FirstOrDefault(w => w.UserId == MyId && w.GameId == id);
        if (row == null) db.GameWaitlist.Add(new Models.GameWaitlist { UserId = MyId, GameId = id });
        else db.GameWaitlist.Remove(row);
        await db.SaveChangesAsync();
        TempData["Success"] = row == null
            ? L.T($"Пришлём уведомление, как только «{game.Title}» выйдет.", $"«{game.Title}» шыққан бойда хабарлаймыз.", $"We'll notify you as soon as “{game.Title}” is out.")
            : L.T("Уведомление отменено.", "Хабарландыру болдырылмады.", "Notification cancelled.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Games switched to playable since a student asked → one notification each (run on hub visits, cheap).</summary>
    private async Task NotifyReleasedAsync()
    {
        var playable = games.All().Where(g => g.Playable).ToDictionary(g => g.Id);
        var due = db.GameWaitlist.Where(w => w.NotifiedAt == null).ToList().Where(w => playable.ContainsKey(w.GameId)).ToList();
        foreach (var w in due)
        {
            await notifier.NotifyAsync(w.UserId, "game_released", new { title = playable[w.GameId].Title }, $"/Games/Play/{w.GameId}", $"game:{w.GameId}");
            w.NotifiedAt = DateTime.UtcNow;
        }
        if (due.Count > 0) await db.SaveChangesAsync();
    }

    [Route("/Games/Play/{id}")]
    public async Task<IActionResult> Play(string id)
    {
        var game = games.Find(id);
        if (game is not { Playable: true }) return NotFound();
        ViewData["GameOfDay"] = games.GameOfDay().Id == id;
        ViewData["History"] = await service.HistoryAsync(MyId, id, 20);
        ViewData["Stat"] = (await service.StatsAsync(MyId)).GetValueOrDefault(id);
        return View(game);
    }

    // ------------------------------------------------------------------ rounds (fetch from games.js)

    /// <summary>Opens a round; the server's clock measures it.</summary>
    [HttpPost("/Games/Start/{id}"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Start(string id, string? mode) =>
        await service.StartAsync(MyId, id, mode) is { } s ? Json(new { ok = true, sessionId = s.Id }) : NotFound(new { ok = false });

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
