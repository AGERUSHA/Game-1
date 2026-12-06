using Game1.Data;
using Game1.Hubs;
using Game1.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Tournaments of 1-on-1 party matches: registration, seeding by Glicko-2 rating, play-off bracket with byes or round robin,
/// a room per match, automatic advance when a match ends, technical loss for a no-show, prizes and notifications.
/// The bracket page listens to "bracket" events of GameHub and refreshes live.
/// </summary>
public class TournamentService(AppDbContext db, Notifier notifier, Progression progression, IHubContext<GameHub> hub)
{
    // ------------------------------------------------------------------ pure bracket math (tested)

    /// <summary>Standard seeding order for a bracket of <paramref name="size"/> (power of two): 1 v 16, 8 v 9, …</summary>
    public static int[] SeedOrder(int size)
    {
        var order = new List<int> { 1 };
        while (order.Count < size)
        {
            var n = order.Count * 2 + 1;
            order = order.SelectMany(s => new[] { s, n - s }).ToList();
        }
        return [.. order];
    }

    /// <summary>First-round pairs of a play-off for seeds 1..n (null = bye). Byes go to the best seeds.</summary>
    public static List<(int? A, int? B)> FirstRound(int n)
    {
        var size = 1;
        while (size < n) size *= 2;
        var order = SeedOrder(Math.Max(2, size));
        var pairs = new List<(int?, int?)>();
        for (var i = 0; i < order.Length; i += 2)
            pairs.Add((order[i] <= n ? order[i] : null, order[i + 1] <= n ? order[i + 1] : null));
        return pairs;
    }

    /// <summary>Round robin rounds (circle method) for n players: list of rounds, each a list of pairs (null = rest).</summary>
    public static List<List<(int? A, int? B)>> RoundRobin(int n)
    {
        var ids = Enumerable.Range(1, n).Select(i => (int?)i).ToList();
        if (ids.Count % 2 == 1) ids.Add(null);
        var rounds = new List<List<(int?, int?)>>();
        for (var r = 0; r < ids.Count - 1; r++)
        {
            var round = new List<(int?, int?)>();
            for (var i = 0; i < ids.Count / 2; i++) round.Add((ids[i], ids[ids.Count - 1 - i]));
            rounds.Add(round);
            var last = ids[^1];
            ids.RemoveAt(ids.Count - 1);
            ids.Insert(1, last);
        }
        return rounds;
    }

    // ------------------------------------------------------------------ lifecycle

    public async Task<(bool Ok, string? Error)> JoinAsync(Tournament t, User u)
    {
        if (t.Status != "registration") return (false, "closed");
        if (u.Role != "student") return (false, "role");
        if (!await db.Enrollments.AnyAsync(e => e.UserId == u.Id && e.CourseId == t.CourseId)) return (false, "course");
        if (t.GroupId != null && u.GroupId != t.GroupId) return (false, "group");
        if (await db.TournamentEntries.AnyAsync(e => e.TournamentId == t.Id && e.UserId == u.Id)) return (true, null);
        if (await db.TournamentEntries.CountAsync(e => e.TournamentId == t.Id) >= t.MaxPlayers) return (false, "full");
        db.TournamentEntries.Add(new TournamentEntry { TournamentId = t.Id, UserId = u.Id });
        await db.SaveChangesAsync();
        await PushAsync(t.Id);
        return (true, null);
    }

    /// <summary>Closes registration, seeds by rating and builds the bracket.</summary>
    public async Task<(bool Ok, string? Error)> StartAsync(Tournament t)
    {
        if (t.Status != "registration") return (false, "started");
        var entries = await db.TournamentEntries.Where(e => e.TournamentId == t.Id).ToListAsync();
        if (entries.Count < 2) return (false, "few");
        var ids = entries.Select(e => e.UserId).ToList();
        var ratings = await db.PlayerRatings.Where(r => ids.Contains(r.UserId) && r.Mode == "party").ToDictionaryAsync(r => r.UserId, r => r.Rating);
        var seeded = entries.OrderByDescending(e => ratings.GetValueOrDefault(e.UserId, Glicko2.DefaultRating)).ThenBy(e => e.JoinedAt).ToList();
        for (var i = 0; i < seeded.Count; i++) seeded[i].Seed = i + 1;
        int? Seed(int? s) => s is int x ? seeded[x - 1].UserId : null;

        if (t.Format == "round")
        {
            var rounds = RoundRobin(seeded.Count);
            for (var r = 0; r < rounds.Count; r++)
                for (var i = 0; i < rounds[r].Count; i++)
                {
                    var (a, b) = rounds[r][i];
                    if (a == null || b == null) continue;
                    db.TournamentMatches.Add(new TournamentMatch { TournamentId = t.Id, Round = r + 1, Slot = i, PlayerA = Seed(a), PlayerB = Seed(b), Status = "ready", ReadyAt = DateTime.UtcNow });
                }
        }
        else
        {
            var first = FirstRound(seeded.Count);
            var totalRounds = (int)Math.Ceiling(Math.Log2(Math.Max(2, first.Count * 2)));
            for (var i = 0; i < first.Count; i++)
                db.TournamentMatches.Add(new TournamentMatch { TournamentId = t.Id, Round = 1, Slot = i, PlayerA = Seed(first[i].A), PlayerB = Seed(first[i].B) });
            for (int r = 2, slots = first.Count / 2; slots >= 1; r++, slots /= 2)
                for (var i = 0; i < slots; i++) db.TournamentMatches.Add(new TournamentMatch { TournamentId = t.Id, Round = r, Slot = i });
        }
        t.Status = "running";
        await db.SaveChangesAsync();
        await ResolveAsync(t.Id);
        foreach (var e in entries)
            await notifier.NotifyAsync(e.UserId, "tournament", new { title = t.Title, text = "start" }, $"/Tournaments/{t.Id}", $"tour:{t.Id}:start");
        return (true, null);
    }

    /// <summary>Byes advance, finished pairs fill the next round, ready matches are announced, the final ends the tournament.</summary>
    public async Task ResolveAsync(int tournamentId)
    {
        var t = await db.Tournaments.Include(x => x.Matches).FirstAsync(x => x.Id == tournamentId);
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var m in t.Matches.Where(m => m.Status is "waiting" or "ready").OrderBy(m => m.Round).ThenBy(m => m.Slot))
            {
                if (t.Format == "single")
                {
                    if (m.Round > 1)
                    {
                        var feedA = t.Matches.FirstOrDefault(x => x.Round == m.Round - 1 && x.Slot == m.Slot * 2);
                        var feedB = t.Matches.FirstOrDefault(x => x.Round == m.Round - 1 && x.Slot == m.Slot * 2 + 1);
                        if (feedA?.Status == "done" && m.PlayerA == null && feedA.WinnerId != null) { m.PlayerA = feedA.WinnerId; changed = true; }
                        if (feedB?.Status == "done" && m.PlayerB == null && feedB.WinnerId != null) { m.PlayerB = feedB.WinnerId; changed = true; }
                        var aDone = feedA == null || feedA.Status == "done";
                        var bDone = feedB == null || feedB.Status == "done";
                        if (aDone && bDone && (m.PlayerA == null) != (m.PlayerB == null))
                        {
                            m.WinnerId = m.PlayerA ?? m.PlayerB; m.Status = "done"; m.FinishedAt = DateTime.UtcNow; changed = true; continue;
                        }
                    }
                    else if ((m.PlayerA == null) != (m.PlayerB == null))
                    {
                        m.WinnerId = m.PlayerA ?? m.PlayerB; m.Status = "done"; m.FinishedAt = DateTime.UtcNow; changed = true; continue;
                    }
                }
                if (m.Status == "waiting" && m.PlayerA != null && m.PlayerB != null)
                {
                    m.Status = "ready"; m.ReadyAt = DateTime.UtcNow; changed = true;
                    foreach (var p in new[] { m.PlayerA.Value, m.PlayerB.Value })
                        await notifier.NotifyAsync(p, "tournament", new { title = t.Title, text = "match" }, $"/Tournaments/{t.Id}", $"tour:{t.Id}:m{m.Id}");
                }
            }
        }

        var finished = t.Format == "single"
            ? t.Matches.Where(m => m.Round == t.Matches.Max(x => x.Round)).All(m => m.Status == "done")
            : t.Matches.All(m => m.Status == "done");
        if (t.Status == "running" && t.Matches.Count > 0 && finished) await FinishAsync(t);
        await db.SaveChangesAsync();
        await PushAsync(t.Id);
    }

    private async Task FinishAsync(Tournament t)
    {
        int? winner;
        if (t.Format == "single") winner = t.Matches.OrderByDescending(m => m.Round).First().WinnerId;
        else
        {
            var wins = t.Matches.Where(m => m.WinnerId != null).GroupBy(m => m.WinnerId!.Value).ToDictionary(g => g.Key, g => g.Count());
            winner = wins.Count == 0 ? null : wins.OrderByDescending(w => w.Value).First().Key;
            foreach (var e in await db.TournamentEntries.Where(e => e.TournamentId == t.Id).ToListAsync()) e.Points = wins.GetValueOrDefault(e.UserId);
        }
        t.Status = "finished"; t.FinishedAt = DateTime.UtcNow; t.WinnerId = winner;
        var players = await db.TournamentEntries.Where(e => e.TournamentId == t.Id).Select(e => e.UserId).ToListAsync();
        foreach (var p in players)
        {
            var prize = p == winner ? t.PrizeXp : t.PrizeXp / 5;
            if (prize > 0) await progression.AwardAsync(p, prize, "party", t.Title, $"tour:{t.Id}");
            await notifier.NotifyAsync(p, "tournament", new { title = t.Title, text = p == winner ? "won" : "over" }, $"/Tournaments/{t.Id}", $"tour:{t.Id}:end");
        }
    }

    /// <summary>A finished room reports its winner(s); a draw goes to the better seed.</summary>
    public async Task ReportAsync(int matchId, int partyMatchId, List<int> winners)
    {
        var m = await db.TournamentMatches.Include(x => x.Tournament).ThenInclude(t => t.Entries).FirstOrDefaultAsync(x => x.Id == matchId);
        if (m == null || m.Status == "done") return;
        int? w = winners.Count == 1 ? winners[0]
            : m.Tournament.Entries.Where(e => e.UserId == m.PlayerA || e.UserId == m.PlayerB).OrderBy(e => e.Seed).Select(e => (int?)e.UserId).FirstOrDefault();
        m.WinnerId = w; m.Status = "done"; m.PartyMatchId = partyMatchId; m.FinishedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await ResolveAsync(m.TournamentId);
    }

    /// <summary>
    /// Technical loss: the match was ready longer than the no-show time and only one player came to its room
    /// (or nobody — then the better seed advances). Checked when anyone opens the bracket.
    /// </summary>
    public async Task ForfeitsAsync(Tournament t, Func<string?, IReadOnlyCollection<int>> present)
    {
        var due = DateTime.UtcNow.AddMinutes(-t.NoShowMinutes);
        var any = false;
        foreach (var m in t.Matches.Where(m => m.Status is "ready" or "live" && m.ReadyAt < due && m.PlayerA != null && m.PlayerB != null))
        {
            var here = present(m.RoomCode);
            if (m.Status == "live" && here.Count >= 2) continue;   // they are playing
            var a = here.Contains(m.PlayerA!.Value); var b = here.Contains(m.PlayerB!.Value);
            if (a && b) continue;
            m.WinnerId = a ? m.PlayerA : b ? m.PlayerB
                : t.Entries.Where(e => e.UserId == m.PlayerA || e.UserId == m.PlayerB).OrderBy(e => e.Seed).Select(e => (int?)e.UserId).FirstOrDefault();
            m.Forfeit = true; m.Status = "done"; m.FinishedAt = DateTime.UtcNow;
            any = true;
        }
        if (any) { await db.SaveChangesAsync(); await ResolveAsync(t.Id); }
    }

    public Task PushAsync(int tournamentId) => hub.Clients.Group("tour:" + tournamentId).SendAsync("bracket", tournamentId);
}
