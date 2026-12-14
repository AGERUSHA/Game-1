namespace Game1.Services;

/// <summary>
/// Quick match for 1-on-1 duels: a queue per game and course. Two players are paired when their Glicko-2 ratings
/// are close; the allowed gap grows every 10 seconds of waiting, so nobody waits forever. After
/// <see cref="GiveUp"/> the client offers to play solo or with friends instead. The pair gets a private room
/// (only the two of them may join) that starts by itself once both are in.
/// </summary>
public class Matchmaker
{
    public static readonly string[] Games = ["memory", "run"];
    public static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(60);
    public const double BaseGap = 100, GapPer10s = 100;

    public record Ticket(int UserId, string Game, int CourseId, double Rating, DateTime Since);
    public record Status(string State, string? Code = null, int Waited = 0);

    private readonly object gate = new();
    private readonly List<Ticket> queue = [];
    private readonly Dictionary<int, (string Code, DateTime At)> matched = [];

    public static double Gap(TimeSpan waited) => BaseGap + GapPer10s * Math.Floor(waited.TotalSeconds / 10);

    /// <summary>
    /// Puts me in the queue, or pairs me with the closest waiting player. <paramref name="createRoom"/> is
    /// called with (host, guest) and returns the room code.
    /// </summary>
    public Status Enqueue(Ticket me, Func<Ticket, Ticket, string> createRoom, DateTime now, Func<int, bool>? canPair = null)
    {
        lock (gate)
        {
            matched.Remove(me.UserId);
            queue.RemoveAll(t => t.UserId == me.UserId);
            var best = queue.Where(t => t.Game == me.Game && t.CourseId == me.CourseId && (canPair == null || canPair(t.UserId)))
                .Select(t => (t, gap: Math.Abs(t.Rating - me.Rating)))
                .Where(x => x.gap <= Math.Max(Gap(now - x.t.Since), Gap(TimeSpan.Zero)))
                .OrderBy(x => x.gap).Select(x => x.t).FirstOrDefault();
            if (best == null) { queue.Add(me); return new("waiting"); }
            queue.Remove(best);
            var code = createRoom(best, me);
            matched[best.UserId] = (code, now);
            matched[me.UserId] = (code, now);
            return new("matched", code);
        }
    }

    /// <summary>Polled by the waiting client: matched (with the room), waiting (with seconds), timeout or none.</summary>
    public Status Poll(int userId, DateTime now)
    {
        lock (gate)
        {
            if (matched.TryGetValue(userId, out var m)) return new("matched", m.Code);
            var t = queue.FirstOrDefault(x => x.UserId == userId);
            if (t == null) return new("none");
            if (now - t.Since > GiveUp) { queue.Remove(t); return new("timeout"); }
            return new("waiting", null, (int)(now - t.Since).TotalSeconds);
        }
    }

    public void Cancel(int userId)
    {
        lock (gate) { queue.RemoveAll(t => t.UserId == userId); matched.Remove(userId); }
    }

    /// <summary>Forgets that I was matched once I've reached the room.</summary>
    public void Arrived(int userId) { lock (gate) matched.Remove(userId); }

    public int Waiting(string game) { lock (gate) return queue.Count(t => t.Game == game); }
}
