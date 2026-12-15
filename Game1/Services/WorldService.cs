using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// "Digital world" layer over the existing games: daily missions, the Daily Cup (one Match-3 board for everybody,
/// also the "Puzzle Masters" event), the Weekly Championship and the data of the world dashboard.
/// Everything is computed from rounds the server stored and scored itself (GameSessions); prizes are Coins paid
/// once per RefKey, so a reload, a retry or two admins opening the page at once never pay twice.
/// </summary>
public class WorldService(AppDbContext db, WalletService wallet, LangService L)
{
    // ------------------------------------------------------------------ zones

    /// <summary>Games of the "Programming zone" (all scored on the server like every solo game).</summary>
    public static readonly string[] CodeGames = ["robot", "bughunt", "puzzle", "cyberlock", "algorace", "output", "sort", "sqldet", "regex", "garden"];

    // ------------------------------------------------------------------ daily missions

    public const int MissionCoins = 15, AllMissionsBonus = 30;
    public record Mission(string Key, string Icon, string Title, string Hint, string Href, bool Done, bool Claimed, int Coins);

    public async Task<List<Mission>> MissionsAsync(int userId)
    {
        var dayStart = Progression.DayStartUtc(Progression.Today);
        var rounds = await db.GameSessions.AsNoTracking()
            .Where(x => x.UserId == userId && x.FinishedAt >= dayStart && x.Flag == null)
            .Select(x => new { x.GameId, x.Win, x.Correct }).ToListAsync();
        var islandToday = await db.IslandSteps.AnyAsync(x => x.UserId == userId && x.DoneAt >= dayStart);
        var claimed = await ClaimedTodayAsync(userId);

        var list = new List<Mission>
        {
            new("m3", "gem", L.T("Пройди уровень Match-3", "Match-3 деңгейінен өт", "Beat a Match-3 level"),
                L.T("Любая победа в «Самоцветах кода»", "«Код асыл тастарындағы» кез келген жеңіс", "Any win in “Code gems”"),
                "/Games/Play/match3", rounds.Any(x => x.GameId == Match3.GameId && x.Win), claimed.Contains("m3"), MissionCoins),
            new("code", "code-2", L.T("Реши задачу в зоне программирования", "Бағдарламалау аймағында есеп шығар", "Solve a task in the programming zone"),
                L.T("Robot Maze, Cyber Lock, Bug Hunter…", "Robot Maze, Cyber Lock, Bug Hunter…", "Robot Maze, Cyber Lock, Bug Hunter…"),
                "/Code", rounds.Any(x => CodeGames.Contains(x.GameId) && (x.Win || x.Correct > 0)), claimed.Contains("code"), MissionCoins),
            new("island", "palmtree", L.T("Улучши остров", "Аралды жақсарт", "Upgrade your island"),
                L.T("Один шаг восстановления за звёзды", "Жұлдызға бір қалпына келтіру қадамы", "One restoration step for stars"),
                "/Island", islandToday, claimed.Contains("island"), MissionCoins),
        };
        list.Add(new("all", "gift", L.T("Все задания дня", "Күннің барлық тапсырмасы", "All of today's missions"),
            L.T("Бонус за три выполненные миссии", "Үш миссия үшін бонус", "Bonus for three missions"),
            "/World", list.All(m => m.Done), claimed.Contains("all"), AllMissionsBonus));
        return list;
    }

    private async Task<HashSet<string>> ClaimedTodayAsync(int userId)
    {
        var prefix = $"mission:{Progression.Today:yyyy-MM-dd}:";
        var keys = await db.CoinTxs.Where(x => x.UserId == userId && x.RefKey.StartsWith(prefix)).Select(x => x.RefKey).ToListAsync();
        return keys.Select(k => k[prefix.Length..]).ToHashSet();
    }

    /// <summary>Claims a done mission. Errors: "unknown", "not-done", "claimed".</summary>
    public async Task<(int Coins, string? Error)> ClaimAsync(int userId, string key)
    {
        var m = (await MissionsAsync(userId)).FirstOrDefault(x => x.Key == key);
        if (m == null) return (0, "unknown");
        if (!m.Done) return (0, "not-done");
        var paid = await wallet.EarnAsync(userId, m.Coins, "mission", m.Title, $"mission:{Progression.Today:yyyy-MM-dd}:{key}");
        return paid > 0 ? (paid, null) : (0, "claimed");
    }

    // ------------------------------------------------------------------ Daily Cup (Puzzle Masters)

    /// <summary>Rounds of the cup that count for the table: the first three of the day per player.</summary>
    public const int CupTries = 3;
    public static readonly int[] CupPrizes = [100, 60, 40];
    public static readonly int[] WeeklyPrizes = [300, 200, 100];

    /// <summary>Today's cup board: the same level and seed for everybody (levels 3–7, changing daily).</summary>
    public static int CupLevel(DateOnly d) => 3 + d.DayNumber % 5;
    /// <summary>Server secret for the daily board (set at startup from config or App_Data/cup.key), so nobody can work out
    /// tomorrow's board in advance and prepare a perfect game offline.</summary>
    public static byte[]? CupKey { get; set; }
    public static uint CupSeed(DateOnly d)
    {
        if (CupKey is not { Length: > 0 } key) return unchecked((uint)d.DayNumber * 2654435761u) | 1u;   // tests only
        var h = System.Security.Cryptography.HMACSHA256.HashData(key, System.Text.Encoding.UTF8.GetBytes($"cup:{d:yyyy-MM-dd}"));
        return BitConverter.ToUInt32(h, 0) | 1u;
    }
    /// <summary>Marker the server adds to the Mode of a cup round ("lvl-normal,m3:5:123,c").</summary>
    public const string CupTag = "c";
    public static bool IsCupMode(string? mode) => (mode ?? "").Split(',').Any(x => x == CupTag);

    public record Row(int Rank, int UserId, string Name, string? Avatar, int Score, int Stars);

    /// <param name="closedOnly">Prizes: only rounds finished within the day, so the table of a past day can no longer change
    /// (a round still open at midnight would otherwise shift the places after prizes were paid).</param>
    public async Task<List<Row>> CupTableAsync(DateOnly day, int take = 10, bool closedOnly = false)
    {
        var from = Progression.DayStartUtc(day);
        var to = Progression.DayStartUtc(day.AddDays(1));
        var rounds = await db.GameSessions.AsNoTracking()
            .Where(x => x.GameId == Match3.GameId && x.StartedAt >= from && x.StartedAt < to && x.Mode.EndsWith("," + CupTag))
            .Select(x => new { x.Id, x.UserId, x.Score, x.Stars, x.Flag, x.FinishedAt, x.StartedAt }).ToListAsync();
        var best = rounds.GroupBy(x => x.UserId)
            .Select(g => g.OrderBy(x => x.StartedAt).Take(CupTries)   // the first tries of the day, whatever became of them
                .Where(x => x.Flag == null && x.FinishedAt != null && (!closedOnly || x.FinishedAt < to))
                .OrderByDescending(x => x.Score).ThenBy(x => x.FinishedAt).FirstOrDefault())
            .Where(x => x != null && x.Score > 0)
            .OrderByDescending(x => x!.Score).ThenBy(x => x!.FinishedAt).Take(take).ToList();
        return await NamedAsync(best.Select(x => (x!.UserId, x.Score, x.Stars)).ToList());
    }

    /// <summary>How many of today's cup tries a player has used.</summary>
    public async Task<int> CupTriesUsedAsync(int userId)
    {
        var from = Progression.DayStartUtc(Progression.Today);
        return await db.GameSessions.CountAsync(x => x.UserId == userId && x.GameId == Match3.GameId && x.StartedAt >= from && x.Mode.EndsWith("," + CupTag));
    }

    // ------------------------------------------------------------------ Weekly Championship

    /// <summary>Game XP of the week (server-scored rounds without a flag): the championship table.</summary>
    public async Task<List<Row>> WeeklyTableAsync(DateOnly weekStart, int take = 10)
    {
        var from = Progression.DayStartUtc(weekStart);
        var to = Progression.DayStartUtc(weekStart.AddDays(7));
        var rows = await db.GameSessions.AsNoTracking()
            .Where(x => x.FinishedAt >= from && x.FinishedAt < to && x.Flag == null && x.XpAwarded > 0)
            .GroupBy(x => x.UserId).Select(g => new { UserId = g.Key, Xp = g.Sum(x => x.XpAwarded), Wins = g.Count(x => x.Win) })
            .OrderByDescending(x => x.Xp).Take(take).ToListAsync();
        return await NamedAsync(rows.Select(x => (x.UserId, x.Xp, Math.Min(3, x.Wins))).ToList());
    }

    private async Task<List<Row>> NamedAsync(List<(int UserId, int Score, int Stars)> rows)
    {
        var ids = rows.Select(r => r.UserId).ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.AvatarUrl, u.Role }).ToDictionaryAsync(u => u.Id);
        return rows.Where(r => users.ContainsKey(r.UserId))
            .Select((r, i) => new Row(i + 1, r.UserId, $"{users[r.UserId].FirstName} {users[r.UserId].LastName}".Trim(), users[r.UserId].AvatarUrl, r.Score, r.Stars))
            .ToList();
    }

    // ------------------------------------------------------------------ prizes

    private static DateOnly settledOn;
    private static readonly SemaphoreSlim settleGate = new(1, 1);

    /// <summary>
    /// Pays the prizes of finished cups (last 7 days) and of last week's championship. Runs at most once a day per
    /// server, lazily on the first visit of a world page; each prize has its own RefKey, so it is paid once.
    /// </summary>
    public async Task SettleAsync()
    {
        if (settledOn == Progression.Today) return;
        await settleGate.WaitAsync();
        try
        {
            if (settledOn == Progression.Today) return;
            for (var d = Progression.Today.AddDays(-7); d < Progression.Today; d = d.AddDays(1))
            {
                var table = await CupTableAsync(d, CupPrizes.Length, closedOnly: true);
                foreach (var r in table)
                    await wallet.EarnAsync(r.UserId, CupPrizes[r.Rank - 1], "cup",
                        L.T($"Daily Cup {d:dd.MM}: место {r.Rank}", $"Daily Cup {d:dd.MM}: {r.Rank}-орын", $"Daily Cup {d:dd.MM}: place {r.Rank}"), $"cup:{d:yyyy-MM-dd}");
            }
            var lastWeek = Progression.WeekStart.AddDays(-7);
            foreach (var r in await WeeklyTableAsync(lastWeek, WeeklyPrizes.Length))
                await wallet.EarnAsync(r.UserId, WeeklyPrizes[r.Rank - 1], "weekly",
                    L.T($"Weekly Championship {lastWeek:dd.MM}: место {r.Rank}", $"Weekly Championship {lastWeek:dd.MM}: {r.Rank}-орын", $"Weekly Championship {lastWeek:dd.MM}: place {r.Rank}"),
                    $"weekly:{lastWeek:yyyy-MM-dd}");
            settledOn = Progression.Today;
        }
        finally { settleGate.Release(); }
    }

    /// <summary>Weeks a player won the championship ("badge of the week").</summary>
    public Task<int> WeeklyWinsAsync(int userId) =>
        db.CoinTxs.CountAsync(x => x.UserId == userId && x.Kind == "weekly" && x.Amount == WeeklyPrizes[0]);

    // ------------------------------------------------------------------ dashboard helpers

    /// <summary>The game to continue: the last one played, or Match-3 for a new player.</summary>
    public async Task<string> ContinueGameAsync(int userId) =>
        await db.GameSessions.Where(x => x.UserId == userId).OrderByDescending(x => x.Id).Select(x => x.GameId).FirstOrDefaultAsync() ?? Match3.GameId;

    public record NextTournament(int Id, string Title, string GameId, DateTime StartsAt, string Status, int Players, int MaxPlayers);

    public async Task<NextTournament?> NextTournamentAsync() =>
        await db.Tournaments.AsNoTracking().Where(t => t.Status != "finished")
            .OrderBy(t => t.Status == "registration" ? 0 : 1).ThenBy(t => t.StartsAt)
            .Select(t => new NextTournament(t.Id, t.Title, t.GameId, t.StartsAt, t.Status, t.Entries.Count, t.MaxPlayers))
            .FirstOrDefaultAsync();
}
