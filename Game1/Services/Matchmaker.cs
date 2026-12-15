namespace Game1.Services;

/// <summary>
/// Quick match for 1-on-1 duels: a queue per game and course. Two players are paired when their Glicko-2 ratings
/// are close; the allowed gap grows every 10 seconds of waiting, so nobody waits forever. After
/// <see cref="GiveUp"/> the client offers to play solo or with friends instead. The pair gets a private room
/// (only the two of them may join) that starts by itself once both are in.
/// Code Battle 3×3 queues teams: six waiting players make a room; after the wait the ones in the queue may start
/// together and the empty seats are filled with ghosts (see <see cref="TakeGroup"/>).
/// </summary>
public class Matchmaker
{
    public static readonly string[] Games = ["memory", "run", "battle"];
    /// <summary>Players in one match of the game (3×3 for Code Battle).</summary>
    public static int SizeOf(string game) => game == "battle" ? 6 : 2;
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
    public Status Enqueue(Ticket me, Func<Ticket, Ticket, string> createRoom, DateTime now, Func<int, bool>? canPair = null,
        Func<List<int>, string>? createGroup = null, Func<int, int, bool>? canMeet = null)
    {
        lock (gate)
        {
            matched.Remove(me.UserId);
            queue.RemoveAll(t => t.UserId == me.UserId);
            if (SizeOf(me.Game) > 2)
            {
                // team games fill up in arrival order: ratings only matter for duels
                var others = Pick(me.UserId, me.Game, me.CourseId, canMeet);
                if (others.Count < SizeOf(me.Game) - 1 || createGroup == null) { queue.Add(me); return new("waiting"); }
                foreach (var t in others) queue.Remove(t);
                var group = others.Select(t => t.UserId).Prepend(me.UserId).ToList();
                var gcode = createGroup(group);
                foreach (var id in group) matched[id] = (gcode, now);
                return new("matched", gcode);
            }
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

    /// <summary>
    /// Starts a team game now with me and whoever waits for the same game and course (up to the full size);
    /// <paramref name="create"/> gets the players and fills the rest of the seats itself.
    /// </summary>
    public string TakeGroup(int me, string game, int courseId, DateTime now, Func<List<int>, string> create, Func<int, int, bool>? canMeet = null)
    {
        lock (gate)
        {
            queue.RemoveAll(t => t.UserId == me);
            var others = Pick(me, game, courseId, canMeet);
            foreach (var t in others) queue.Remove(t);
            var group = others.Select(t => t.UserId).Prepend(me).ToList();
            var code = create(group);
            foreach (var id in others) matched[id.UserId] = (code, now);
            return code;
        }
    }

    /// <summary>Waiting players for a team in arrival order; each one must be allowed to meet everyone already
    /// picked (<paramref name="canMeet"/>(a, b) is false for two people in a block), not just me.</summary>
    private List<Ticket> Pick(int me, string game, int courseId, Func<int, int, bool>? canMeet)
    {
        var members = new List<int> { me };
        var picked = new List<Ticket>();
        foreach (var t in queue.Where(t => t.Game == game && t.CourseId == courseId).OrderBy(t => t.Since))
        {
            if (picked.Count == SizeOf(game) - 1) break;
            if (canMeet != null && !members.All(m => canMeet(m, t.UserId))) continue;
            picked.Add(t);
            members.Add(t.UserId);
        }
        return picked;
    }

    public void Cancel(int userId)
    {
        lock (gate) { queue.RemoveAll(t => t.UserId == userId); matched.Remove(userId); }
    }

    /// <summary>Forgets that I was matched once I've reached the room.</summary>
    public void Arrived(int userId) { lock (gate) matched.Remove(userId); }

    public int Waiting(string game) { lock (gate) return queue.Count(t => t.Game == game); }
}
