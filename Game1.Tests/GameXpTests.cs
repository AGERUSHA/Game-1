using Game1.Data;
using Game1.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Game1.Services;

namespace Game1.Tests;

/// <summary>Levels, play modes and the daily cap of game XP (GAMES_HEROES_PROMPT.md §5.3).</summary>
public class GameXpTests
{
    private static GameXp.Input Round(int difficulty, string mode = "easy", int @base = 100, int maxXp = 100, bool win = true,
        bool god = false, int plays = 1, int xpToday = 0, bool bonusGiven = true) =>
        new(@base, maxXp, difficulty, mode, win, god, plays, xpToday, 300, bonusGiven);

    [Theory]
    [InlineData(1, 40, 10)]
    [InlineData(2, 80, 25)]
    [InlineData(3, 140, 50)]
    [InlineData(4, 220, 100)]
    public void Full_easy_win_pays_the_level_cap_plus_the_win_bonus_within_the_daily_cap(int level, int cap, int win)
    {
        var r = GameXp.Compute(Round(level));
        // 👑 220 + 100 = 320 is more than one day's cap of 300
        Assert.Equal(Math.Min(cap + win, 300), r.Total);
        Assert.Equal(cap + win > 300, r.Capped);
    }

    [Theory]
    [InlineData("easy", 80)]
    [InlineData("normal", 120)]
    [InlineData("hard", 160)]
    public void Mode_multiplies_the_level_xp_but_not_the_win_bonus(string mode, int levelXp)
    {
        var r = GameXp.Compute(Round(2, mode));
        Assert.Equal(levelXp + 25, r.Total);
    }

    [Fact]
    public void Share_of_the_base_scales_the_level_xp()
    {
        // half the round's points in a ⭐ game: 40 XP, no win bonus for a loss
        var r = GameXp.Compute(Round(2, @base: 45, maxXp: 90, win: false));
        Assert.Equal(40, r.Total);
    }

    [Fact]
    public void A_win_that_earned_nothing_pays_nothing()
    {
        var r = GameXp.Compute(Round(4, @base: 0, bonusGiven: false));
        Assert.Equal(0, r.Total);
        Assert.False(r.HardBonus);
    }

    [Theory]
    [InlineData(3, 1.0)]
    [InlineData(4, .5)]
    [InlineData(5, .5)]
    [InlineData(6, .2)]
    public void Repeats_of_the_same_game_pay_less(int plays, double factor)
    {
        var r = GameXp.Compute(Round(1, plays: plays));
        Assert.Equal((int)Math.Round(50 * factor), r.Total);
    }

    [Fact]
    public void Game_of_the_day_doubles()
    {
        Assert.Equal(100, GameXp.Compute(Round(1, god: true)).Total);
    }

    [Fact]
    public void The_daily_cap_is_never_exceeded_without_the_hard_bonus()
    {
        var r = GameXp.Compute(Round(4, "hard", xpToday: 250));
        Assert.Equal(50, r.Total);
        Assert.True(r.Capped);
        Assert.False(r.HardBonus);
    }

    [Fact]
    public void First_hard_win_of_the_day_adds_fifty_above_the_cap()
    {
        var r = GameXp.Compute(Round(3, xpToday: 300, bonusGiven: false));
        Assert.True(r.Capped);
        Assert.True(r.HardBonus);
        Assert.Equal(GameXp.HardWinBonus, r.Total);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Easy_and_medium_games_never_get_the_hard_bonus(int level)
    {
        Assert.False(GameXp.Compute(Round(level, bonusGiven: false)).HardBonus);
    }

    [Fact]
    public void Lost_hard_round_gets_no_bonus()
    {
        Assert.False(GameXp.Compute(Round(4, win: false, bonusGiven: false)).HardBonus);
    }

    [Theory]
    [InlineData("topic-all,lvl-hard", "hard")]
    [InlineData("lvl-normal", "normal")]
    [InlineData("daily", "easy")]
    [InlineData(null, "easy")]
    [InlineData("lvl-insane", "easy")]
    public void Mode_is_read_from_the_round_options(string? options, string mode)
    {
        Assert.Equal(mode, GameXp.ModeOf(options));
    }

    // ------------------------------------------------------------------ through GameService and the database

    [Fact]
    public async Task Hard_bonus_is_given_once_a_day_and_does_not_eat_the_cap()
    {
        using var t = new TestDb();
        var u = t.AddUser("xp@test.kz");
        var svc = Rounds.Service(t.Db);

        // sqldet is 👑 (level 4, MaxXp 200): a full win in easy mode pays 220 + 100, capped at 300, +50 above the cap
        var first = await Rounds.PlayAsync(t.Db, svc, u.Id, "sqldet", 200, win: true);
        Assert.Equal(350, first.Total);

        // the second 👑 win: the cap is already full and the bonus was given — nothing more today
        var second = await Rounds.PlayAsync(t.Db, svc, u.Id, "regex", 100, win: true);
        Assert.Equal(0, second.Total);
    }

    [Fact]
    public async Task Hard_bonus_still_leaves_the_whole_cap_for_other_games()
    {
        using var t = new TestDb();
        var u = t.AddUser("xp2@test.kz");
        var svc = Rounds.Service(t.Db);

        // 🔥 output: a win at a tenth of the points = 14 + 50 win + 50 bonus
        var first = await Rounds.PlayAsync(t.Db, svc, u.Id, "output", 10, win: true);
        Assert.Equal(114, first.Total);
        // 🌱 blitz afterwards: the bonus doesn't count towards the cap, so 300 − 64 = 236 room is left
        var blitz = await Rounds.PlayAsync(t.Db, svc, u.Id, "blitz", 60, win: true);
        Assert.Equal(50, blitz.Total);
        Assert.False(blitz.Capped);
    }

    [Fact]
    public void Suggest_harder_after_four_three_star_wins_in_five()
    {
        var recent = Enumerable.Range(0, 5).Select(i => new GameSession { Win = i != 2, Stars = 3 }).ToList();
        Assert.Equal("harder", GameService.Suggest(recent));
    }

    [Fact]
    public void Suggest_easier_after_three_losses_in_a_row()
    {
        var recent = new List<GameSession> { new() { Win = false }, new() { Win = false }, new() { Win = false }, new() { Win = true, Stars = 3 } };
        Assert.Equal("easier", GameService.Suggest(recent));
        Assert.Null(GameService.Suggest([new() { Win = true, Stars = 2 }]));
    }
}

/// <summary>Plays a game round through the real GameService: started half an hour ago, so it is never "too fast".</summary>
internal static class Rounds
{
    public static GameService Service(AppDbContext db)
    {
        var notifier = new Notifier(db);
        var progression = new Progression(db, notifier);
        var L = new LangService(TestDb.As(null));
        return new GameService(db, progression, new GameCatalog(L), L, new StudyStore(db, progression), NullLogger<GameService>.Instance, new WalletService(db, L));
    }

    public static async Task<GameService.FinishResult> PlayAsync(AppDbContext db, GameService svc, int userId, string game, int @base, bool win, string mode = "")
    {
        var s = (await svc.StartAsync(userId, game, mode))!;
        s.StartedAt = DateTime.UtcNow.AddMinutes(-30);
        s.IsGameOfDay = false;   // the game of the day changes daily; the tests check the rest of the rules
        await db.SaveChangesAsync();
        var r = await svc.FinishAsync(userId, new(s.Id, 100, 3, win, false, @base, null, "test"));
        Assert.True(r.Ok, r.Error);
        return r;
    }
}
