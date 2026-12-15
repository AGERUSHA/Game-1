using Game1.Models;
using Game1.Services;

namespace Game1.Tests;

/// <summary>Digital world: Coins are paid once per reward, purchases can't overspend, the cup counts the first tries only.</summary>
public class WorldTests
{
    private static (WalletService Wallet, WorldService World) Services(TestDb t)
    {
        var L = new LangService(TestDb.As(null));
        var wallet = new WalletService(t.Db, L);
        return (wallet, new WorldService(t.Db, wallet, L));
    }

    [Fact]
    public async Task A_reward_is_paid_once_per_ref_key()
    {
        using var t = new TestDb();
        var u = t.AddUser("w1@test.kz");
        var (wallet, _) = Services(t);
        Assert.Equal(20, await wallet.EarnAsync(u.Id, 20, "game", "match3", "game:1"));
        Assert.Equal(0, await wallet.EarnAsync(u.Id, 20, "game", "match3", "game:1"));   // the same round again
        Assert.Equal(0, await wallet.EarnAsync(u.Id, -5, "game", "match3", "game:2"));   // earning is never negative
        Assert.Equal(20, await wallet.BalanceAsync(u.Id));
    }

    [Fact]
    public async Task Round_coins_need_a_win_and_stop_at_the_daily_cap()
    {
        using var t = new TestDb();
        var u = t.AddUser("w2@test.kz");
        var (wallet, _) = Services(t);
        Assert.Equal(0, await wallet.RewardRoundAsync(u.Id, 1, "blitz", false, 0));
        var total = 0;
        for (var i = 2; i < 20; i++) total += await wallet.RewardRoundAsync(u.Id, i, "blitz", true, 3);   // 20 each
        Assert.Equal(WalletService.GameDailyCap, total);
    }

    [Fact]
    public async Task Buying_checks_the_balance_and_owns_an_item_once()
    {
        using var t = new TestDb();
        var u = t.AddUser("w3@test.kz");
        var (wallet, _) = Services(t);
        Assert.Equal("coins", await wallet.BuyAsync(u.Id, "pet-cat"));
        await wallet.EarnAsync(u.Id, 100, "mission", "m", "mission:x");
        Assert.Null(await wallet.BuyAsync(u.Id, "pet-cat"));                  // 60
        Assert.Equal("owned", await wallet.BuyAsync(u.Id, "pet-cat"));
        Assert.Equal("coins", await wallet.BuyAsync(u.Id, "pet-fox"));        // 150 > 40 left
        Assert.Equal("unknown", await wallet.BuyAsync(u.Id, "pet-unicorn"));
        Assert.Equal(40, await wallet.BalanceAsync(u.Id));
        Assert.Equal("pet-cat", (await wallet.LookAsync(u.Id)).Pet?.Key);     // a bought pet is worn right away
    }

    [Fact]
    public async Task Only_one_pet_is_worn_at_a_time()
    {
        using var t = new TestDb();
        var u = t.AddUser("w4@test.kz");
        var (wallet, _) = Services(t);
        await wallet.EarnAsync(u.Id, 1000, "admin", "seed", "seed");
        await wallet.BuyAsync(u.Id, "pet-cat");
        await wallet.BuyAsync(u.Id, "pet-fox");
        await wallet.BuyAsync(u.Id, "decor-palm");
        await wallet.BuyAsync(u.Id, "decor-yurt");
        var look = await wallet.LookAsync(u.Id);
        Assert.Equal("pet-fox", look.Pet?.Key);
        Assert.Equal(2, look.Decor.Count);
        await wallet.ToggleAsync(u.Id, "pet-cat");
        Assert.Equal("pet-cat", (await wallet.LookAsync(u.Id)).Pet?.Key);
    }

    [Fact]
    public async Task Admin_corrections_need_a_reason_and_keep_the_balance_non_negative()
    {
        using var t = new TestDb();
        var admin = t.AddUser("adm@test.kz", "admin");
        var u = t.AddUser("w5@test.kz");
        var (wallet, _) = Services(t);
        Assert.Equal("reason", await wallet.AdjustAsync(admin.Id, u.Id, 50, " "));
        Assert.Equal("balance", await wallet.AdjustAsync(admin.Id, u.Id, -10, "fix"));
        Assert.Equal("amount", await wallet.AdjustAsync(admin.Id, u.Id, 0, "fix"));
        Assert.Null(await wallet.AdjustAsync(admin.Id, u.Id, 50, "tournament prize"));
        Assert.Equal(50, await wallet.BalanceAsync(u.Id));
        var line = Assert.Single(await wallet.HistoryAsync(u.Id));
        Assert.Equal(admin.Id, line.ActorId);
        Assert.Equal("tournament prize", line.Reason);
    }

    [Fact]
    public async Task Missions_pay_only_when_done_and_only_once()
    {
        using var t = new TestDb();
        var u = t.AddUser("w6@test.kz");
        var (wallet, world) = Services(t);
        Assert.Equal("not-done", (await world.ClaimAsync(u.Id, "m3")).Error);
        t.Db.GameSessions.Add(new GameSession { UserId = u.Id, GameId = "match3", Win = true, Stars = 2, StartedAt = DateTime.UtcNow.AddMinutes(-3), FinishedAt = DateTime.UtcNow });
        t.Db.SaveChanges();
        Assert.Equal(WorldService.MissionCoins, (await world.ClaimAsync(u.Id, "m3")).Coins);
        Assert.Equal("claimed", (await world.ClaimAsync(u.Id, "m3")).Error);
        Assert.Equal("not-done", (await world.ClaimAsync(u.Id, "all")).Error);
        Assert.Equal(WorldService.MissionCoins, await wallet.BalanceAsync(u.Id));
    }

    [Fact]
    public async Task The_cup_is_the_same_board_for_everybody_and_counts_the_first_three_tries()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.Equal(WorldService.CupSeed(today), WorldService.CupSeed(today));
        Assert.NotEqual(WorldService.CupSeed(today), WorldService.CupSeed(today.AddDays(1)));
        Assert.InRange(WorldService.CupLevel(today), 3, 7);

        using var t = new TestDb();
        var a = t.AddUser("cupa@test.kz");
        var b = t.AddUser("cupb@test.kz");
        var (_, world) = Services(t);
        var mode = Match3.ModeString("normal", WorldService.CupLevel(today), WorldService.CupSeed(today)) + "," + WorldService.CupTag;
        Assert.True(mode.Length <= 30);
        Assert.True(WorldService.IsCupMode(mode));
        void Round(int user, int score, int minutesAgo) => t.Db.GameSessions.Add(new GameSession
        {
            UserId = user, GameId = "match3", Mode = mode, Score = score, Win = true, Stars = 1,
            // inside today whatever the clock says (just after midnight "50 minutes ago" would be yesterday)
            StartedAt = Progression.DayStartUtc(today).AddSeconds(60 - minutesAgo), FinishedAt = Progression.DayStartUtc(today).AddSeconds(61 - minutesAgo),
        });
        Round(a.Id, 1000, 50); Round(a.Id, 1200, 40); Round(a.Id, 900, 30);
        Round(a.Id, 9999, 10);            // a fourth try doesn't count
        Round(b.Id, 1500, 20);
        t.Db.SaveChanges();

        var table = await world.CupTableAsync(today);
        Assert.Equal([b.Id, a.Id], table.Select(r => r.UserId));
        Assert.Equal(1200, table[1].Score);
        Assert.Equal(4, await world.CupTriesUsedAsync(a.Id));
    }

    [Fact]
    public async Task A_cup_try_left_open_at_midnight_still_uses_up_a_try()
    {
        using var t = new TestDb();
        var (_, world) = Services(t);
        var day = Progression.Today.AddDays(-1);
        var start = Progression.DayStartUtc(day);
        var end = Progression.DayStartUtc(day.AddDays(1));
        var mode = Match3.ModeString("normal", WorldService.CupLevel(day), WorldService.CupSeed(day)) + "," + WorldService.CupTag;
        var u = t.AddUser("cupmid@test.kz");
        void Round(int minute, int score, DateTime? finished) => t.Db.GameSessions.Add(new GameSession
        { UserId = u.Id, GameId = "match3", Mode = mode, Score = score, Win = true, Stars = 1, StartedAt = start.AddMinutes(minute), FinishedAt = finished });
        Round(1, 500, start.AddMinutes(2));
        Round(3, 0, null);                      // left open
        Round(5, 0, end.AddMinutes(5));         // finished after midnight
        Round(7, 9000, start.AddMinutes(8));    // a fourth try: must not count
        t.Db.SaveChanges();
        var table = await world.CupTableAsync(day, 3, closedOnly: true);
        Assert.Equal(500, Assert.Single(table).Score);
    }
}
