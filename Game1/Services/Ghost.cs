using System.Text.Json;
using Game1.Data;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>How a ghost plays: seconds per move and the share of right moves, taken from a real recorded match.</summary>
/// <param name="SourceName">Whose match it copies ("" for the default ghost).</param>
public record GhostProfile(double SecPerMove, double Accuracy, string SourceName);

/// <summary>
/// The "ghost" of a quick duel: when nobody is found in time, the player may race a server bot that copies the pace
/// and accuracy of another student's best recent match on the same course (PartyMatches.Replay). It counts for XP
/// like any duel, never for the rating.
/// </summary>
public static class Ghost
{
    public const int UserId = -1;
    public static readonly GhostProfile Default = new(7, .7, "");

    /// <summary>The ghost from the best recent match of this game and course played by someone else
    /// (never by someone in a block with me); only the first name is shown.</summary>
    public static async Task<GhostProfile> FindAsync(AppDbContext db, string game, int courseId, int me)
    {
        var blocked = (await db.Friendships.AsNoTracking().Where(f => f.Status == "blocked" && (f.UserId == me || f.FriendId == me))
            .Select(f => f.UserId == me ? f.FriendId : f.UserId).ToListAsync()).ToHashSet();
        var recent = await db.PartyMatches.AsNoTracking()
            .Where(m => m.GameId == game && m.CourseId == courseId && m.TournamentMatchId == null)
            .OrderByDescending(m => m.FinishedAt).Take(30).Select(m => new { m.Results, m.Replay }).ToListAsync();
        GhostProfile? best = null; var bestScore = -1;
        foreach (var m in recent)
        {
            var top = PartyResults.Parse(m.Results).FirstOrDefault(r => r.UserId > 0 && r.UserId != me && !blocked.Contains(r.UserId));
            if (top == null || top.Score <= bestScore) continue;
            if (FromReplay(game, m.Replay, top.UserId) is { } p) { best = p with { SourceName = top.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "" }; bestScore = top.Score; }
        }
        return best ?? Default;
    }

    /// <summary>Pace and accuracy of one player in a stored replay (null when there is too little to copy).</summary>
    public static GhostProfile? FromReplay(string game, string? replay, int userId)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(replay) ? "[]" : replay);
            int? start = null; var times = new List<int>(); int right = 0, moves = 0;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var kind = e.GetProperty("kind").GetString();
                var t = e.GetProperty("t").GetInt32();
                var data = e.GetProperty("data");
                if (kind == "phase" && start == null && data.TryGetProperty("phase", out var ph) && ph.GetString() is "race" or "turn") start = t;
                var mine = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("UserId", out var u) && u.TryGetInt32(out var uid) && uid == userId;
                if (!mine) continue;
                if (kind == "step") { moves++; times.Add(t); if (data.GetProperty("ok").GetBoolean()) right++; }
                else if (kind == "pair") { moves++; right++; times.Add(t); }
            }
            if (start == null || times.Count < 2) return null;
            var sec = (times[^1] - start.Value) / 1000.0 / times.Count;
            // Code Run logs every answer; Memory logs only pairs, so its "accuracy" is a memory strength from the pace
            var accuracy = game == "run" ? (double)right / moves : Math.Clamp(1.2 - sec / 20, .35, .9);
            return new GhostProfile(Math.Clamp(sec, 2.5, 15), Math.Clamp(accuracy, .35, .95), "");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }

    public static PartyPlayer Player(GhostProfile p, string lang, int id = UserId) => new()
    {
        UserId = id,
        Ghost = p,
        Name = (p.SourceName == ""
            ? (lang == "kk" ? "Елес" : lang == "en" ? "Ghost" : "Призрак")
            : (lang == "kk" ? $"Елес · {p.SourceName}" : lang == "en" ? $"Ghost · {p.SourceName}" : $"Призрак · {p.SourceName}")) + (id == UserId ? "" : $" {UserId - id + 1}"),
    };

    /// <summary>Random jitter of ±30 % around the recorded pace, so the ghost doesn't tick like a metronome.</summary>
    public static TimeSpan Delay(GhostProfile p) => TimeSpan.FromSeconds(p.SecPerMove * (0.7 + Random.Shared.NextDouble() * 0.6));
}
