using System.Text.Json;
using Game1.Services;

namespace Game1.Tests;

/// <summary>The quick-duel ghost: built from a recorded match, plays Code Run and Memory duel to the end on its own.</summary>
public class GhostTests
{
    private static readonly List<PartyQuestion> Questions = Enumerable.Range(1, 8)
        .Select(i => new PartyQuestion(i, "t" + i, "Topic " + i, "Question " + i + "?", ["a" + i, "b" + i, "c" + i], i % 3, null)).ToList();

    private static (PartyRoom Room, PartyGame Game, PartyPlayer Ghost) Start(string id, GhostProfile profile)
    {
        var room = new PartyRoom { Code = "GHO234", GameId = id, HostId = 1, Questions = Questions, Status = "playing" };
        var me = new PartyPlayer { UserId = 1, Name = "Me" };
        me.Connections.Add("c1");
        room.Players.Add(me);
        var ghost = Ghost.Player(profile, "en");
        room.Players.Add(ghost);
        room.Game = PartyGame.Create(room);
        room.Game.Start();
        return (room, room.Game, ghost);
    }

    /// <summary>Drives the ghost with a simulated clock (the human sits still).</summary>
    private static void Run(PartyGame g, PartyPlayer ghost, int maxSeconds)
    {
        var now = DateTime.UtcNow;
        for (var i = 0; i < maxSeconds * 4 && !g.Finished; i++, now = now.AddMilliseconds(250))
        {
            g.GhostTick(ghost, now);
            if (g is MemoryDuelGame && g.Phase == "turn" && JsonSerializer.SerializeToElement(g.View(null)).GetProperty("current").GetInt32() == 1)
                g.Tick(g.PhaseEnds);   // my turn runs out: it passes back to the ghost
            else if (g.Phase == "peek") g.Tick(g.PhaseEnds);
        }
    }

    [Fact]
    public void Ghost_finishes_code_run_and_is_never_rated()
    {
        var (room, g, ghost) = Start("run", new GhostProfile(3, 1, "Aigerim"));
        Assert.True(ghost.Connected);
        Assert.Equal("Ghost · Aigerim", ghost.Name);
        var now = DateTime.UtcNow;
        for (var i = 0; i < 200; i++, now = now.AddSeconds(1)) g.GhostTick(ghost, now);
        var lane = JsonSerializer.SerializeToElement(g.View(null)).GetProperty("lanes").EnumerateArray().Single(l => l.GetProperty("userId").GetInt32() == Ghost.UserId);
        Assert.True(lane.GetProperty("done").GetBoolean());   // a perfect ghost reaches the finish line
        g.Tick(g.PhaseEnds);                                   // the clock runs out for me
        Assert.True(g.Finished);
        Assert.True(ghost.Score > 0);
        Assert.Equal(0, room.Player(1)!.Score);
    }

    [Fact]
    public void Ghost_with_perfect_memory_clears_the_memory_duel()
    {
        var (_, g, ghost) = Start("memory", new GhostProfile(4, 1, ""));
        Run(g, ghost, 600);
        Assert.True(g.Finished);
        Assert.True(ghost.Score >= 600);   // all six pairs
    }

    [Fact]
    public void Profile_is_read_from_a_recorded_replay()
    {
        var replay = JsonSerializer.Serialize(new object[]
        {
            new { t = 0, kind = "phase", data = new { phase = "race", seconds = 180 } },
            new { t = 4000, kind = "step", data = new { UserId = 7, ok = true, Pos = 2 } },
            new { t = 9000, kind = "step", data = new { UserId = 7, ok = false, Pos = 1 } },
            new { t = 5000, kind = "step", data = new { UserId = 8, ok = true, Pos = 2 } },
            new { t = 12000, kind = "step", data = new { UserId = 7, ok = true, Pos = 3 } },
            new { t = 16000, kind = "step", data = new { UserId = 7, ok = true, Pos = 5 } },
        });
        var p = Ghost.FromReplay("run", replay, 7)!;
        Assert.Equal(4, p.SecPerMove, 3);   // 16 s over 4 answers
        Assert.Equal(.75, p.Accuracy, 3);
        Assert.Null(Ghost.FromReplay("run", "not json", 7));
        Assert.Null(Ghost.FromReplay("run", replay, 99));
    }

    [Fact]
    public void Team_queue_makes_a_room_of_six_and_take_group_fills_with_whoever_waits()
    {
        var mm = new Matchmaker();
        var t0 = DateTime.UtcNow;
        List<int>? made = null;
        string Group(List<int> ids) { made = ids; return "TEAM23"; }
        string Pair(Matchmaker.Ticket a, Matchmaker.Ticket b) => "PAIR23";
        for (var u = 1; u <= 5; u++)
            Assert.Equal("waiting", mm.Enqueue(new(u, "battle", 5, 1500 + u * 300, t0), Pair, t0, null, Group).State);
        var sixth = mm.Enqueue(new(6, "battle", 5, 900, t0), Pair, t0, null, Group);
        Assert.Equal("matched", sixth.State);
        Assert.Equal(6, made!.Count);   // ratings don't split a team game
        Assert.Equal("matched", mm.Poll(1, t0).State);

        // two wait, the third starts now: both come along, the rest are ghosts (the create callback adds them)
        mm.Enqueue(new(10, "battle", 5, 1500, t0), Pair, t0, null, Group);
        mm.Enqueue(new(11, "battle", 7, 1500, t0), Pair, t0, null, Group);   // another course stays
        var code = mm.TakeGroup(12, "battle", 5, t0, Group);
        Assert.Equal("TEAM23", code);
        Assert.Equal([12, 10], made);
        Assert.Equal("matched", mm.Poll(10, t0).State);
        Assert.Equal("waiting", mm.Poll(11, t0).State);

        // 20 and 21 blocked each other: they never share a team, even when neither of them is the one starting
        bool CanMeet(int a, int b) => !((a == 20 && b == 21) || (a == 21 && b == 20));
        mm.Enqueue(new(20, "battle", 9, 1500, t0), Pair, t0, null, Group, CanMeet);
        mm.Enqueue(new(21, "battle", 9, 1500, t0.AddSeconds(1)), Pair, t0, null, Group, CanMeet);
        mm.TakeGroup(22, "battle", 9, t0, Group, CanMeet);
        Assert.Equal([22, 20], made);
        Assert.Equal("waiting", mm.Poll(21, t0).State);
    }

    [Fact]
    public void Ghost_teammates_finish_a_code_battle()
    {
        var room = new PartyRoom { Code = "BAT234", GameId = "battle", HostId = 1, Questions = Questions, Status = "playing" };
        var me = new PartyPlayer { UserId = 1, Name = "Me" };
        me.Connections.Add("c1");
        room.Players.Add(me);
        for (var i = 0; i < 5; i++) room.Players.Add(Ghost.Player(Ghost.Default, "ru", Ghost.UserId - i));
        Assert.Equal(5, room.Players.Select(p => p.Name).Where(n => n.Contains("Призрак")).Distinct().Count());
        var g = PartyGame.Create(room);
        room.Game = g;
        g.Start();
        var now = DateTime.UtcNow;
        for (var i = 0; i < 4000 && !g.Finished; i++, now = now.AddMilliseconds(250))
        {
            foreach (var ghost in room.Players.Where(p => p.Ghost != null)) g.GhostTick(ghost, now);
            g.Tick(now);
        }
        Assert.True(g.Finished);
        Assert.True(room.Players.Where(p => p.Ghost != null).Sum(p => p.Score) > 0);
    }
}
