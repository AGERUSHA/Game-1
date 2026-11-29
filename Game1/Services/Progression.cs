using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// XP, levels, streaks, achievements, daily quests and the XP shop — all computed from the
/// append-only XP log (XpEvents) and the student's real activity.
/// </summary>
public class Progression(AppDbContext db, Notifier notifier)
{
    // ------------------------------------------------------------------ levels

    /// <summary>XP needed to reach a level: 0, 200, 600, 1 200, 2 000 … (level 20 = 38 000).</summary>
    public static int LevelStart(int level) => 100 * level * (level - 1);
    public static int LevelOf(int xp) { var n = 1; while (LevelStart(n + 1) <= xp) n++; return n; }

    /// <summary>XP per lesson (Admin → Settings, 40 by default); the course page shows the same number.</summary>
    public static int LessonXp => PlatformSettings.Current.LessonXp;
    /// <summary>Test XP: 5 per right answer + a pass bonus from Admin → Settings (only the improvement over earlier attempts is paid).</summary>
    public static int TestXp(int correct, bool passed) => correct * 5 + (passed ? PlatformSettings.Current.TestPassBonus : 0);

    public record Snapshot(int Earned, int Spent, int Level, int LevelStart, int NextLevel, int Streak, int FreezesLeft,
        Dictionary<DateOnly, int> Daily, int WeekXp, bool BoosterActive)
    {
        public int Balance => Earned - Spent;
    }

    private readonly Dictionary<int, Snapshot> cache = [];

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    public static DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(utc.ToLocalTime());
    public static DateTime DayStartUtc(DateOnly d) => d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
    /// <summary>Monday of the current week.</summary>
    public static DateOnly WeekStart => Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7));

    public async Task<Snapshot> SnapshotAsync(int userId)
    {
        if (cache.TryGetValue(userId, out var s)) return s;
        var events = await db.XpEvents.Where(x => x.UserId == userId).Select(x => new { x.Amount, x.CreatedAt }).ToListAsync();
        var purchases = await db.Purchases.Where(p => p.UserId == userId).Select(p => new { p.ItemKey, p.Price, p.CreatedAt }).ToListAsync();

        var earned = events.Sum(e => e.Amount);
        var daily = events.GroupBy(e => LocalDay(e.CreatedAt)).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var level = Math.Min(LevelOf(earned), 50);

        // Streak: consecutive active days up to today (today may still be empty); each owned
        // streak freeze bridges one missed day.
        var freezes = purchases.Count(p => p.ItemKey == "freeze");
        var streak = 0;
        for (var d = Today; d > Today.AddDays(-400); d = d.AddDays(-1))
        {
            if (daily.ContainsKey(d)) streak++;
            else if (d == Today) continue;
            else if (freezes > 0) freezes--;
            else break;
        }

        var week = daily.Where(kv => kv.Key >= WeekStart).Sum(kv => kv.Value);
        var booster = purchases.Any(p => p.ItemKey == "booster" && p.CreatedAt > DateTime.UtcNow.AddHours(-1));
        return cache[userId] = new Snapshot(earned, purchases.Sum(p => p.Price), level, LevelStart(level), LevelStart(level + 1),
            streak, freezes, daily, week, booster);
    }

    // ------------------------------------------------------------------ awarding

    /// <summary>
    /// Adds XP once per <paramref name="refKey"/>. Returns the XP actually added (0 if already paid).
    /// Then checks level-ups, achievements and daily quests.
    /// </summary>
    public async Task<int> AwardAsync(int userId, int amount, string kind, string title, string refKey)
    {
        if (amount <= 0 || await db.XpEvents.AnyAsync(x => x.UserId == userId && x.RefKey == refKey)) return 0;
        var before = await SnapshotAsync(userId);
        if (before.BoosterActive && kind is "lesson" or "test" or "flashcards" or "focus") amount *= 2;

        var e = new XpEventEntity { UserId = userId, Amount = amount, Kind = kind, Title = title.Length > 200 ? title[..200] : title, RefKey = refKey };
        db.XpEvents.Add(e);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.Entry(e).State = EntityState.Detached; return 0; }   // the same award raced in
        cache.Remove(userId);

        var after = await SnapshotAsync(userId);
        if (after.Level > before.Level)
            await notifier.NotifyAsync(userId, "level", new { level = after.Level }, "/Student/Xp", $"level:{after.Level}");

        if (kind != "achievement") await CheckAchievementsAsync(userId);
        if (kind != "quest" && kind != "achievement") await CheckQuestsAsync(userId);
        return amount;
    }

    // ------------------------------------------------------------------ achievements

    /// <summary>Current value of every achievement metric for this student.</summary>
    public async Task<Dictionary<string, int>> MetricsAsync(int userId)
    {
        var snap = await SnapshotAsync(userId);
        var courses = await db.Enrollments.Where(e => e.UserId == userId).Select(e => new
        {
            Total = db.Lessons.Count(l => l.Module.CourseId == e.CourseId),
            Done = db.LessonCompletions.Count(c => c.UserId == userId && c.Lesson.Module.CourseId == e.CourseId),
        }).CountAsync(x => x.Total > 0 && x.Done >= x.Total);
        var best = await db.TestAttempts.Where(a => a.UserId == userId && a.FinishedAt != null)
            .GroupBy(a => a.TestId).Select(g => g.Max(a => a.Score)).ToListAsync();
        var completions = await db.LessonCompletions.Where(c => c.UserId == userId).Select(c => c.CompletedAt).ToListAsync();
        var eventTimes = await db.XpEvents.Where(x => x.UserId == userId).Select(x => x.CreatedAt).ToListAsync();

        return new()
        {
            ["courses"] = courses,
            ["streak"] = snap.Streak,
            ["avg"] = best.Count >= 3 ? (int)best.Average() : 0,
            ["lessons_day"] = completions.Count == 0 ? 0 : completions.GroupBy(LocalDay).Max(g => g.Count()),
            ["perfect"] = best.Any(b => b == 100) ? 1 : 0,
            ["materials"] = await db.MaterialMarks.CountAsync(m => m.UserId == userId && m.ViewedAt != null),
            ["ai"] = await db.AiMessages.CountAsync(m => m.UserId == userId && m.Role == "user"),
            ["level"] = snap.Level,
            ["night"] = eventTimes.Any(t => t.ToLocalTime().Hour is >= 23 or < 4) ? 1 : 0,
            ["assignments"] = await db.Submissions.CountAsync(s => s.UserId == userId),
            ["cards"] = await db.CardReviews.Where(r => r.UserId == userId).SumAsync(r => (int?)r.Reviews) ?? 0,
            ["focus"] = await db.FocusSessions.Where(f => f.UserId == userId).SumAsync(f => (int?)f.Minutes) ?? 0,
        };
    }

    /// <summary>Unlocks every achievement whose target is reached (bonus XP + notification).</summary>
    public async Task CheckAchievementsAsync(int userId)
    {
        var have = (await db.UserAchievements.Where(a => a.UserId == userId).Select(a => a.Key).ToListAsync()).ToHashSet();
        if (have.Count == Achievements.All.Length) return;
        var metrics = await MetricsAsync(userId);
        foreach (var def in Achievements.All.Where(d => !have.Contains(d.Key) && metrics.GetValueOrDefault(d.Metric) >= d.Target))
        {
            db.UserAchievements.Add(new UserAchievement { UserId = userId, Key = def.Key });
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { continue; }
            var bonus = Achievements.Bonus(def.Rarity);
            await AwardAsync(userId, bonus, "achievement", def.Key, $"ach:{def.Key}");
            await notifier.NotifyAsync(userId, "achievement", new { key = def.Key }, "/Student/Achievements", $"ach:{def.Key}", bonus);
        }
    }

    // ------------------------------------------------------------------ daily quests

    public record QuestState(string Key, string Icon, int Done, int Goal, int Xp);

    public const int AllQuestsBonus = 50;

    public async Task<List<QuestState>> QuestsAsync(int userId)
    {
        var from = DayStartUtc(Today);
        var tests = await db.TestAttempts.CountAsync(a => a.UserId == userId && a.FinishedAt >= from && a.Score >= a.Test.PassScore);
        var cards = await db.XpEvents.CountAsync(x => x.UserId == userId && x.Kind == "flashcards" && x.CreatedAt >= from);
        var focus = await db.FocusSessions.Where(f => f.UserId == userId && f.CreatedAt >= from).SumAsync(f => (int?)f.Minutes) ?? 0;
        return
        [
            new("test", "clipboard-check", Math.Min(tests, 1), 1, 30),
            new("cards", "layers", Math.Min(cards, 10), 10, 20),
            new("focus", "timer", Math.Min(focus, 25), 25, 50),
        ];
    }

    public async Task CheckQuestsAsync(int userId)
    {
        var quests = await QuestsAsync(userId);
        var day = Today.ToString("yyyy-MM-dd");
        foreach (var q in quests.Where(q => q.Done >= q.Goal))
            await AwardAsync(userId, q.Xp, "quest", q.Key, $"quest:{day}:{q.Key}");
        if (quests.All(q => q.Done >= q.Goal))
            await AwardAsync(userId, AllQuestsBonus, "quest", "all", $"quest:{day}:all");
    }

    // ------------------------------------------------------------------ league

    /// <summary>Bronze … Diamond. Students compete only with others of the same tier.</summary>
    public static readonly (string Emoji, string[] Name)[] Tiers =
    [
        ("🥉", ["Бронза", "Қола", "Bronze"]),
        ("🥈", ["Серебро", "Күміс", "Silver"]),
        ("🥇", ["Золото", "Алтын", "Gold"]),
        ("💜", ["Аметист", "Аметист", "Amethyst"]),
        ("💎", ["Алмаз", "Алмас", "Diamond"]),
    ];
    public const int LeagueUp = 3, LeagueDown = 3, LeagueWinXp = 200;

    /// <summary>Current tier of every student who has a closed week (others are in tier 0).</summary>
    public async Task<Dictionary<int, int>> TiersAsync() =>
        (await db.LeagueResults.GroupBy(r => r.UserId)
            .Select(g => new { g.Key, Tier = g.OrderByDescending(r => r.WeekStart).Select(r => r.TierAfter).First() })
            .ToListAsync()).ToDictionary(x => x.Key, x => x.Tier);

    /// <summary>
    /// Closes last week once (whoever opens the league first after Monday 00:00 triggers it): in every tier
    /// the top <see cref="LeagueUp"/> move up, the bottom <see cref="LeagueDown"/> move down, the winner gets
    /// <see cref="LeagueWinXp"/> XP. Only students who earned XP that week take part.
    /// </summary>
    public async Task SettleLeagueAsync()
    {
        var week = WeekStart.AddDays(-7);
        if (await db.LeagueResults.AnyAsync(r => r.WeekStart == week)) return;
        var from = DayStartUtc(week);
        var to = DayStartUtc(WeekStart);
        var players = await db.XpEvents.Where(x => x.CreatedAt >= from && x.CreatedAt < to && x.User.Role == "student" && x.User.Status == "active")
            .GroupBy(x => x.UserId).Select(g => new { UserId = g.Key, Xp = g.Sum(x => x.Amount) }).Where(p => p.Xp > 0).ToListAsync();
        if (players.Count == 0) return;

        var tiers = await TiersAsync();
        var results = new List<LeagueResult>();
        foreach (var group in players.GroupBy(p => tiers.GetValueOrDefault(p.UserId)))
        {
            var ranked = group.OrderByDescending(p => p.Xp).ThenBy(p => p.UserId).ToList();
            for (var i = 0; i < ranked.Count; i++)
            {
                var rank = i + 1;
                var move = rank <= LeagueUp ? 1 : rank > ranked.Count - LeagueDown ? -1 : 0;
                results.Add(new LeagueResult
                {
                    UserId = ranked[i].UserId, WeekStart = week, Tier = group.Key, Rank = rank, WeekXp = ranked[i].Xp,
                    TierAfter = Math.Clamp(group.Key + move, 0, Tiers.Length - 1),
                });
            }
        }
        db.LeagueResults.AddRange(results);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return; }   // another request closed the week first

        foreach (var r in results)
        {
            var xp = r.Rank == 1 ? await AwardAsync(r.UserId, LeagueWinXp, "league", r.Tier.ToString(), $"league:{week:yyyy-MM-dd}") : 0;
            await notifier.NotifyAsync(r.UserId, "league", new { rank = r.Rank, tier = r.Tier, after = r.TierAfter }, "/Student/League", $"league:{week:yyyy-MM-dd}", xp);
        }
    }

    // ------------------------------------------------------------------ shop

    /// <summary>Kind: boost (consumable) | owl (mascot accessory) | theme. Only one theme is worn at a time.</summary>
    public record ShopDef(string Key, string Icon, string Kind, int Price, string Tone, string[] Title, string[] Text);

    public static readonly ShopDef[] Shop =
    [
        new("freeze", "snowflake", "boost", 200, "info", ["Заморозка серии", "Серияны мұздату", "Streak freeze"], ["Сохраняет серию, если пропустите день", "Күн өткізіп алсаңыз, серияны сақтайды", "Keeps your streak if you miss a day"]),
        new("booster", "rocket", "boost", 300, "warning", ["Бустер ×2 XP", "×2 XP бустер", "×2 XP booster"], ["Двойной XP за уроки, тесты, карточки и фокус на 1 час", "1 сағатқа сабақ, тест, карточка мен фокус үшін екі есе XP", "Double XP for lessons, tests, cards and focus for 1 hour"]),
        new("glasses", "glasses", "owl", 150, "primary", ["Очки отличника", "Үздік көзілдірігі", "Honor-roll glasses"], ["Мысықай носит очки с любого уровня", "Мысықай кез келген деңгейде көзілдірік киеді", "Mysykai wears glasses at any level"]),
        new("phones", "headphones", "owl", 250, "primary", ["Наушники", "Құлаққап", "Headphones"], ["Мысықай всегда в наушниках", "Мысықай әрқашан құлаққапта", "Mysykai always wears headphones"]),
        new("gold", "crown", "owl", 500, "warning", ["Золотая шапка", "Алтын қалпақ", "Golden cap"], ["Шапка магистра для Мысықай", "Мысықай үшін магистр қалпағы", "A master's cap for Mysykai"]),
        new("night", "moon-star", "theme", 350, "info", ["Тема «Ночное небо»", "«Түнгі аспан» тақырыбы", "“Night sky” theme"], ["Звёздный фон в тёмной теме", "Қараңғы тақырыпта жұлдызды фон", "A starry background in dark mode"]),
        new("aurora", "palette", "theme", 1500, "success", ["Тема «Аврора»", "«Аврора» тақырыбы", "“Aurora” theme"], ["Бирюзово-фиолетовые акценты", "Көкшіл-күлгін акценттер", "Teal and violet accents"]),
    ];

    public async Task<string?> BuyAsync(int userId, string key)
    {
        var item = Shop.FirstOrDefault(s => s.Key == key);
        if (item == null) return "unknown";
        var snap = await SnapshotAsync(userId);
        if (snap.Balance < item.Price) return "balance";
        if (item.Kind != "boost" && await db.Purchases.AnyAsync(p => p.UserId == userId && p.ItemKey == key)) return "owned";
        if (key == "booster" && snap.BoosterActive) return "active";
        db.Purchases.Add(new Purchase { UserId = userId, ItemKey = key, Price = item.Price });
        await db.SaveChangesAsync();
        cache.Remove(userId);
        return null;
    }

    /// <summary>Owl items toggle on/off; a theme replaces the one worn before.</summary>
    public async Task EquipAsync(int userId, string key)
    {
        var item = Shop.FirstOrDefault(s => s.Key == key);
        var owned = await db.Purchases.FirstOrDefaultAsync(p => p.UserId == userId && p.ItemKey == key);
        if (item == null || owned == null || item.Kind == "boost") return;
        var on = !owned.Equipped;
        if (item.Kind == "theme" && on)
        {
            var themes = Shop.Where(s => s.Kind == "theme").Select(s => s.Key).ToList();
            await db.Purchases.Where(p => p.UserId == userId && themes.Contains(p.ItemKey)).ExecuteUpdateAsync(s => s.SetProperty(p => p.Equipped, false));
        }
        owned.Equipped = on;
        await db.SaveChangesAsync();
    }

    /// <summary>CSS classes for &lt;html&gt;: worn owl items and theme.</summary>
    public async Task<string> CosmeticClassesAsync(int userId)
    {
        var on = await db.Purchases.Where(p => p.UserId == userId && p.Equipped).Select(p => p.ItemKey).ToListAsync();
        return string.Join(' ', on.Select(k => Shop.FirstOrDefault(s => s.Key == k)?.Kind == "theme" ? $"theme-{k}" : $"owl-wear-{k}"));
    }
}
