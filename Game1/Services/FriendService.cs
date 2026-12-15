using System.Collections.Concurrent;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>Who is on the site right now: touched on every signed-in request (Program.cs) and held while a
/// live connection to GameHub is open. Kept in memory; PresenceFeed tells friends when someone comes or goes.</summary>
public static class Presence
{
    private static readonly ConcurrentDictionary<int, DateTime> seen = new();
    private static readonly ConcurrentDictionary<int, int> live = new();
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(3);

    /// <summary>Marks the user as seen; true when they were offline a moment ago.</summary>
    public static bool Touch(int userId)
    {
        var wasOnline = IsOnline(userId);
        seen[userId] = DateTime.UtcNow;
        return !wasOnline;
    }

    public static bool Connect(int userId)
    {
        var wasOnline = IsOnline(userId);
        live.AddOrUpdate(userId, 1, (_, n) => n + 1);
        seen[userId] = DateTime.UtcNow;
        return !wasOnline;
    }

    public static void Disconnect(int userId)
    {
        live.AddOrUpdate(userId, 0, (_, n) => Math.Max(0, n - 1));
        seen[userId] = DateTime.UtcNow;
    }

    public static bool IsOnline(int userId) =>
        (live.TryGetValue(userId, out var n) && n > 0) || (seen.TryGetValue(userId, out var t) && DateTime.UtcNow - t < Window);

    /// <summary>Forgets users who left (no live connection, not seen for the window) and returns them.</summary>
    public static List<int> Expire()
    {
        var gone = new List<int>();
        foreach (var (id, t) in seen)
            if (DateTime.UtcNow - t >= Window && !(live.TryGetValue(id, out var n) && n > 0) && seen.TryRemove(id, out _))
            {
                live.TryRemove(id, out _);
                gone.Add(id);
            }
        return gone;
    }
}

/// <summary>
/// Friends of students: requests, accept / decline, remove, block, search, invites to a party room and visits to
/// a friend's island. A block works both ways: no requests, no invites, no shared party room.
/// </summary>
public class FriendService(AppDbContext db, Notifier notifier)
{
    public const int MaxPending = 30, MaxFriends = 200;

    public record Person(int Id, string Name, string? Group, string? AvatarUrl, bool Online);
    public record Relation(Person Person, string Status, bool Incoming, int RowId);
    public record Overview(List<Person> Friends, List<Relation> Incoming, List<Relation> Outgoing, List<Person> Blocked);

    private static Person P(User u) => new(u.Id, (u.FirstName + " " + u.LastName).Trim(), u.Group, u.AvatarUrl, Presence.IsOnline(u.Id));

    private IQueryable<Friendship> Between(int a, int b) =>
        db.Friendships.Where(f => (f.UserId == a && f.FriendId == b) || (f.UserId == b && f.FriendId == a));

    public Task<bool> AreFriendsAsync(int a, int b) => Between(a, b).AnyAsync(f => f.Status == "accepted");
    public Task<bool> BlockedAsync(int a, int b) => Between(a, b).AnyAsync(f => f.Status == "blocked");

    /// <summary>Everyone in <paramref name="others"/> who blocked <paramref name="me"/> or was blocked by me.</summary>
    public async Task<bool> AnyBlockAsync(int me, IReadOnlyCollection<int> others) =>
        others.Count > 0 && await db.Friendships.AnyAsync(f => f.Status == "blocked"
            && ((f.UserId == me && others.Contains(f.FriendId)) || (f.FriendId == me && others.Contains(f.UserId))));

    public async Task<Overview> OverviewAsync(int me)
    {
        var rows = await db.Friendships.AsNoTracking().Include(f => f.User).Include(f => f.Friend)
            .Where(f => f.UserId == me || f.FriendId == me).ToListAsync();
        User Other(Friendship f) => f.UserId == me ? f.Friend : f.User;
        return new(
            rows.Where(f => f.Status == "accepted").Select(f => P(Other(f))).OrderByDescending(p => p.Online).ThenBy(p => p.Name).ToList(),
            rows.Where(f => f.Status == "pending" && f.FriendId == me).Select(f => new Relation(P(f.User), "pending", true, f.Id)).ToList(),
            rows.Where(f => f.Status == "pending" && f.UserId == me).Select(f => new Relation(P(f.Friend), "pending", false, f.Id)).ToList(),
            rows.Where(f => f.Status == "blocked" && f.UserId == me).Select(f => P(f.Friend)).ToList());
    }

    /// <summary>Students by name, e-mail or group, with how they relate to me ("" = nothing yet).</summary>
    public async Task<List<Relation>> SearchAsync(int me, string? q)
    {
        q = (q ?? "").Trim();
        if (q.Length < 2) return [];
        var users = await db.Users.AsNoTracking()
            .Where(u => u.Id != me && u.Role == "student" && u.Status == "active"
                && ((u.FirstName + " " + u.LastName).Contains(q) || u.Email.Contains(q) || (u.Group != null && u.Group.Contains(q))))
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName).Take(20).ToListAsync();
        var ids = users.Select(u => u.Id).ToList();
        var rows = await db.Friendships.AsNoTracking()
            .Where(f => (f.UserId == me && ids.Contains(f.FriendId)) || (f.FriendId == me && ids.Contains(f.UserId))).ToListAsync();
        return users.Select(u =>
        {
            var f = rows.FirstOrDefault(r => r.UserId == u.Id || r.FriendId == u.Id);
            // someone who blocked me just looks like a stranger I can't add
            var status = f == null ? "" : f.Status == "blocked" ? (f.UserId == me ? "blocked" : "unavailable") : f.Status;
            return new Relation(P(u), status, f != null && f.FriendId == me, f?.Id ?? 0);
        }).Where(r => r.Status != "unavailable").ToList();
    }

    /// <summary>Errors: self, unknown, blocked, exists, limit. A request back to someone who asked me accepts theirs.</summary>
    public async Task<string?> RequestAsync(int me, int other)
    {
        if (me == other) return "self";
        var target = await db.Users.FirstOrDefaultAsync(u => u.Id == other && u.Role == "student" && u.Status == "active");
        if (target == null) return "unknown";
        var existing = await Between(me, other).FirstOrDefaultAsync();
        if (existing != null)
        {
            if (existing.Status == "blocked") return "blocked";
            if (existing.Status == "pending" && existing.FriendId == me) return await AcceptAsync(me, existing.Id);
            return "exists";
        }
        if (await db.Friendships.CountAsync(f => f.UserId == me && f.Status == "pending") >= MaxPending) return "limit";
        if (await db.Friendships.CountAsync(f => (f.UserId == me || f.FriendId == me) && f.Status == "accepted") >= MaxFriends) return "limit";
        db.Friendships.Add(new Friendship { UserId = me, FriendId = other });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return "exists"; }   // the same request twice at once
        var from = await NameAsync(me);
        await notifier.NotifyAsync(other, "friend", new { text = "request", from }, "/Friends");
        return null;
    }

    public async Task<string?> AcceptAsync(int me, int requestId)
    {
        var f = await db.Friendships.FirstOrDefaultAsync(x => x.Id == requestId && x.FriendId == me && x.Status == "pending");
        if (f == null) return "unknown";
        f.Status = "accepted"; f.AcceptedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await notifier.NotifyAsync(f.UserId, "friend", new { text = "accepted", from = await NameAsync(me) }, "/Friends");
        return null;
    }

    /// <summary>Declines a request to me, or takes back my own request.</summary>
    public async Task<string?> DeclineAsync(int me, int requestId) =>
        await db.Friendships.Where(x => x.Id == requestId && x.Status == "pending" && (x.FriendId == me || x.UserId == me)).ExecuteDeleteAsync() > 0 ? null : "unknown";

    public async Task<string?> RemoveAsync(int me, int other) =>
        await Between(me, other).Where(f => f.Status == "accepted").ExecuteDeleteAsync() > 0 ? null : "unknown";

    /// <summary>Blocks a student: any friendship or request between us is dropped.</summary>
    public async Task<string?> BlockAsync(int me, int other)
    {
        if (me == other) return "self";
        if (!await db.Users.AnyAsync(u => u.Id == other)) return "unknown";
        await Between(me, other).Where(f => !(f.Status == "blocked" && f.UserId == other)).ExecuteDeleteAsync();
        if (!await db.Friendships.AnyAsync(f => f.UserId == me && f.FriendId == other))
            db.Friendships.Add(new Friendship { UserId = me, FriendId = other, Status = "blocked" });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> UnblockAsync(int me, int other) =>
        await db.Friendships.Where(f => f.UserId == me && f.FriendId == other && f.Status == "blocked").ExecuteDeleteAsync() > 0 ? null : "unknown";

    /// <summary>Invites a friend into a party room (a notification with the room link). Errors: friend, room.</summary>
    public async Task<string?> InviteAsync(int me, int friend, string code, string game)
    {
        if (!await AreFriendsAsync(me, friend)) return "friend";
        await notifier.NotifyAsync(friend, "friend", new { text = "invite", from = await NameAsync(me), game, code }, $"/Party/Room/{code}", refKey: $"invite:{code}:{me}");
        return null;
    }

    // ---------------------------------------------------------------- island visits

    public async Task<(int Likes, bool LikedByMe)> LikesAsync(int owner, int me) =>
        (await db.IslandLikes.CountAsync(l => l.OwnerId == owner), await db.IslandLikes.AnyAsync(l => l.OwnerId == owner && l.UserId == me));

    /// <summary>Likes a friend's island, or takes the like back. Errors: friend.</summary>
    public async Task<(string? Error, int Likes, bool Liked)> ToggleLikeAsync(int me, int owner)
    {
        if (me == owner || !await AreFriendsAsync(me, owner)) return ("friend", 0, false);
        var like = await db.IslandLikes.FirstOrDefaultAsync(l => l.OwnerId == owner && l.UserId == me);
        if (like != null) db.IslandLikes.Remove(like);
        else db.IslandLikes.Add(new IslandLike { UserId = me, OwnerId = owner });
        try { await db.SaveChangesAsync(); } catch (DbUpdateException) { }
        var (n, mine) = await LikesAsync(owner, me);
        return (null, n, mine);
    }

    private async Task<string> NameAsync(int id) =>
        await db.Users.Where(u => u.Id == id).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync() ?? "";
}
