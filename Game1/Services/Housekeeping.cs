using Game1.Data;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Background chores, so they don't wait for somebody to open a page:
/// every hour — closes last week's league (Monday), pays finished cups and championships,
/// and deletes game rounds that were started but never finished (they can't be finished after
/// <see cref="GameService.MaxRound"/> anyway and hold no result).
/// The lazy calls in the controllers stay: whatever runs first does the work, the rest see it done.
/// </summary>
public class Housekeeping(IServiceScopeFactory scopes, ILogger<Housekeeping> log) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromHours(1);
    public static readonly TimeSpan Abandoned = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            await RunOnceAsync(stop);
            try { await Task.Delay(Every, stop); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>One pass; every chore is isolated so one failure doesn't skip the others.</summary>
    public async Task RunOnceAsync(CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var sp = scope.ServiceProvider;
        try { await sp.GetRequiredService<Progression>().SettleLeagueAsync(); }
        catch (Exception e) { log.LogError(e, "League settle failed"); }
        try { await sp.GetRequiredService<WorldService>().SettleAsync(); }
        catch (Exception e) { log.LogError(e, "World prizes settle failed"); }
        try
        {
            var n = await CloseAbandonedAsync(sp.GetRequiredService<AppDbContext>(), DateTime.UtcNow, ct);
            if (n > 0) log.LogInformation("Removed {Count} abandoned game rounds", n);
        }
        catch (Exception e) { log.LogError(e, "Abandoned rounds cleanup failed"); }
    }

    public static Task<int> CloseAbandonedAsync(AppDbContext db, DateTime now, CancellationToken ct = default)
    {
        var before = now - Abandoned;
        return db.GameSessions.Where(s => s.FinishedAt == null && s.StartedAt < before).ExecuteDeleteAsync(ct);
    }
}
