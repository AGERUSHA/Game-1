using Game1.Models;
using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

public class ChestTests
{
    [Fact]
    public void Rolls_cover_every_rarity_within_its_range()
    {
        Assert.Equal(100, WalletService.Chests.Sum(c => c.Weight));
        Assert.Equal(("common", 10), WalletService.RollChest(0, 0));
        Assert.Equal(("common", 20), WalletService.RollChest(69, 0.9999));
        Assert.Equal("rare", WalletService.RollChest(70, 0.5).Rarity);
        Assert.Equal("epic", WalletService.RollChest(92, 0.5).Rarity);
        Assert.Equal(("legendary", 120), WalletService.RollChest(99, 0.99));
        for (var r = 0; r < 100; r++)
            foreach (var a in new[] { 0.0, 0.37, 0.9999 })
            {
                var (rarity, coins) = WalletService.RollChest(r, a);
                var c = WalletService.Chests.Single(x => x.Rarity == rarity);
                Assert.InRange(coins, c.Min, c.Max);
            }
    }

    [Fact]
    public async Task The_chest_needs_a_game_today_and_opens_once()
    {
        using var t = new TestDb();
        var u = t.AddUser("a@x.kz");
        var wallet = new WalletService(t.Db, new LangService(TestDb.As(u)));
        Assert.Equal("play", (await wallet.OpenChestAsync(u.Id)).Error);

        t.Db.GameSessions.Add(new GameSession { UserId = u.Id, GameId = "kodl", StartedAt = DateTime.UtcNow.AddMinutes(-3), FinishedAt = DateTime.UtcNow });
        await t.Db.SaveChangesAsync();
        Assert.Equal("ready", (await wallet.ChestStateAsync(u.Id)).State);
        var (error, _, coins) = await wallet.OpenChestAsync(u.Id);
        Assert.Null(error);
        Assert.InRange(coins, 10, 120);
        Assert.Equal("opened", (await wallet.OpenChestAsync(u.Id)).Error);
        Assert.Equal(coins, await wallet.BalanceAsync(u.Id));
        Assert.Equal("opened", (await wallet.ChestStateAsync(u.Id)).State);
    }
}
