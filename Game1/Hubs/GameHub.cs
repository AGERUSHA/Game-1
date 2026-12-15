using System.Security.Claims;
using System.Text.Json;
using Game1.Data;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Game1.Hubs;

/// <summary>
/// Real-time channel of party games (/hubs/game). The hub only accepts intents; every decision is made by the room on
/// the server (Services/Party*.cs). Also: text chat with quick phrases, WebRTC voice signalling, moderation in a room.
/// Rate limit: 20 messages per 5 seconds per player; the rest are dropped.
/// </summary>
[Authorize]
public class GameHub(PartyRooms rooms, AppDbContext db, PresenceFeed presence) : Hub
{
    private int Me => int.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => Context.User!.IsInRole("teacher") || Context.User!.IsInRole("admin");

    private static readonly string[] Phrases = ["suspect", "help", "ready", "good", "wait", "gg", "think", "agree"];

    private bool Allow(PartyPlayer p)
    {
        var now = DateTime.UtcNow;
        if (now - p.BurstStart > TimeSpan.FromSeconds(5)) { p.BurstStart = now; p.Burst = 0; }
        return ++p.Burst <= 20;
    }

    /// <summary>
    /// A room belongs to a course: only its students, its teachers (owner or section teacher) and admins may sit or watch.
    /// A tournament room is open to the same people as the tournament (its course).
    /// </summary>
    private async Task<bool> MayUseAsync(PartyRoom room, int uid)
    {
        if (Context.User!.IsInRole("admin")) return true;
        if (room.CourseId is not int cid) return room.HostId == uid;
        return await db.Enrollments.AnyAsync(e => e.UserId == uid && e.CourseId == cid)
            || await db.Courses.AnyAsync(c => c.Id == cid && (c.TeacherId == uid
                || db.CourseSections.Any(s => s.CourseId == cid && s.Teachers.Any(t => t.UserId == uid))));
    }

    /// <summary>Join (or rejoin after a dropped connection) the room with this code.</summary>
    public async Task<object> Join(string code)
    {
        var room = rooms.Get(code);
        if (room == null) return new { ok = false, error = "no_room" };
        var uid = Me;
        if (!await MayUseAsync(room, uid)) return new { ok = false, error = "no_room" };
        var user = await db.Users.Where(u => u.Id == uid).Select(u => new { u.FirstName, u.LastName, u.Role }).FirstAsync();
        var now = DateTime.UtcNow;
        var banned = await db.PlayerSanctions.AnyAsync(s => s.UserId == uid && s.Kind == "ban" && s.Until > now);
        if (banned) return new { ok = false, error = "banned" };
        var muted = await db.PlayerSanctions.AnyAsync(s => s.UserId == uid && s.Kind == "mute" && s.Until > now);
        // a block between two students keeps them out of one room (FriendService.BlockAsync)
        List<int> others; bool seated;
        lock (room.Gate) { seated = room.Player(uid) != null; others = room.Players.Select(x => x.UserId).Where(x => x != uid).ToList(); }
        if (!seated && others.Count > 0 && await db.Friendships.AnyAsync(f => f.Status == "blocked"
                && ((f.UserId == uid && others.Contains(f.FriendId)) || (f.FriendId == uid && others.Contains(f.UserId)))))
            return new { ok = false, error = "blocked" };

        // one room at a time: leaving the previous one
        if (rooms.RoomOf(uid) is { } old && old != room.Code && rooms.Get(old) is { } prev)
        {
            lock (prev.Gate) if (prev.Player(uid) is { } pp) pp.Connections.Clear();
            await rooms.PushAsync(prev);
        }

        lock (room.Gate)
        {
            var p = room.Player(uid);
            if (p == null)
            {
                var max = PartyCatalog.Find(room.GameId)?.MaxPlayers ?? 10;
                if (room.Status != "lobby") return new { ok = false, error = "started" };
                if (room.AllowedUsers != null && !room.AllowedUsers.Contains(uid)) return new { ok = false, error = "private" };
                if (room.Players.Count(x => !x.IsTeacher) >= max && user.Role == "student") return new { ok = false, error = "full" };
                p = new PartyPlayer { UserId = uid, Name = $"{user.FirstName} {user.LastName}".Trim(), IsTeacher = user.Role is "teacher" or "admin" && room.GameId != "buzz" && uid == room.HostId };
                room.Players.Add(p);
                room.Log("join", new { uid });
            }
            p.Connections.Add(Context.ConnectionId);
            p.ChatMuted |= muted;
            p.LastSeen = now;
            room.Changed();
        }
        rooms.Track(uid, room.Code);
        Context.Items["room"] = room.Code;
        await Groups.AddToGroupAsync(Context.ConnectionId, "room:" + room.Code);
        await rooms.PushAsync(room);
        return new { ok = true };
    }

    /// <summary>A projector / spectator view without a seat (teacher, knocked-out players).</summary>
    public async Task<object> Watch(string code)
    {
        var room = rooms.Get(code);
        if (room == null || !await MayUseAsync(room, Me)) return new { ok = false, error = "no_room" };
        // a player with a seat watches through their own (personal) view, never the public one
        bool seated;
        lock (room.Gate) seated = room.Player(Me) is { Connected: true } && room.Status != "finished";
        if (seated) return new { ok = false, error = "seated" };
        await Groups.AddToGroupAsync(Context.ConnectionId, "watch:" + room.Code);
        object view;
        lock (room.Gate) view = PartyRooms.ViewFor(room, null);
        await Clients.Caller.SendAsync("state", view);
        return new { ok = true };
    }

    public async Task Leave()
    {
        if (Context.Items["room"] is not string code || rooms.Get(code) is not { } room) return;
        lock (room.Gate)
        {
            var p = room.Player(Me);
            if (p != null)
            {
                p.Connections.Remove(Context.ConnectionId);
                // leaving the lobby frees the seat; during a game the seat is kept for a reconnect
                if (room.Status == "lobby" && !p.Connected) room.Players.Remove(p);
                if (room.HostId == Me && room.Status == "lobby" && room.Players.FirstOrDefault(x => x.Connected && x.Ghost == null) is { } next) room.HostId = next.UserId;
            }
            room.Changed();
        }
        rooms.Untrack(Me, code);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "room:" + code);
        await rooms.PushAsync(room);
    }

    public override async Task OnConnectedAsync()
    {
        if (Presence.Connect(Me)) await presence.AnnounceAsync(Me, true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        Presence.Disconnect(Me);
        if (Context.Items["room"] is string code && rooms.Get(code) is { } room)
        {
            lock (room.Gate)
            {
                if (room.Player(Me) is { } p) { p.Connections.Remove(Context.ConnectionId); p.LastSeen = DateTime.UtcNow; }
                room.Changed();
            }
            await rooms.PushAsync(room);
            await Clients.Group("room:" + code).SendAsync("voice", new { from = Me, type = "bye" });
        }
        await base.OnDisconnectedAsync(exception);
    }

    private (PartyRoom Room, PartyPlayer Player)? Seat()
    {
        if (Context.Items["room"] is not string code || rooms.Get(code) is not { } room) return null;
        var p = room.Player(Me);
        return p == null ? null : (room, p);
    }

    /// <summary>Host only: teams (taboo) and start.</summary>
    public async Task<object> Start()
    {
        if (Seat() is not { } s) return new { ok = false, error = "no_room" };
        var (room, p) = s;
        lock (room.Gate)
        {
            if (room.HostId != p.UserId) return new { ok = false, error = "not_host" };
            if (room.Status != "lobby") return new { ok = false, error = "started" };
            var info = PartyCatalog.Find(room.GameId)!;
            var count = room.Players.Count(x => x.Connected && (!x.IsTeacher || room.GameId == "buzz"));
            if (count < info.MinPlayers) return new { ok = false, error = "few", min = info.MinPlayers };
            if (count > info.MaxPlayers) return new { ok = false, error = "many", max = info.MaxPlayers };
            if (room.GameId is "traitor" or "spy" or "secret" or "whoami" && room.Questions.Select(q => q.Topic).Distinct().Count() < 2) return new { ok = false, error = "topics" };
            room.Players.RemoveAll(x => !x.Connected);
            room.Status = "playing";
            room.StartedAt = DateTime.UtcNow;
            room.Game = PartyGame.Create(room);
            room.Game.Start();
            room.Changed();
        }
        await rooms.PushAsync(room);
        return new { ok = true };
    }

    /// <summary>A game move: {kind, data}. Errors go back to the caller only.</summary>
    public async Task<object> Act(string kind, JsonElement data)
    {
        if (Seat() is not { } s) return new { ok = false, error = "no_room" };
        var (room, p) = s;
        string? error;
        bool finished;
        lock (room.Gate)
        {
            if (!Allow(p)) return new { ok = false, error = "slow" };
            if (room.Status != "playing" || room.Game == null) return new { ok = false, error = "phase" };
            error = room.Game.Intent(p, kind, data);
            finished = room.Game.Finished;
            if (finished) room.Status = "finished";
        }
        if (finished) await rooms.SaveAsync(room);
        if (error == null) await rooms.PushAsync(room);
        return new { ok = error == null, error };
    }

    /// <summary>Text chat (channel all | team) or a quick phrase key that every client shows in its own language.</summary>
    public async Task<object> Say(string? text, string? phrase, string? channel)
    {
        if (Seat() is not { } s) return new { ok = false };
        var (room, p) = s;
        lock (room.Gate)
        {
            if (!Allow(p)) return new { ok = false, error = "slow" };
            if (p.ChatMuted) return new { ok = false, error = "muted" };
            var ph = phrase != null && Phrases.Contains(phrase) ? phrase : null;
            var t = PartyRooms.Clean((text ?? "").Trim());
            if (ph == null && t.Length is 0 or > 300) return new { ok = false, error = "length" };
            // phase rules: during clues in "Traitor" only the clue giver talks (in the clue box), chat waits
            if (room.GameId == "traitor" && room.Game?.Phase == "clue" && ph == null) return new { ok = false, error = "quiet" };
            // secret-role games route the line themselves (hackers' night channel, knocked-out players' channel)
            var ch = room.Game != null ? room.Game.ChatChannel(p, channel) : channel == "team" && room.GameId == "taboo" ? "team" : "all";
            if (ch == null) return new { ok = false, error = room.GameId == "dark" ? "night" : "quiet" };
            room.Chat.Add(new ChatLine(p.UserId, p.Name, ph == null ? t : "", ph, p.Team, ch, DateTime.UtcNow));
            room.Log("chat", new { p.UserId, t, ph });
            room.Changed();
        }
        await rooms.PushAsync(room);
        return new { ok = true };
    }

    /// <summary>Host / teacher moderation inside the room: mute a player's chat and voice, or switch voice off for all.</summary>
    public async Task<object> Moderate(int target, string action)
    {
        if (Seat() is not { } s) return new { ok = false };
        var (room, p) = s;
        lock (room.Gate)
        {
            if (room.HostId != p.UserId && !IsStaff) return new { ok = false, error = "not_host" };
            var t = room.Player(target);
            switch (action)
            {
                case "mute" when t != null: t.ChatMuted = true; t.VoiceMuted = true; break;
                case "unmute" when t != null: t.ChatMuted = false; t.VoiceMuted = false; break;
                case "voice_off": room.VoiceOff = true; break;
                case "voice_on": room.VoiceOff = false; break;
                case "kick" when t != null && room.Status == "lobby" && t.UserId != room.HostId: room.Players.Remove(t); break;
                default: return new { ok = false };
            }
            room.Log("moderate", new { by = p.UserId, target, action });
            room.Changed();
        }
        await rooms.PushAsync(room);
        return new { ok = true };
    }

    /// <summary>"Ready" in the lobby (prompt §5.4.4), so the host sees when to start.</summary>
    public async Task<object> Ready(bool on)
    {
        if (Seat() is not { } s) return new { ok = false };
        var (room, p) = s;
        lock (room.Gate)
        {
            if (room.Status != "lobby") return new { ok = false };
            p.Ready = on;
            room.Changed();
        }
        await rooms.PushAsync(room);
        return new { ok = true };
    }

    /// <summary>Report a player (goes to the moderation queue of Admin → Moderation).</summary>
    public async Task<object> Report(int target, string kind, string? text)
    {
        if (Seat() is not { } s || s.Room.Player(target) == null || target == Me) return new { ok = false };
        var today = DateTime.UtcNow.Date;
        if (await db.PlayerReports.CountAsync(r => r.ReporterId == Me && r.CreatedAt >= today) >= 10) return new { ok = false, error = "slow" };
        db.PlayerReports.Add(new Models.PlayerReport
        {
            ReporterId = Me, TargetId = target, Kind = kind is "chat" or "voice" or "name" ? kind : "other",
            Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(500, text.Trim().Length)], RoomCode = s.Room.Code,
        });
        await db.SaveChangesAsync();
        return new { ok = true };
    }

    /// <summary>Live bracket: the tournament page refreshes on "bracket" events.</summary>
    public Task WatchTournament(int id) => Groups.AddToGroupAsync(Context.ConnectionId, "tour:" + id);

    // ------------------------------------------------------------------ voice (WebRTC mesh signalling)

    /// <summary>
    /// Relays SDP offers / answers / ICE candidates and voice state between players of the same room.
    /// Audio itself goes peer-to-peer (with TURN when needed) and is never recorded by the server.
    /// </summary>
    public async Task Voice(int to, string type, JsonElement payload)
    {
        if (Seat() is not { } s) return;
        var (room, p) = s;
        bool allowed;
        List<string> targets = [];
        lock (room.Gate)
        {
            if (to != 0 && room.Player(to) is { } t) targets = t.Connections.ToList();
            allowed = Allow(p) || type == "ice";
            if (type is "offer" or "answer" or "ice" or "hello") allowed &= !room.VoiceOff && !p.VoiceMuted && (to == 0 || room.Player(to) != null);
            if (room.GameId == "traitor" && room.Game?.Phase == "clue" && type == "hello") allowed = false;
            // knocked-out players of "Dark session" watch silently
            // every voice signal to or from a knocked-out player is blocked while the game goes on (only "bye" passes)
            if (room.Game is DarkGame dg && !dg.Finished && type != "bye"
                && ((dg.RoleOf(p.UserId) != null && !dg.IsAlive(p.UserId)) || (to != 0 && dg.RoleOf(to) != null && !dg.IsAlive(to)))) allowed = false;
        }
        if (!allowed) return;
        var msg = new { from = p.UserId, type, payload };
        if (to == 0) await Clients.OthersInGroup("room:" + room.Code).SendAsync("voice", msg);
        else if (targets.Count > 0) await Clients.Clients(targets).SendAsync("voice", msg);
    }
}
