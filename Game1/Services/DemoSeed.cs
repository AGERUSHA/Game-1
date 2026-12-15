using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Demo students for a presentation: 25 accounts with a few weeks of believable progress (XP, game rounds,
/// Coins, Stars, friendships), so the leaderboards, league and dashboards are not empty.
/// Every demo account has an e-mail on <see cref="Domain"/>: that is the mark used to delete them all again.
/// Demo accounts can't sign in (no password).
/// </summary>
public static class DemoSeed
{
    public const string Domain = "@demo.eduai.local";
    public const int Count = 25;

    private static readonly (string First, string Last)[] Names =
    [
        ("Айгерим", "Касымова"), ("Нурсултан", "Абенов"), ("Дана", "Сейткали"), ("Ерлан", "Жумабаев"), ("Мадина", "Тлеубаева"),
        ("Алихан", "Ермеков"), ("Асель", "Нурланова"), ("Тимур", "Сагинтаев"), ("Камила", "Ахметова"), ("Даурен", "Оспанов"),
        ("Жансая", "Бекова"), ("Арман", "Калиев"), ("Диана", "Ким"), ("Санжар", "Мухамедов"), ("Аружан", "Есенова"),
        ("Бекзат", "Тулегенов"), ("Томирис", "Садыкова"), ("Ильяс", "Рахимов"), ("Алина", "Петрова"), ("Мирас", "Исаев"),
        ("Сабина", "Омарова"), ("Данияр", "Кенжебеков"), ("Карина", "Иванова"), ("Азамат", "Шарипов"), ("Айым", "Муратова"),
    ];

    private static readonly string[] Games = ["kodl", "bughunt", "output", "puzzle", "sqldet", "sort", "robot", "regex", "blitz", "garden", "truefalse", "pairs", "match3"];

    public static Task<int> CountAsync(AppDbContext db) => db.Users.CountAsync(u => u.Email.EndsWith(Domain));

    /// <summary>Creates the demo students (once). Returns how many were added.</summary>
    public static async Task<int> CreateAsync(AppDbContext db, int seed = 2026)
    {
        if (await CountAsync(db) > 0) return 0;
        var rnd = new Random(seed);
        var groups = await db.StudyGroups.OrderBy(g => g.Id).Take(3).ToListAsync();
        var now = DateTime.UtcNow;
        var users = new List<User>();
        for (var i = 0; i < Count; i++)
        {
            var g = groups.Count > 0 ? groups[i % groups.Count] : null;
            users.Add(new User
            {
                FirstName = Names[i].First, LastName = Names[i].Last,
                Email = $"student{i + 1:00}{Domain}", Role = "student", Status = "active", EmailConfirmed = true,
                GroupId = g?.Id, Group = g?.Name ?? (i % 2 == 0 ? "ИС-21" : "ВТ-22"),
                CreatedAt = now.AddDays(-rnd.Next(30, 60)), LastLoginAt = now.AddHours(-rnd.Next(1, 120)),
            });
        }
        db.Users.AddRange(users);
        await db.SaveChangesAsync();

        foreach (var (u, i) in users.Select((u, i) => (u, i)))
        {
            // activity: a few strong students, most average, some quiet — a believable leaderboard
            var activity = i < 4 ? 0.9 : i < 18 ? 0.55 : 0.2;
            var stats = new Dictionary<string, GameStat>();
            for (var d = 27; d >= 0; d--)
            {
                if (rnd.NextDouble() > activity) continue;
                var day = now.Date.AddDays(-d).AddHours(rnd.Next(8, 22)).AddMinutes(rnd.Next(60));
                if (day > now) day = now.AddMinutes(-rnd.Next(5, 120));
                var lessonXp = 10 * rnd.Next(1, 4);
                db.XpEvents.Add(new XpEventEntity { UserId = u.Id, Amount = lessonXp, Kind = "lesson", Title = "Урок", RefKey = $"demo:l:{d}", CreatedAt = day });
                if (rnd.NextDouble() < 0.4)
                    db.XpEvents.Add(new XpEventEntity { UserId = u.Id, Amount = 20 + 5 * rnd.Next(5), Kind = "test", Title = "Тест", RefKey = $"demo:t:{d}", CreatedAt = day.AddMinutes(20) });
                for (var r = rnd.Next(1, 4); r > 0; r--)
                {
                    var game = Games[rnd.Next(Games.Length)];
                    var win = rnd.NextDouble() < 0.45 + activity / 3;
                    var stars = win ? rnd.Next(1, 4) : 0;
                    var xp = win ? 5 + 5 * stars : 2;
                    var secs = rnd.Next(40, 400);
                    var start = day.AddMinutes(30 + r * 7);
                    var s = new GameSession
                    {
                        UserId = u.Id, GameId = game, Mode = game == "match3" ? $"{rnd.Next(1, 12)}" : "normal",
                        StartedAt = start, FinishedAt = start.AddSeconds(secs), DurationSec = secs,
                        Score = win ? rnd.Next(300, 1500) : rnd.Next(50, 300), Stars = stars, Win = win, Perfect = stars == 3 && rnd.NextDouble() < 0.3,
                        Steps = rnd.Next(5, 30), Correct = rnd.Next(3, 20), XpAwarded = xp, ClientVersion = "demo",
                    };
                    db.GameSessions.Add(s);
                    db.XpEvents.Add(new XpEventEntity { UserId = u.Id, Amount = xp, Kind = "game", Title = game, RefKey = $"demo:g:{d}:{r}", CreatedAt = s.FinishedAt.Value });
                    if (win) db.CoinTxs.Add(new CoinTx { UserId = u.Id, Amount = 5 + 5 * stars, Kind = "game", Title = game, RefKey = $"demo:c:{d}:{r}", CreatedAt = s.FinishedAt.Value });
                    if (!stats.TryGetValue(game, out var st)) stats[game] = st = new GameStat { UserId = u.Id, GameId = game };
                    st.Plays++; if (win) st.Wins++;
                    st.BestScore = Math.Max(st.BestScore, s.Score); st.BestStars = Math.Max(st.BestStars, stars);
                    st.TotalXp += xp; st.TotalSeconds += secs; st.LastPlayedAt = s.FinishedAt.Value;
                }
            }
            db.GameStats.AddRange(stats.Values);
        }
        await db.SaveChangesAsync();

        // a few friendships among the demo students
        for (var i = 0; i < Count; i++)
            for (var k = 1; k <= 2; k++)
                db.Friendships.Add(new Friendship { UserId = users[i].Id, FriendId = users[(i + k * 3) % Count].Id, Status = "accepted", AcceptedAt = now.AddDays(-rnd.Next(1, 20)) });
        await db.SaveChangesAsync();
        return users.Count;
    }

    /// <summary>Deletes every demo student and all their data. Returns how many accounts were removed.</summary>
    public static async Task<int> DeleteAsync(AppDbContext db)
    {
        var ids = await db.Users.Where(u => u.Email.EndsWith(Domain)).Select(u => u.Id).ToListAsync();
        foreach (var id in ids) await AccessService.ReleaseUserAsync(db, id);
        return await db.Users.Where(u => ids.Contains(u.Id)).ExecuteDeleteAsync();
    }
}
