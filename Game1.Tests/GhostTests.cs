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
}
