using Game1.Services;

namespace Game1.Tests;

/// <summary>
/// Match-3: the server replays the moves from its own seed. The parity cases were produced by the browser engine
/// (wwwroot/js/games/match3.js) — if either engine changes its rules, these fail.
/// </summary>
public class Match3Tests
{
    private static List<int[]> Moves(string s) => s.Length == 0 ? [] : s.Split(';').Select(m => m.Split(',').Select(int.Parse).ToArray()).ToList();

    [Theory]
    [InlineData(1, 12345u, "normal", "0,4,1,4;1,0,1,1;0,3,0,4;0,2,1,2;0,0,1,0;0,2,0,3;0,6,0,7;0,4,0,5;1,1,1,2;1,1,2,1;1,1,1,2;1,3,1,4;1,5,2,5", 1160, 1, true)]
    [InlineData(4, 987654321u, "easy", "0,5,1,5;1,4,1,5;1,5,2,5;2,1,2,2;0,0,0,1;2,0,2,1;0,2,0,3;2,2,2,3;0,3,0,4;0,2,0,3;0,0,1,0;0,4,1,4;2,5,2,6;2,3,2,4;0,2,1,2;0,4,1,4;0,4,1,4;0,5,1,5;0,2,0,3;0,5,1,5;0,5,0,6;0,6,1,6;0,5,1,5;1,0,1,1;0,2,0,3;0,3,1,3;0,2,0,3;1,4,1,5", 1460, 0, false)]
    [InlineData(5, 42u, "hard", "0,3,1,3;0,1,0,2;0,4,1,4;0,1,0,2;0,1,1,1;0,5,1,5;2,0,3,0;0,3,0,4;1,1,1,2;2,1,3,1;0,0,0,1;0,3,1,3;0,1,1,1;1,2,2,2;1,3,1,4", 830, 0, false)]
    [InlineData(7, 4000000000u, "normal", "0,4,1,4;0,2,1,2;1,3,2,3;2,2,2,3;0,3,0,4;3,0,3,1;2,0,2,1;3,4,3,5;4,3,4,4;1,2,1,3;1,6,1,7;2,2,2,3;0,2,1,2;1,1,1,2;0,1,1,1;0,3,0,4;0,2,0,3;0,3,1,3;1,1,1,2;1,1,2,1;0,2,0,3;1,2,2,2;2,0,3,0;0,1,1,1;0,0,0,1", 1470, 0, false)]
    [InlineData(6, 7u, "normal", "0,2,0,3;0,3,0,4;1,0,2,0;0,1,0,2;1,2,1,3;0,1,1,1;0,3,1,3;1,3,1,4;0,3,1,3;0,2,0,3;1,2,2,2;0,4,1,4;0,1,0,2;0,2,0,3;1,1,2,1;0,3,0,4;1,4,2,4;0,3,0,4;0,3,1,3;0,6,0,7;0,6,1,6;1,2,1,3;2,4,2,5;1,4,1,5;2,6,2,7;3,0,3,1", 1230, 0, false)]
    [InlineData(8, 31337u, "easy", "0,3,1,3;0,2,0,3;0,6,1,6;0,7,1,7;2,3,3,3;0,5,1,5;1,5,1,6;0,4,1,4;0,4,0,5;2,2,2,3;0,0,0,1;2,0,3,0;0,3,1,3;0,3,0,4;1,1,2,1;2,6,2,7;0,5,1,5;0,5,1,5;0,4,0,5;2,6,3,6;0,5,1,5;1,6,2,6;1,6,2,6;1,7,2,7;2,4,2,5;1,5,1,6;0,3,1,3", 1320, 0, false)]
    [InlineData(17, 123456789u, "normal", "1,2,2,2;1,0,1,1;0,3,0,4;1,3,2,3;1,6,1,7;2,0,3,0;1,2,1,3;0,0,0,1;0,1,0,2;1,0,1,1;2,2,2,3;1,2,1,3;2,3,2,4;0,2,0,3;1,2,2,2;0,3,0,4;1,0,1,1;1,1,1,2;1,0,1,1;0,2,1,2;0,2,1,2;0,3,1,3;0,1,1,1;1,1,1,2;1,0,1,1;1,2,1,3", 1380, 0, false)]
    [InlineData(36, 987654321u, "hard", "0,2,1,2;0,3,1,3;0,2,1,2;0,6,1,6;0,5,1,5;2,0,2,1;0,3,1,3;0,2,1,2;4,2,5,2;0,0,1,0;1,1,2,1;1,0,1,1;1,2,2,2;2,2,3,2;3,4,4,4;2,3,3,3;1,5,1,6;1,3,2,3;2,1,2,2;2,4,2,5;2,4,3,4;2,5,3,5;0,2,0,3;0,6,0,7;1,6,1,7;1,4,2,4;1,3,2,3;0,4,0,5;1,6,1,7;2,3,2,4;0,4,1,4", 1330, 0, false)]
    [InlineData(39, 42u, "easy", "0,3,1,3;0,1,0,2;0,4,1,4;0,1,0,2;0,1,1,1;0,5,1,5;2,0,3,0;0,3,0,4;1,1,1,2;2,1,3,1;0,0,0,1;0,3,1,3;0,1,1,1;1,2,2,2;1,3,1,4;2,1,2,2;0,4,1,4;1,4,1,5;0,5,1,5;2,4,2,5;0,1,0,2;1,5,2,5;0,3,1,3;0,4,1,4;1,3,1,4;0,4,0,5;0,4,1,4;1,2,2,2;1,5,2,5;1,4,2,4;3,0,4,0;0,0,1,0;2,0,2,1;0,1,1,1;0,0,0,1;3,1,3,2;0,2,1,2;2,0,2,1;1,1,1,2;0,1,1,1;0,1,0,2;2,1,3,1;1,3,1,4", 2280, 0, false)]
    public void Server_replay_matches_the_browser_engine(int level, uint seed, string mode, string moves, int score, int stars, bool won)
    {
        var r = Match3.Play(Match3.Find(level)!, seed, mode, Moves(moves));
        Assert.True(r.Valid);
        Assert.Equal(score, r.Score);
        Assert.Equal(stars, r.Stars);
        Assert.Equal(won, r.Won);
    }

    [Fact]
    public void Same_seed_same_board()
    {
        var a = new Match3.Game(Match3.Find(3)!, 777, "normal");
        var b = new Match3.Game(Match3.Find(3)!, 777, "normal");
        for (var r = 0; r < Match3.H; r++)
            for (var c = 0; c < Match3.W; c++) Assert.Equal(a.G[r, c]!.C, b.G[r, c]!.C);
        Assert.True(a.HasMove());
    }

    [Fact]
    public void An_illegal_move_makes_the_round_invalid()
    {
        var level = Match3.Find(1)!;
        Assert.False(Match3.Play(level, 12345, "normal", [[0, 0, 5, 5]]).Valid);      // not neighbours
        Assert.False(Match3.Play(level, 12345, "normal", [[0, 0, 0]]).Valid);          // malformed
        Assert.False(Match3.Play(level, 12345, "normal", Enumerable.Repeat(new[] { 0, 0, 0, 1 }, 61).ToList()).Valid);   // too many
    }

    [Fact]
    public void Mode_string_round_trips_and_fits_the_column()
    {
        var m = Match3.ModeString("normal", 8, uint.MaxValue);
        Assert.True(m.Length <= 30);
        Assert.Equal((8, uint.MaxValue), Match3.ParseMode(m));
        Assert.Equal("normal", GameXp.ModeOf(m));
        Assert.Equal(5, Match3.RequestedLevel("lvl-hard,m3L5"));
    }

    [Fact]
    public async Task Server_sets_the_score_and_unlocks_the_next_level()
    {
        using var t = new TestDb();
        var u = t.AddUser("m3@test.kz");
        var svc = Rounds.Service(t.Db);

        // level 5 is locked: the server deals level 1
        var s = (await svc.StartAsync(u.Id, "match3", "lvl-normal,m3L5"))!;
        Assert.Equal(1, Match3.ParseMode(s.Mode)!.Value.Level);

        // a forged result with no moves: nothing is won, whatever the client says
        s.StartedAt = DateTime.UtcNow.AddMinutes(-5);
        await t.Db.SaveChangesAsync();
        var forged = await svc.FinishAsync(u.Id, new(s.Id, 999_999, 3, true, true, 80, null, "test", []));
        Assert.True(forged.Ok);
        Assert.Equal(0, forged.Total);
        Assert.False(t.Db.GameSessions.Find(s.Id)!.Win);

        // a real win (a known seed and the moves the browser made)
        var s2 = (await svc.StartAsync(u.Id, "match3", "lvl-normal,m3L1"))!;
        s2.Mode = Match3.ModeString("normal", 1, 12345u);
        s2.StartedAt = DateTime.UtcNow.AddMinutes(-5); s2.IsGameOfDay = false;
        await t.Db.SaveChangesAsync();
        var ok = await svc.FinishAsync(u.Id, new(s2.Id, 5, 0, false, false, 0, null, "test", [[0,4,1,4], [1,0,1,1], [0,3,0,4], [0,2,1,2], [0,0,1,0], [0,2,0,3], [0,6,0,7], [0,4,0,5], [1,1,1,2], [1,1,2,1], [1,1,1,2], [1,3,1,4], [1,5,2,5]]));
        Assert.True(ok.Ok);
        Assert.True(ok.Total > 0);
        var row = t.Db.GameSessions.Find(s2.Id)!;
        Assert.True(row.Win);
        Assert.Equal(1160, row.Score);
        Assert.Equal(1, row.Stars);

        // the same round can't be paid twice
        var again = await svc.FinishAsync(u.Id, new(s2.Id, 5, 0, false, false, 0, null, "test", []));
        Assert.False(again.Ok);

        // level 2 is open now
        Assert.Equal(2, Match3.Unlocked(await svc.Match3BestAsync(u.Id)));
        var s3 = (await svc.StartAsync(u.Id, "match3", "m3L2"))!;
        Assert.Equal(2, Match3.ParseMode(s3.Mode)!.Value.Level);
    }

    [Fact]
    public void Lost_levels_pay_only_when_played_out()
    {
        Assert.Equal(0, Match3.BaseXp(new(true, false, 500, 0, 5, 10, 3, Over: false), 80));
        Assert.Equal(7, Match3.BaseXp(new(true, false, 500, 0, 5, 10, 20, Over: true), 80));
        Assert.Equal(80, Match3.BaseXp(new(true, true, 3000, 3, 10, 10, 12, Over: true), 80));
    }

    [Fact]
    public void Every_level_is_well_formed_and_winnable()
    {
        Assert.Equal(40, Match3.Levels.Length);
        Assert.Equal(Enumerable.Range(1, 40), Match3.Levels.Select(l => l.Id));
        foreach (var l in Match3.Levels)
        {
            Assert.InRange(l.Colors, 4, 6);
            Assert.True(l.Star2 < l.Star3, $"level {l.Id} stars");
            Assert.All(l.Ice.Concat(l.Thick ?? []), p => { Assert.InRange(p.R, 0, 7); Assert.InRange(p.C, 0, 7); });
            Assert.Equal(l.Ice.Length, l.Ice.Distinct().Count());
            if (l.Goal == Match3.Goal.Ice) Assert.True(l.IceTotal > 0); else Assert.True(l.Target > 0);
            if (l.Goal == Match3.Goal.Collect) Assert.InRange(l.Color, 0, l.Colors - 1);
            // a greedy player (best progress, then score, one move ahead) wins it on at least one of 12 boards
            var won = false;
            for (uint seed = 1; seed <= 12 && !won; seed++)
            {
                var g = new Match3.Game(l, seed * 2654435761u, "easy");
                while (!g.Over)
                {
                    Match3.Game? best = null; long bv = long.MinValue;
                    for (var r = 0; r < 8; r++)
                        for (var c = 0; c < 8; c++)
                            foreach (var (dr, dc) in new[] { (0, 1), (1, 0) })
                            {
                                if (r + dr > 7 || c + dc > 7) continue;
                                var t = g.Clone();
                                if (!t.Move(r, c, r + dr, c + dc)) continue;
                                var v = t.Progress * 10000L + t.Score;
                                if (v > bv) { bv = v; best = t; }
                            }
                    if (best == null) break;
                    g = best;
                }
                won = g.Won;
            }
            Assert.True(won, $"level {l.Id} was never won");
        }
    }

    [Fact]
    public void Double_ice_needs_two_clears()
    {
        var l = Match3.Find(17)!;
        Assert.Equal(l.Ice.Length + 4, l.IceTotal);
        Assert.Equal(2, l.Layers()[3, 3]);
        Assert.Equal(1, l.Layers()[1, 1]);
        Assert.Equal(l.IceTotal, new Match3.Game(l, 5, "normal").Target);
    }
}
