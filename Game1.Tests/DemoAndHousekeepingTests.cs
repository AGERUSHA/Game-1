using Game1.Models;
using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

public class DemoAndHousekeepingTests
{
    [Fact]
    public async Task Demo_students_are_created_once_and_deleted_with_all_their_data()
    {
        using var t = new TestDb();
        var real = t.AddUser("real@x.kz");
        Assert.Equal(DemoSeed.Count, await DemoSeed.CreateAsync(t.Db));
        Assert.Equal(0, await DemoSeed.CreateAsync(t.Db));
        Assert.True(await t.Db.XpEvents.CountAsync() > DemoSeed.Count);
        Assert.True(await t.Db.GameSessions.AnyAsync());

        Assert.Equal(DemoSeed.Count, await DemoSeed.DeleteAsync(t.Db));
        Assert.Equal(1, await t.Db.Users.CountAsync());
        Assert.Equal(real.Id, (await t.Db.Users.SingleAsync()).Id);
        Assert.False(await t.Db.GameSessions.AnyAsync());
        Assert.False(await t.Db.Friendships.AnyAsync());
    }

    [Fact]
    public async Task Only_old_unfinished_rounds_are_removed()
    {
        using var t = new TestDb();
        var u = t.AddUser("a@x.kz");
        var now = DateTime.UtcNow;
        t.Db.GameSessions.AddRange(
            new GameSession { UserId = u.Id, GameId = "kodl", StartedAt = now.AddDays(-2) },                                   // abandoned
            new GameSession { UserId = u.Id, GameId = "kodl", StartedAt = now.AddMinutes(-10) },                               // still playing
            new GameSession { UserId = u.Id, GameId = "kodl", StartedAt = now.AddDays(-3), FinishedAt = now.AddDays(-3) });   // a result
        await t.Db.SaveChangesAsync();
        Assert.Equal(1, await Housekeeping.CloseAbandonedAsync(t.Db, now));
        Assert.Equal(2, await t.Db.GameSessions.CountAsync());
    }
}
