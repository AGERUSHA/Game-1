using Game1.Models;
using Game1.Services;

namespace Game1.Tests;

/// <summary>Island life: Stars come only from won match-3 rounds, purchases can't overspend or repeat.</summary>
public class IslandTests
{
    private static IslandService Service(TestDb t)
    {
        var progression = new Progression(t.Db, new Notifier(t.Db));
        var L = new LangService(TestDb.As(null));
        return new IslandService(t.Db, progression, L, new WalletService(t.Db, L));
    }

    private static void Won(TestDb t, int userId, int stars, int count = 1, string game = "match3", string? flag = null, DateTime? at = null)
    {
        for (var i = 0; i < count; i++)
            t.Db.GameSessions.Add(new GameSession { UserId = userId, GameId = game, Win = true, Stars = stars, Flag = flag, StartedAt = (at ?? DateTime.UtcNow).AddMinutes(-3), FinishedAt = at ?? DateTime.UtcNow });
        t.Db.SaveChanges();
    }

    [Fact]
    public async Task Stars_come_only_from_clean_match3_wins_with_a_daily_cap()
    {
        using var t = new TestDb();
        var u = t.AddUser("isl1@test.kz");
        var svc = Service(t);
        Won(t, u.Id, 3, count: 7);                        // 21 today → capped at 15
        Won(t, u.Id, 3, game: "blitz");                   // other games: their stars come from the client, not counted
        Won(t, u.Id, 3, flag: "replay");                  // rejected rounds don't count
        Won(t, u.Id, 2, at: DateTime.UtcNow.AddDays(-2)); // an earlier day counts on its own
        var s = await svc.StateAsync(u.Id);
        Assert.Equal(IslandService.DailyStars + 2, s.Earned);
        Assert.Equal(IslandService.DailyStars, s.EarnedToday);
        Assert.Equal(s.Earned, s.Balance);
    }

    [Fact]
    public async Task Restoring_spends_stars_in_order_and_never_below_zero()
    {
        using var t = new TestDb();
        var u = t.AddUser("isl2@test.kz");
        var svc = Service(t);
        Assert.Equal("stars", (await svc.RestoreAsync(u.Id, "house")).Error);   // nothing earned yet
        Won(t, u.Id, 3);                                                         // 3 stars

        var first = await svc.RestoreAsync(u.Id, "house");                        // 1 star
        Assert.True(first.Ok);
        Assert.Equal(1, first.Stage);
        Assert.Equal(2, first.Balance);
        Assert.True(first.Xp > 0);
        Assert.Equal("locked", (await svc.RestoreAsync(u.Id, "garden")).Error);  // the garden opens at house stage 2

        Assert.True((await svc.RestoreAsync(u.Id, "house")).Ok);                 // 2 stars → 0 left
        Assert.Equal("stars", (await svc.RestoreAsync(u.Id, "house")).Error);    // stage 3 costs 2, balance 0
        Assert.Equal("unknown", (await svc.RestoreAsync(u.Id, "moon")).Error);

        var s = await svc.StateAsync(u.Id);
        Assert.Equal(0, s.Balance);
        Assert.True(s.Places.Single(p => p.Info.Id == "garden").Unlocked);
        Assert.Equal(2, t.Db.IslandSteps.Count(x => x.UserId == u.Id));
    }

    [Fact]
    public async Task A_finished_place_pays_its_bonus_once_and_can_not_be_bought_again()
    {
        using var t = new TestDb();
        var u = t.AddUser("isl3@test.kz");
        var svc = Service(t);
        Won(t, u.Id, 3, count: 3);   // 9 stars, the house costs 8
        IslandService.RestoreResult r = null!;
        for (var i = 0; i < 4; i++) r = await svc.RestoreAsync(u.Id, "house");
        Assert.True(r.LocationDone);
        Assert.Equal(IslandService.StepXp + IslandService.LocationXp, r.Xp);
        Assert.Equal("done", (await svc.RestoreAsync(u.Id, "house")).Error);
        Assert.Equal(1, (await svc.StateAsync(u.Id)).Balance);
    }

    [Fact]
    public void The_whole_island_is_reachable_and_every_place_has_art_for_each_stage()
    {
        Assert.Equal(48, IslandService.TotalCost);
        Assert.All(IslandService.Locations, l => Assert.Equal(l.Steps.Length + 1, l.Art.Length));
        Assert.Equal(6, IslandService.Locations.Select(l => l.Id).Distinct().Count());
    }
}
