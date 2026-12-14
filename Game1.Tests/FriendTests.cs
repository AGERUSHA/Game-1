using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

public class FriendTests
{
    [Fact]
    public async Task A_request_becomes_a_friendship_and_a_crossed_request_accepts_it()
    {
        using var t = new TestDb();
        var a = t.AddUser("a@x.kz"); var b = t.AddUser("b@x.kz");
        var svc = new FriendService(t.Db, new Notifier(t.Db));

        Assert.Null(await svc.RequestAsync(a.Id, b.Id));
        Assert.Equal("exists", await svc.RequestAsync(a.Id, b.Id));
        Assert.False(await svc.AreFriendsAsync(a.Id, b.Id));
        Assert.True(await t.Db.Notifications.AnyAsync(n => n.UserId == b.Id && n.Kind == "friend"));

        Assert.Null(await svc.RequestAsync(b.Id, a.Id));   // b asks back: that accepts a's request
        Assert.True(await svc.AreFriendsAsync(a.Id, b.Id));
        Assert.Single((await svc.OverviewAsync(a.Id)).Friends);
        Assert.Equal(1, await t.Db.Friendships.CountAsync());
    }

    [Fact]
    public async Task A_block_drops_the_friendship_and_stops_requests_invites_and_likes()
    {
        using var t = new TestDb();
        var a = t.AddUser("a@x.kz"); var b = t.AddUser("b@x.kz");
        var svc = new FriendService(t.Db, new Notifier(t.Db));
        await svc.RequestAsync(a.Id, b.Id);
        var row = (await svc.OverviewAsync(b.Id)).Incoming.Single();
        Assert.Null(await svc.AcceptAsync(b.Id, row.RowId));
        Assert.Null((await svc.ToggleLikeAsync(a.Id, b.Id)).Error);

        Assert.Null(await svc.BlockAsync(b.Id, a.Id));
        Assert.False(await svc.AreFriendsAsync(a.Id, b.Id));
        Assert.True(await svc.AnyBlockAsync(a.Id, [b.Id]));
        Assert.Equal("blocked", await svc.RequestAsync(a.Id, b.Id));
        Assert.Equal("friend", await svc.InviteAsync(a.Id, b.Id, "ABCD", "spy"));
        Assert.Equal("friend", (await svc.ToggleLikeAsync(a.Id, b.Id)).Error);
        Assert.DoesNotContain(await svc.SearchAsync(a.Id, "b@x"), r => r.Person.Id == b.Id);   // the blocked side can't find the blocker

        Assert.Null(await svc.UnblockAsync(b.Id, a.Id));
        Assert.Null(await svc.RequestAsync(a.Id, b.Id));
    }

    [Fact]
    public async Task Only_the_receiver_can_accept_and_self_requests_are_refused()
    {
        using var t = new TestDb();
        var a = t.AddUser("a@x.kz"); var b = t.AddUser("b@x.kz"); var c = t.AddUser("c@x.kz");
        var svc = new FriendService(t.Db, new Notifier(t.Db));
        Assert.Equal("self", await svc.RequestAsync(a.Id, a.Id));
        await svc.RequestAsync(a.Id, b.Id);
        var id = (await svc.OverviewAsync(b.Id)).Incoming.Single().RowId;
        Assert.Equal("unknown", await svc.AcceptAsync(a.Id, id));
        Assert.Equal("unknown", await svc.AcceptAsync(c.Id, id));
        Assert.Null(await svc.AcceptAsync(b.Id, id));
    }

    [Fact]
    public async Task A_muted_category_is_not_delivered_but_account_messages_are()
    {
        using var t = new TestDb();
        var a = t.AddUser("a@x.kz");
        a.NotifyOff = "friends,grades";
        await t.Db.SaveChangesAsync();
        var n = new Notifier(t.Db);
        await n.NotifyAsync(a.Id, "friend", new { text = "request", from = "X" });
        await n.NotifyAsync(a.Id, "graded", new { title = "Lab" });
        await n.NotifyAsync(a.Id, "level", new { level = 3 });
        await n.NotifyAsync(a.Id, "approved", new { });
        Assert.Equal(["approved", "level"], await t.Db.Notifications.Where(x => x.UserId == a.Id).Select(x => x.Kind).OrderBy(k => k).ToListAsync());
    }
}
