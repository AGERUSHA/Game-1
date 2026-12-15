using Game1.Data;
using Game1.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Live "online" dots in friends lists: when someone comes online their friends get a "presence" message over
/// GameHub right away; every 30 seconds users who left are swept out and their friends see them go offline.
/// </summary>
public class PresenceFeed(IServiceScopeFactory scopes, IHubContext<GameHub> hub, ILogger<PresenceFeed> log) : BackgroundService
{
    /// <summary>Sends the new status to the user's accepted friends (never throws: presence is best effort).</summary>
    public async Task AnnounceAsync(int userId, bool online)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var friends = await db.Friendships.AsNoTracking()
                .Where(f => f.Status == "accepted" && (f.UserId == userId || f.FriendId == userId))
                .Select(f => f.UserId == userId ? f.FriendId : f.UserId).ToListAsync();
            if (friends.Count > 0)
                await hub.Clients.Users(friends.Select(id => id.ToString()).ToList()).SendAsync("presence", userId, online);
        }
        catch (Exception e) { log.LogWarning(e, "Presence update for user {Id} failed", userId); }
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(30), stop); } catch (OperationCanceledException) { return; }
            foreach (var id in Presence.Expire()) await AnnounceAsync(id, false);
        }
    }
}
