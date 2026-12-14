using System.Text.Json;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Game rounds on the server: a round is started here (server clock), finished once, and its XP is computed
/// here from the catalog's limits — the client only reports what happened. Also the statistics read by the
/// hub, the "My history" tab, the profile and the teacher / admin screens.
///
/// XP of a round: the base the client reports is checked (<see cref="CheckBase"/>), then <see cref="GameXp.Compute"/>
/// turns it into XP of the game's level and play mode, with the win bonus, game of the day, repeats and the daily cap.
/// </summary>
public class GameService(AppDbContext db, Progression progression, GameCatalog catalog, LangService L, StudyStore study, ILogger<GameService> log, WalletService wallet)
{
    public const int DailyCap = 300;
    /// <summary>Faster than this is not a real round.</summary>
    public const int MinSeconds = 4;
    /// <summary>A round left open longer than this can't be finished any more.</summary>
    public static readonly TimeSpan MaxRound = TimeSpan.FromHours(3);

    public record Step(string? Q, string? Answer, string? Right, bool Ok, string? Explain, int Ms);
    public record FinishInput(int SessionId, int Score, int Stars, bool Win, bool Perfect, int Base, List<Step>? Steps, string? ClientVersion, List<int[]>? Moves = null);
    public record Line(string Label, int Value);
    public record FinishResult(bool Ok, string? Error, int Total, List<Line> Lines, bool Capped, int XpToday, int Cap, bool Record, int SessionId, string? Flag, int Cards = 0, int Coins = 0);

    // ------------------------------------------------------------------ start / finish

    public async Task<GameSession?> StartAsync(int userId, string gameId, string? mode)
    {
        if (catalog.Find(gameId) == null) return null;
        if (gameId == Match3.GameId)
        {
            // The level must be unlocked; the board's seed is dealt here and kept in the round, never taken from the client
            var best = await Match3BestAsync(userId);
            var unlocked = Match3.Unlocked(best);
            var want = Match3.RequestedLevel(mode) ?? unlocked;
            if (want < 1 || want > unlocked) want = unlocked;
            // Daily Cup (WorldService): the same level and seed for everybody today, always in normal mode
            mode = (mode ?? "").Split(',').Any(x => x.Trim() == "cup")
                ? Match3.ModeString("normal", WorldService.CupLevel(Progression.Today), WorldService.CupSeed(Progression.Today)) + "," + WorldService.CupTag
                : Match3.ModeString(GameXp.ModeOf(mode), want, (uint)Random.Shared.NextInt64(1, uint.MaxValue));
        }
        var s = new GameSession
        {
            UserId = userId, GameId = gameId, Mode = Clip(mode, 30) ?? "",
            IsGameOfDay = catalog.GameOfDay().Id == gameId, StartedAt = DateTime.UtcNow,
        };
        db.GameSessions.Add(s);
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<FinishResult> FinishAsync(int userId, FinishInput input)
    {
        var s = await db.GameSessions.FirstOrDefaultAsync(x => x.Id == input.SessionId && x.UserId == userId);
        if (s == null) return Fail("not-found");
        if (s.FinishedAt != null) return Fail("finished");   // one round, one result
        var game = catalog.Find(s.GameId)!;

        var now = DateTime.UtcNow;
        var duration = (int)Math.Round((now - s.StartedAt).TotalSeconds);
        var steps = (input.Steps ?? []).Take(200).Select(x => x with
        {
            Q = Clip(x.Q, 600), Answer = Clip(x.Answer, 300), Right = Clip(x.Right, 300), Explain = Clip(x.Explain, 800), Ms = Math.Clamp(x.Ms, 0, 3_600_000),
        }).ToList();
        var correct = steps.Count(x => x.Ok);

        s.FinishedAt = now;
        s.DurationSec = duration;
        s.Score = Math.Clamp(input.Score, 0, 1_000_000);
        s.Stars = Math.Clamp(input.Stars, 0, 3);
        s.Win = input.Win;
        s.Steps = steps.Count; s.Correct = correct;
        s.Perfect = input.Perfect && (steps.Count == 0 || correct == steps.Count);
        s.ClientVersion = Clip(input.ClientVersion, 20) ?? "";
        s.DetailsJson = steps.Count > 0 ? JsonSerializer.Serialize(steps) : null;

        var (baseXp, flag) = s.GameId == Match3.GameId
            ? Match3Round(s, input.Moves, game, duration, now - s.StartedAt)
            : CheckBase(input.Base, game, duration, steps, now - s.StartedAt);
        if (flag == null && input.Win && steps.Count > 0 && correct == 0) (baseXp, flag) = (0, "inconsistent");   // a "win" with no right answer
        if (flag != null) { s.Win = false; s.Perfect = false; }
        s.Flag = flag;
        if (flag != null) log.LogWarning("Game round {Id} of user {User} rejected: {Flag}", s.Id, userId, flag);

        // ---- XP (server side, rules in GameXp)
        var dayStart = Progression.DayStartUtc(Progression.Today);
        var today = db.GameSessions.Where(x => x.UserId == userId && x.FinishedAt >= dayStart && x.Id != s.Id);
        var hardIds = catalog.All().Where(g => g.Difficulty >= GameXp.HardLevel).Select(g => g.Id).ToList();
        // The first rewarded win of the day in a 🔥/👑 game carried the above-cap bonus
        var bonusGiven = await today.AnyAsync(x => hardIds.Contains(x.GameId) && x.Win && x.Flag == null && x.XpAwarded >= GameXp.HardWinBonus);
        var xpToday = await today.SumAsync(x => (int?)x.XpAwarded) ?? 0;
        var mode = GameXp.ModeOf(s.Mode);
        var xp = GameXp.Compute(new(baseXp, game.MaxXp, game.Difficulty, mode, s.Win, s.IsGameOfDay,
            await today.CountAsync(x => x.GameId == s.GameId) + 1,
            Math.Max(0, xpToday - (bonusGiven ? GameXp.HardWinBonus : 0)), DailyCap, bonusGiven));
        var lines = xp.Lines.Select(x => new Line(LineText(x, game, mode), x.Value)).ToList();
        var total = xp.Total;
        var capped = xp.Capped;

        s.XpAwarded = total;
        await db.SaveChangesAsync();
        if (total > 0)
            s.XpAwarded = await progression.AwardAsync(userId, total, "game", s.GameId, $"game:{s.Id}");
        // Coins of the digital world: only for a fair win, once per round, within the daily cap
        // Coins only for a round the server accepted and paid XP for (its checks of the steps passed)
        var coins = flag == null && s.XpAwarded > 0 ? await wallet.RewardRoundAsync(userId, s.Id, s.GameId, s.Win, s.Stars) : 0;

        // ---- totals
        var stat = await db.GameStats.FirstOrDefaultAsync(x => x.UserId == userId && x.GameId == s.GameId);
        if (stat == null) db.GameStats.Add(stat = new GameStat { UserId = userId, GameId = s.GameId });
        var record = flag == null && s.Score > 0 && s.Score > stat.BestScore;
        stat.Plays++;
        if (s.Win && flag == null) stat.Wins++;
        if (flag == null) { stat.BestScore = Math.Max(stat.BestScore, s.Score); stat.BestStars = Math.Max(stat.BestStars, s.Stars); }
        stat.TotalXp += s.XpAwarded;
        stat.TotalSeconds += Math.Min(duration, (int)MaxRound.TotalSeconds);
        stat.LastPlayedAt = now;
        await db.SaveChangesAsync();

        // Missed questions go to the student's own deck for spaced repetition (at most 5 a round; the deck skips duplicates)
        var cards = 0;
        if (flag == null)
            foreach (var m in steps.Where(x => !x.Ok && !string.IsNullOrWhiteSpace(x.Q) && !string.IsNullOrWhiteSpace(x.Right)).Take(5))
            {
                await study.AddCardAsync(userId, L.T("Мои карточки", "Менің карточкаларым", "My cards"), m.Q!,
                    m.Right + (string.IsNullOrWhiteSpace(m.Explain) ? "" : "\n\n" + m.Explain), game.Topic);
                cards++;
            }

        return new(true, null, s.XpAwarded, lines, capped, xpToday + s.XpAwarded, DailyCap, record, s.Id, flag, cards, coins);
    }

    /// <summary>
    /// The base points a client reports are trusted only within what the round could have earned:
    /// never above the game's MaxXp, not more than the share of right answers allows, and not the full
    /// amount in a fraction of the game's normal length. Impossible values pay nothing and are flagged.
    /// </summary>
    /// <summary>
    /// Match-3: the server replays the moves from the seed it dealt and sets the score, stars and win itself —
    /// whatever the client claims about them is ignored. An illegal move or an impossible pace pays nothing.
    /// </summary>
    private static (int Base, string? Flag) Match3Round(GameSession s, List<int[]>? moves, GameInfo game, int duration, TimeSpan open)
    {
        s.Score = 0; s.Stars = 0; s.Win = false; s.Perfect = false;
        if (open > MaxRound) return (0, "expired");
        if (Match3.ParseMode(s.Mode) is not { } m || Match3.Find(m.Level) is not { } level) return (0, "replay");
        var rp = Match3.Play(level, m.Seed, GameXp.ModeOf(s.Mode), moves ?? []);
        if (!rp.Valid) return (0, "replay");
        if (duration < Math.Max(MinSeconds, rp.MovesUsed / 2)) return (0, "too-fast");   // no one makes two moves a second
        s.Score = rp.Score; s.Stars = rp.Stars; s.Win = rp.Won; s.Perfect = rp.Stars == 3;
        return (Match3.BaseXp(rp, game.MaxXp), null);
    }

    /// <summary>Best stars per won match-3 level of a user (from the server's own replays).</summary>
    public async Task<Dictionary<int, int>> Match3BestAsync(int userId)
    {
        // Daily Cup rounds don't count: winning today's cup level must not open that level on the map
        var rows = await db.GameSessions.Where(x => x.UserId == userId && x.GameId == Match3.GameId && x.Win && x.Flag == null && x.FinishedAt != null && !x.Mode.EndsWith("," + WorldService.CupTag))
            .Select(x => new { x.Mode, x.Stars }).ToListAsync();
        return rows.Select(x => (L: Match3.ParseMode(x.Mode)?.Level ?? 0, x.Stars)).Where(x => x.L > 0)
            .GroupBy(x => x.L).ToDictionary(g => g.Key, g => g.Max(x => x.Stars));
    }

    private static (int Base, string? Flag) CheckBase(int reported, GameInfo game, int duration, List<Step> steps, TimeSpan open)
    {
        if (open > MaxRound) return (0, "expired");
        if (duration < MinSeconds) return (0, "too-fast");
        if (reported < 0 || reported > game.MaxXp) return (0, "over-max");
        var b = reported;
        if (steps.Count > 0)
        {
            var bySteps = (int)Math.Ceiling(game.MaxXp * (double)steps.Count(x => x.Ok) / steps.Count);
            // Claiming far more than the answers earned is not a fast player but an edited request
            if (reported > 0 && bySteps < reported / 2) return (0, "inconsistent");
            b = Math.Min(b, bySteps);
        }
        // Full XP needs at least an eighth of the game's nominal minutes
        var minFull = Math.Max(MinSeconds, game.Minutes * 60 / 8);
        if (duration < minFull) b = Math.Min(b, (int)Math.Ceiling(game.MaxXp * (double)duration / minFull));
        return (b, null);
    }

    private string LineText(GameXp.Line x, GameInfo game, string mode) => x.Kind switch
    {
        GameXp.LineKind.Level => L.T($"Очки за игру · уровень {game.Level.Icon}", $"Ойын ұпайы · деңгей {game.Level.Icon}", $"Round points · level {game.Level.Icon}"),
        GameXp.LineKind.Mode => L.T($"Режим «{ModeName(mode)}» ×{x.Factor:0.#}", $"«{ModeName(mode)}» режимі ×{x.Factor:0.#}", $"“{ModeName(mode)}” mode ×{x.Factor:0.#}"),
        GameXp.LineKind.Win => L.T("Победа", "Жеңіс", "Win"),
        GameXp.LineKind.GameOfDay => L.T("Игра дня ×2", "Күн ойыны ×2", "Game of the day ×2"),
        GameXp.LineKind.Repeat => L.T($"Повтор: {x.Factor * 100:0}% XP", $"Қайталау: {x.Factor * 100:0}% XP", $"Repeat: {x.Factor * 100:0}% XP"),
        GameXp.LineKind.Cap => L.T("Дневной лимит", "Күндік шек", "Daily cap"),
        GameXp.LineKind.HardBonus => L.T("Первая сложная победа дня — сверх лимита", "Күннің алғашқы күрделі жеңісі — шектен тыс", "First hard win today — above the cap"),
        _ => "",
    };

    /// <summary>
    /// Level advice on the intro screen from the latest rounds (newest first): "harder" when 4 of the last 5 were
    /// won with three stars, "easier" after three losses in a row, otherwise null. Never a lock — only a hint.
    /// </summary>
    public static string? Suggest(IReadOnlyList<GameSession> recent)
    {
        var fair = recent.Where(x => x.Flag == null).ToList();
        if (fair.Count >= 3 && fair.Take(3).All(x => !x.Win)) return "easier";
        if (fair.Count >= 5 && fair.Take(5).Count(x => x.Win && x.Stars >= 3) >= 4) return "harder";
        return null;
    }

    public string ModeName(string mode) => mode switch
    {
        "hard" => L.T("Сложно", "Қиын", "Hard"),
        "normal" => L.T("Нормально", "Қалыпты", "Normal"),
        _ => L.T("Легко", "Оңай", "Easy"),
    };

    private FinishResult Fail(string error) => new(false, error, 0, [], false, 0, DailyCap, false, 0, null);

    private static string? Clip(string? s, int max) => s == null ? null : s.Length > max ? s[..max] : s;

    // ------------------------------------------------------------------ import of old browser records

    /// <summary>Records and stars kept in the browser before history moved here: kept once, no XP.</summary>
    public async Task ImportAsync(int userId, Dictionary<string, int>? best, Dictionary<string, int>? stars)
    {
        foreach (var id in (best?.Keys ?? Enumerable.Empty<string>()).Concat(stars?.Keys ?? Enumerable.Empty<string>()).Distinct())
        {
            if (catalog.Find(id) is not { } game) continue;
            var stat = await db.GameStats.FirstOrDefaultAsync(x => x.UserId == userId && x.GameId == id);
            if (stat == null) db.GameStats.Add(stat = new GameStat { UserId = userId, GameId = id, LastPlayedAt = DateTime.UtcNow });
            stat.BestScore = Math.Max(stat.BestScore, Math.Clamp(best?.GetValueOrDefault(id) ?? 0, 0, 100_000));
            stat.BestStars = Math.Max(stat.BestStars, Math.Clamp(stars?.GetValueOrDefault(id) ?? 0, 0, 3));
        }
        await db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ reading

    public Task<Dictionary<string, GameStat>> StatsAsync(int userId) =>
        db.GameStats.AsNoTracking().Where(x => x.UserId == userId).ToDictionaryAsync(x => x.GameId);

    public async Task<int> XpTodayAsync(int userId)
    {
        var dayStart = Progression.DayStartUtc(Progression.Today);
        return await db.GameSessions.Where(x => x.UserId == userId && x.FinishedAt >= dayStart).SumAsync(x => (int?)x.XpAwarded) ?? 0;
    }

    /// <summary>Finished rounds of one game (or all games), newest first.</summary>
    public Task<List<GameSession>> HistoryAsync(int userId, string? gameId, int take = 30) =>
        db.GameSessions.AsNoTracking()
            .Where(x => x.UserId == userId && x.FinishedAt != null && (gameId == null || x.GameId == gameId))
            .OrderByDescending(x => x.FinishedAt).Take(take).ToListAsync();

    public Task<GameSession?> SessionAsync(int id) => db.GameSessions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.FinishedAt != null);

    public static List<Step> StepsOf(GameSession s)
    {
        if (string.IsNullOrEmpty(s.DetailsJson)) return [];
        try { return JsonSerializer.Deserialize<List<Step>>(s.DetailsJson) ?? []; }
        catch (JsonException) { return []; }
    }

    public record GameRow(string GameId, int Plays, int Players, int AvgScore, int Wins, int Flagged, int AvgSeconds, int Xp);

    /// <summary>Per-game totals over finished rounds of the given users (null = everyone) since a date.</summary>
    public async Task<List<GameRow>> GameRowsAsync(List<int>? userIds, DateTime since)
    {
        var q = db.GameSessions.AsNoTracking().Where(x => x.FinishedAt != null && x.FinishedAt >= since);
        if (userIds != null) q = q.Where(x => userIds.Contains(x.UserId));
        return (await q.GroupBy(x => x.GameId).Select(g => new
        {
            g.Key, Plays = g.Count(), Players = g.Select(x => x.UserId).Distinct().Count(),
            Avg = g.Where(x => x.Flag == null).Average(x => (double?)x.Score) ?? 0, Wins = g.Count(x => x.Win), Flagged = g.Count(x => x.Flag != null),
            Sec = g.Average(x => (double?)x.DurationSec) ?? 0, Xp = g.Sum(x => x.XpAwarded),
        }).ToListAsync())
        .Select(r => new GameRow(r.Key, r.Plays, r.Players, (int)r.Avg, r.Wins, r.Flagged, (int)r.Sec, r.Xp))
        .OrderByDescending(r => r.Plays).ToList();
    }

    /// <summary>Questions most often answered wrong (from the stored steps), for the admin screen.</summary>
    public async Task<List<(string GameId, string Question, int Wrong, int Total)>> HardestAsync(DateTime since, int take = 10)
    {
        var rows = await db.GameSessions.AsNoTracking()
            .Where(x => x.FinishedAt >= since && x.DetailsJson != null && x.Flag == null)
            .OrderByDescending(x => x.FinishedAt).Take(2000).Select(x => new { x.GameId, x.DetailsJson }).ToListAsync();
        return rows.SelectMany(r => StepsOf(new GameSession { DetailsJson = r.DetailsJson }).Where(s => !string.IsNullOrWhiteSpace(s.Q)).Select(s => (r.GameId, Q: s.Q!, s.Ok)))
            .GroupBy(x => (x.GameId, x.Q))
            .Select(g => (g.Key.GameId, g.Key.Q, Wrong: g.Count(x => !x.Ok), Total: g.Count()))
            .Where(x => x.Total >= 3 && x.Wrong > 0)
            .OrderByDescending(x => (double)x.Wrong / x.Total).ThenByDescending(x => x.Total).Take(take).ToList();
    }

    public record Leader(int UserId, string Name, string? Group, int Xp, int Rounds);

    /// <summary>Weekly tournament: game XP of students since Monday, optionally for one game.</summary>
    public async Task<List<Leader>> WeeklyLeadersAsync(string? gameId = null, int take = 10)
    {
        var since = Progression.DayStartUtc(Progression.WeekStart);
        var rows = await db.GameSessions.AsNoTracking()
            .Where(x => x.FinishedAt >= since && x.Flag == null && x.User.Role == "student" && (gameId == null || x.GameId == gameId))
            .GroupBy(x => new { x.UserId, x.User.FirstName, x.User.LastName, x.User.Group })
            .Select(g => new { g.Key.UserId, g.Key.FirstName, g.Key.LastName, g.Key.Group, Xp = g.Sum(x => x.XpAwarded), Rounds = g.Count() })
            .OrderByDescending(x => x.Xp).ThenBy(x => x.FirstName).Take(take).ToListAsync();
        return rows.Select(r => new Leader(r.UserId, $"{r.FirstName} {r.LastName}".Trim(), r.Group, r.Xp, r.Rounds)).ToList();
    }

    /// <summary>Today's finished round of a game in a mode (e.g. the daily Codle), if any.</summary>
    public Task<GameSession?> TodayRoundAsync(int userId, string gameId, string modePrefix)
    {
        var dayStart = Progression.DayStartUtc(Progression.Today);
        return db.GameSessions.AsNoTracking().Where(x => x.UserId == userId && x.GameId == gameId && x.FinishedAt >= dayStart && x.Mode.StartsWith(modePrefix))
            .OrderByDescending(x => x.FinishedAt).FirstOrDefaultAsync();
    }

    /// <summary>Rounds per day over the last 18 weeks (Monday-aligned), for the profile heat map.</summary>
    public async Task<int[]> ActivityAsync(int userId)
    {
        var start = Progression.WeekStart.AddDays(-7 * 17);
        var since = Progression.DayStartUtc(start);
        var times = await db.GameSessions.AsNoTracking().Where(x => x.UserId == userId && x.FinishedAt >= since).Select(x => x.FinishedAt!.Value).ToListAsync();
        var perDay = times.GroupBy(Progression.LocalDay).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, 18 * 7).Select(i => perDay.GetValueOrDefault(start.AddDays(i))).ToArray();
    }

    public record StudentRow(int UserId, string Name, string? Group, int Rounds, int Xp, int WinPct, string? Favorite, DateTime? Last);

    /// <summary>Game activity of the given students over a period (teacher screen), most active first.</summary>
    public async Task<List<StudentRow>> StudentRowsAsync(List<int> userIds, DateTime since)
    {
        if (userIds.Count == 0) return [];
        var rows = await db.GameSessions.AsNoTracking().Where(x => userIds.Contains(x.UserId) && x.FinishedAt >= since && x.Flag == null)
            .Select(x => new { x.UserId, x.GameId, x.Win, x.XpAwarded, x.FinishedAt }).ToListAsync();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName, u.Group }).ToListAsync();
        return users.Select(u =>
        {
            var mine = rows.Where(r => r.UserId == u.Id).ToList();
            return new StudentRow(u.Id, $"{u.FirstName} {u.LastName}".Trim(), u.Group, mine.Count, mine.Sum(r => r.XpAwarded),
                mine.Count == 0 ? 0 : mine.Count(r => r.Win) * 100 / mine.Count,
                mine.GroupBy(r => r.GameId).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key, mine.Max(r => r.FinishedAt));
        }).OrderByDescending(r => r.Rounds).ThenBy(r => r.Name).ToList();
    }

    /// <summary>Recent flagged rounds (anti-cheat), newest first.</summary>
    public Task<List<GameSession>> FlaggedAsync(int take = 20) =>
        db.GameSessions.AsNoTracking().Include(x => x.User).Where(x => x.Flag != null).OrderByDescending(x => x.FinishedAt).Take(take).ToListAsync();
}

/// <summary>Model of Views/Games/_StatsPanel.cshtml (teacher: own students; admin: everyone + rejected rounds).</summary>
public record GameStatsPanel(string Title, string Subtitle, List<GameService.GameRow> Rows,
    List<(string GameId, string Question, int Wrong, int Total)> Hardest,
    List<GameService.StudentRow>? Students = null, List<Game1.Models.GameSession>? Flagged = null, bool ShowFlags = false);
