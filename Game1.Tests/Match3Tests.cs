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
}
