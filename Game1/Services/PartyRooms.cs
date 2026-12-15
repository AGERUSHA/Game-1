using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game1.Data;
using Game1.Hubs;
using Game1.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Live rooms in memory (one server). Players are identified by account, so a dropped connection rejoins the same seat.
/// For several servers this would sit behind a SignalR Redis backplane plus a shared room store (see README).
/// </summary>
public partial class PartyRooms(IServiceScopeFactory scopes, IHubContext<GameHub> hub, ILogger<PartyRooms> log)
{
    private readonly ConcurrentDictionary<string, PartyRoom> rooms = new();
    /// <summary>The room each user is in (a user plays in one room at a time).</summary>
    private readonly ConcurrentDictionary<int, string> where = new();

    public PartyRoom? Get(string? code) => code != null && rooms.TryGetValue(code.ToUpperInvariant(), out var r) ? r : null;
    public string? RoomOf(int userId) => where.TryGetValue(userId, out var c) ? c : null;
    public IEnumerable<PartyRoom> All => rooms.Values;

    /// <summary>Questions of a course in its content language (the course must have some).</summary>
    public async Task<List<PartyQuestion>> QuestionsAsync(int courseId, string lang)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var content = scope.ServiceProvider.GetRequiredService<ContentText>();
        var qs = await db.Questions.AsNoTracking().Where(q => q.Test.CourseId == courseId && q.Topic != "").ToListAsync();
        return qs.Select(q =>
        {
            var opts = content.X(q.Options, lang).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(o => o.Trim()).ToArray();
            if (opts.Length < 2) opts = q.Options.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(o => o.Trim()).ToArray();
            return new PartyQuestion(q.Id, q.Topic, content.X(q.Topic, lang), content.X(q.Text, lang), opts, Math.Clamp(q.Correct, 0, Math.Max(0, opts.Length - 1)), content.XN(q.Explanation, lang));
        }).Where(q => q.Options.Length >= 2).ToList();
    }

    public PartyRoom Create(string gameId, int hostId, int? courseId, string courseTitle, string lang, List<PartyQuestion> questions, int? tournamentMatchId = null, HashSet<int>? allowed = null, bool autoStart = false)
    {
        string code;
        do code = InviteService.RandomCode(); while (rooms.ContainsKey(code));
        var room = new PartyRoom { Code = code, GameId = gameId, HostId = hostId, CourseId = courseId, CourseTitle = courseTitle, Lang = lang, Questions = questions, TournamentMatchId = tournamentMatchId, AllowedUsers = allowed, AutoStart = autoStart };
        rooms[code] = room;
        return room;
    }

    public void Track(int userId, string code) => where[userId] = code;
    public void Untrack(int userId, string code) { if (where.TryGetValue(userId, out var c) && c == code) where.TryRemove(userId, out _); }

    // ------------------------------------------------------------------ pushing state

    /// <summary>Sends every player their own view of the room (secret roles stay secret).</summary>
    public async Task PushAsync(PartyRoom room)
    {
        // only to the connections that joined this room: the same account may have another room open in another tab
        List<(List<string> Connections, object View)> views;
        lock (room.Gate) views = room.Players.Where(p => p.Connections.Count > 0).Select(p => (p.Connections.ToList(), ViewFor(room, p))).ToList();
        foreach (var (connections, view) in views)
            await hub.Clients.Clients(connections).SendAsync("state", view);
        // spectators (teacher's projector, knocked-out players of a tournament) get the public view
        object pub;
        lock (room.Gate) pub = ViewFor(room, null);
        await hub.Clients.Group("watch:" + room.Code).SendAsync("state", pub);
    }

    public static object ViewFor(PartyRoom room, PartyPlayer? me) => new
    {
        room.Code, room.GameId, room.Status, room.HostId, room.CourseTitle, room.Lang, room.Version, room.VoiceOff,
        me = me?.UserId,
        phase = room.Game?.Phase ?? "lobby",
        phaseEnds = room.Game?.PhaseEnds,
        now = DateTime.UtcNow,
        host = room.Game?.Host,
        players = room.Players.Select(p => new { p.UserId, p.Name, p.Team, p.Score, p.Connected, p.IsTeacher, p.ChatMuted, p.VoiceMuted, ready = p.Ready || p.Ghost != null, ghost = p.Ghost != null }),
        max = PartyCatalog.Find(room.GameId)?.MaxPlayers,
        chat = room.Chat.Where(c => room.Game?.CanSee(c, me) ?? (c.Channel == "all" || (me != null && c.Team == me.Team))).TakeLast(60)
            .Select(c => new { c.UserId, c.Name, c.Text, c.Phrase, c.Channel, at = c.At }),
        game = room.Game?.View(me),
    };

    // ------------------------------------------------------------------ chat filter

    [GeneratedRegex(@"\b(бля\w*|сук[аи]\w*|хуй\w*|хуе\w*|пизд\w*|еба\w*|ёба\w*|fuck\w*|shit\w*|bitch\w*|қотақ\w*|сік\w*|шеше\w*ңді)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Bad();

    public static string Clean(string text) => Bad().Replace(text, m => new string('*', m.Length));

    // ------------------------------------------------------------------ the end of a match

    /// <summary>Saves a finished match: replay, results, mistakes for the teacher, Glicko-2 ratings and XP.</summary>
    public async Task SaveAsync(PartyRoom room)
    {
        PartyMatch match;
        List<(int UserId, int Score, int Team, string Name)> players, everyone;
        List<(int UserId, string Topic, int? QuestionId, string Text)> mistakes;
        List<(string Topic, string Text)> fakes;
        int teamWinner = -1;
        lock (room.Gate)
        {
            if (room.Saved || room.Game == null) return;
            room.Saved = true;
            // a ghost opponent shows in the results but has no account: no rating, XP or mistakes for it
            everyone = room.Players.Where(p => !p.IsTeacher || room.GameId == "buzz").Select(p => (p.UserId, p.Score, p.Team, p.Name)).ToList();
            players = everyone.Where(p => p.UserId > 0).ToList();
            mistakes = room.Game.Mistakes.Where(m => m.UserId > 0).ToList();
            fakes = room.Game.GoodFakes.Distinct().ToList();
            if (room.Game is TabooGame tg) teamWinner = tg.Winner;
            var ranked = Rank(everyone.Select(p => (p.UserId, p.Score)).ToList());
            match = new PartyMatch
            {
                GameId = room.GameId, Code = room.Code, CourseId = room.CourseId, HostId = room.HostId, Lang = room.Lang,
                StartedAt = room.StartedAt, FinishedAt = DateTime.UtcNow, TournamentMatchId = room.TournamentMatchId,
                Results = JsonSerializer.Serialize(everyone.Select(p => new { p.UserId, p.Name, p.Team, p.Score, rank = ranked[p.UserId] })),
                Replay = JsonSerializer.Serialize(room.Replay),
            };
        }
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var progression = scope.ServiceProvider.GetRequiredService<Progression>();
            db.PartyMatches.Add(match);
            await db.SaveChangesAsync();
            foreach (var m in mistakes)
                db.PartyMistakes.Add(new PartyMistake { MatchId = match.Id, CourseId = room.CourseId, Topic = m.Topic, QuestionId = m.QuestionId, Text = m.Text.Length > 500 ? m.Text[..500] : m.Text, UserId = m.UserId });
            // believed fakes wait for the teacher's approval before the kitten may use them
            if (room.CourseId is int cid)
                foreach (var (topic, text) in fakes)
                    if (!await db.Misconceptions.AnyAsync(x => x.CourseId == cid && x.Topic == topic && x.Text == text))
                        db.Misconceptions.Add(new Misconception { CourseId = cid, Topic = topic, Text = text.Length > 500 ? text[..500] : text, Lang = room.Lang, Source = "game", Approved = false });

            // Glicko-2 (ranks by score; team games rank by team result)
            var mode = room.GameId is "taboo" or "battle" ? "team" : "party";
            var ranks = mode == "team" && teamWinner >= 0
                ? players.ToDictionary(p => p.UserId, p => p.Team == teamWinner ? 1 : 2)
                : Rank(everyone.Select(p => (p.UserId, p.Score)).ToList());
            // a win needs a loser: when everyone shares first place (a draw) nobody gets the win
            var decisive = ranks.Values.Any(r => r > 1);
            bool Won(int id) => decisive && ranks[id] == 1;
            if (players.Count >= 2)
            {
                var ids = players.Select(p => p.UserId).ToList();
                var existing = await db.PlayerRatings.Where(r => ids.Contains(r.UserId) && r.Mode == mode).ToDictionaryAsync(r => r.UserId);
                foreach (var id in ids.Where(id => !existing.ContainsKey(id)))
                {
                    var r = new PlayerRating { UserId = id, Mode = mode };
                    db.PlayerRatings.Add(r);
                    existing[id] = r;
                }
                var after = Glicko2.RateMatch(existing.ToDictionary(e => e.Key, e => (new Glicko2.Player(e.Value.Rating, e.Value.Rd, e.Value.Vol), ranks[e.Key])));
                foreach (var (id, p) in after)
                {
                    var r = existing[id];
                    r.Rating = p.Rating; r.Rd = p.Rd; r.Vol = p.Vol; r.Games++; if (Won(id)) r.Wins++; r.UpdatedAt = DateTime.UtcNow;
                }
            }
            await db.SaveChangesAsync();

            // XP: 10 for playing, +20 for a win; at most 200 party XP a day per player
            var title = PartyCatalog.Find(room.GameId)?.Title[room.Lang switch { "kk" => 1, "en" => 2, _ => 0 }] ?? room.GameId;
            var today = DateTime.UtcNow.Date;
            foreach (var p in players)
            {
                var already = await db.XpEvents.Where(x => x.UserId == p.UserId && x.Kind == "party" && x.CreatedAt >= today).SumAsync(x => (int?)x.Amount) ?? 0;
                var xp = Math.Min(10 + (Won(p.UserId) ? 20 : 0), Math.Max(0, 200 - already));
                if (xp > 0) await progression.AwardAsync(p.UserId, xp, "party", title, $"party:{match.Id}");
            }
            if (room.TournamentMatchId is int tm)
                await scope.ServiceProvider.GetRequiredService<TournamentService>().ReportAsync(tm, match.Id, ranks.Where(r => r.Value == 1).Select(r => r.Key).ToList());
        }
        catch (Exception ex) { log.LogError(ex, "Saving party match {Code} failed", room.Code); }
    }

    /// <summary>Rank by score: 1 = best, equal scores share a rank.</summary>
    public static Dictionary<int, int> Rank(List<(int UserId, int Score)> scores) =>
        scores.ToDictionary(s => s.UserId, s => 1 + scores.Count(o => o.Score > s.Score));

    /// <summary>Drops empty / finished rooms after a while.</summary>
    public void Sweep()
    {
        var now = DateTime.UtcNow;
        foreach (var (code, r) in rooms)
        {
            bool drop;
            lock (r.Gate)
                drop = (r.Status == "finished" && now - r.LastActivity > TimeSpan.FromMinutes(15))
                    || (!r.Players.Any(p => p.Connections.Count > 0) && now - r.LastActivity > TimeSpan.FromMinutes(10))
                    || now - r.CreatedAt > TimeSpan.FromHours(6);
            if (drop && rooms.TryRemove(code, out _))
                foreach (var p in r.Players) Untrack(p.UserId, code);
        }
    }
}

/// <summary>Drives phase timers of every room a few times a second and saves finished matches.</summary>
public class PartyTicker(PartyRooms rooms, ILogger<PartyTicker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var sweep = DateTime.UtcNow;
        while (!stop.IsCancellationRequested)
        {
            foreach (var room in rooms.All.ToList())
            {
                try
                {
                    bool changed = false, finished = false;
                    lock (room.Gate)
                    {
                        if (room.AutoStart && room.Status == "lobby" && room.AllowedUsers is { } need
                            && need.All(u => room.Player(u) is { Connected: true }))
                        {
                            room.Status = "playing";
                            room.StartedAt = DateTime.UtcNow;
                            room.Game = PartyGame.Create(room);
                            room.Game.Start();
                            room.Changed();
                            changed = true;
                        }
                        else if (room.Status == "playing" && room.Game != null)
                        {
                            foreach (var ghost in room.Players.Where(p => p.Ghost != null).ToList())
                                if (!room.Game.Finished) changed |= room.Game.GhostTick(ghost, DateTime.UtcNow);
                            changed |= room.Game.Tick(DateTime.UtcNow);
                            if (room.Game.Finished) { room.Status = "finished"; finished = true; changed = true; }
                        }
                    }
                    if (finished) await rooms.SaveAsync(room);
                    if (changed) await rooms.PushAsync(room);
                }
                catch (Exception ex) { log.LogError(ex, "Room {Code} tick failed", room.Code); }
            }
            if (DateTime.UtcNow - sweep > TimeSpan.FromMinutes(1)) { rooms.Sweep(); sweep = DateTime.UtcNow; }
            try { await Task.Delay(250, stop); } catch (OperationCanceledException) { }
        }
    }
}

/// <summary>Reads the stored final table of a match (PartyMatch.Results).</summary>
public static class PartyResults
{
    public record Row(int UserId, string Name, int Team, int Score, int Rank);

    public static List<Row> Parse(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
            static int I(JsonElement e, string a, string b) =>
                (e.TryGetProperty(a, out var v) || e.TryGetProperty(b, out v)) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;
            return doc.RootElement.EnumerateArray()
                .Select(e => new Row(I(e, "UserId", "userId"), e.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "", I(e, "Team", "team"), I(e, "Score", "score"), I(e, "rank", "Rank")))
                .OrderBy(r => r.Rank).ThenByDescending(r => r.Score).ToList();
        }
        catch (JsonException) { return []; }
    }
}
