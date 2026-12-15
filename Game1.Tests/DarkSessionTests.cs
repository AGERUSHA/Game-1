using System.Text.Json;
using Game1.Services;

namespace Game1.Tests;

/// <summary>"Dark session": roles stay secret, night powers depend on the night answer, the cell log, votes and the end.</summary>
public class DarkSessionTests
{
    private static readonly List<PartyQuestion> Questions =
    [
        new(1, "sql.join", "JOIN", "Which JOIN keeps every row of the left table?", ["INNER", "LEFT", "CROSS", "SELF"], 1, null),
        new(2, "sql.group", "GROUP BY", "What filters groups?", ["WHERE", "HAVING", "ORDER BY", "LIMIT"], 1, null),
        new(3, "sql.index", "Index", "What speeds up lookups?", ["Index", "View", "Trigger", "Cursor"], 0, null),
    ];

    private sealed record Table(PartyRoom Room, DarkGame Game)
    {
        public PartyPlayer P(int id) => Room.Player(id)!;
        public string RoleOf(int id) => Game.RoleOf(id)!;
        public List<int> With(string role) => Room.Players.Where(p => Game.RoleOf(p.UserId) == role).Select(p => p.UserId).ToList();
        public JsonElement View(int? id) => JsonSerializer.SerializeToElement(Game.View(id is int i ? Room.Player(i) : null));
        public int Correct => Questions.First(q => q.Text == View(Room.Players.First(p => Game.IsAlive(p.UserId)).UserId).GetProperty("question").GetProperty("Text").GetString()).Correct;
    }

    private static Table Start(int players = 7)
    {
        var room = new PartyRoom { Code = "DRK234", GameId = "dark", HostId = 1, Questions = Questions, Status = "playing" };
        for (var id = 1; id <= players; id++)
        {
            var p = new PartyPlayer { UserId = id, Name = "P" + id };
            p.Connections.Add("c" + id);
            room.Players.Add(p);
        }
        var game = (DarkGame)PartyGame.Create(room);
        room.Game = game;
        game.Start();
        return new(room, game);
    }

    private static JsonElement J(object o) => JsonSerializer.SerializeToElement(o);

    /// <summary>Everyone alive answers (right unless listed), then the roles act.</summary>
    private static void Night(Table t, int? victim, int? protect = null, int? check = null, params int[] wrong)
    {
        var right = t.Correct;
        foreach (var id in t.Room.Players.Select(p => p.UserId).Where(t.Game.IsAlive))
            Assert.Null(t.Game.Intent(t.P(id), "answer", J(new { index = wrong.Contains(id) ? (right + 1) % 4 : right })));
        foreach (var h in t.With(DarkGame.Hacker).Where(t.Game.IsAlive))
            if (victim is int v) Assert.Null(t.Game.Intent(t.P(h), "hack", J(new { target = v })));
        var admin = t.With(DarkGame.Admin).FirstOrDefault(t.Game.IsAlive);
        // by default the Admin guards someone else (themself only once a game)
        var guard = protect ?? t.Room.Players.Select(p => p.UserId).First(id => id != admin && id != victim && t.Game.IsAlive(id));
        if (admin != 0 && t.Game.Phase == "night") Assert.Null(t.Game.Intent(t.P(admin), "protect", J(new { target = guard })));
        var auditor = t.With(DarkGame.Auditor).FirstOrDefault(t.Game.IsAlive);
        if (auditor != 0 && t.Game.Phase == "night") Assert.Null(t.Game.Intent(t.P(auditor), "check", J(new { target = check ?? t.Room.Players.First(p => p.UserId != auditor && t.Game.IsAlive(p.UserId)).UserId })));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(8, 2)]
    [InlineData(12, 3)]
    public void Roles_are_dealt_by_the_table_size(int players, int hackers)
    {
        var t = Start(players);
        Assert.Equal(hackers, t.With(DarkGame.Hacker).Count);
        Assert.Single(t.With(DarkGame.Admin));
        Assert.Single(t.With(DarkGame.Auditor));
        Assert.Single(t.With(DarkGame.Tester));
        Assert.Equal("night", t.Game.Phase);
    }

    [Fact]
    public void Only_hackers_see_each_other_and_nobody_sees_all_roles()
    {
        var t = Start(9);
        var hackers = t.With(DarkGame.Hacker);
        foreach (var p in t.Room.Players)
        {
            var v = t.View(p.UserId);
            Assert.Equal(t.RoleOf(p.UserId), v.GetProperty("role").GetString());
            Assert.Equal(JsonValueKind.Null, v.GetProperty("roles").ValueKind);
            if (hackers.Contains(p.UserId))
                Assert.Equal(hackers.Where(h => h != p.UserId).OrderBy(x => x), v.GetProperty("partners").EnumerateArray().Select(x => x.GetInt32()).OrderBy(x => x));
            else
            {
                Assert.Equal(JsonValueKind.Null, v.GetProperty("partners").ValueKind);
                Assert.Equal(JsonValueKind.Null, v.GetProperty("hackPicks").ValueKind);
                Assert.Equal(JsonValueKind.Null, v.GetProperty("hackerCells").ValueKind);
            }
        }
        Assert.Equal(JsonValueKind.Null, t.View(null).GetProperty("role").ValueKind);
    }

    [Fact]
    public void Hackers_channel_and_the_knocked_out_chat_never_reach_others()
    {
        var t = Start(7);
        var hacker = t.With(DarkGame.Hacker)[0];
        var student = t.Room.Players.First(p => t.RoleOf(p.UserId) != DarkGame.Hacker).UserId;
        // night: hackers talk in their channel, the others are quiet
        Assert.Equal("hackers", t.Game.ChatChannel(t.P(hacker), "all"));
        Assert.Null(t.Game.ChatChannel(t.P(student), "all"));
        var line = new ChatLine(hacker, "h", "kill P3", null, 0, "hackers", DateTime.UtcNow);
        Assert.True(t.Game.CanSee(line, t.P(hacker)));
        Assert.False(t.Game.CanSee(line, t.P(student)));
        Assert.False(t.Game.CanSee(line, null));
        Assert.Null(t.Game.Intent(t.P(hacker), "hchat", J(new { text = "secret plan" })));
        Assert.DoesNotContain("secret plan", JsonSerializer.Serialize(t.Game.View(t.P(student))));
        Assert.Contains("secret plan", JsonSerializer.Serialize(t.Game.View(t.P(hacker))));

        // a hacked player talks only to the knocked-out
        Night(t, victim: student, protect: hacker);
        Assert.False(t.Game.IsAlive(student));
        Assert.Equal("dead", t.Game.ChatChannel(t.P(student), "all"));
        var dead = new ChatLine(student, "s", "it's P1!", null, 0, "dead", DateTime.UtcNow);
        Assert.False(t.Game.CanSee(dead, t.P(hacker)));
        Assert.True(t.Game.CanSee(dead, t.P(student)));
        Assert.Equal("out", t.Game.Intent(t.P(student), "vote", J(new { target = hacker })));
    }

    [Fact]
    public void Admin_saves_only_after_a_right_night_answer()
    {
        foreach (var adminRight in new[] { true, false })
        {
            var t = Start(7);
            var admin = t.With(DarkGame.Admin)[0];
            var victim = t.With(DarkGame.Student)[0];
            Night(t, victim, protect: victim, wrong: adminRight ? [] : [admin]);
            Assert.Equal("morning", t.Game.Phase);
            Assert.Equal(adminRight, t.Game.IsAlive(victim));
            Assert.Equal(adminRight, t.View(admin).GetProperty("last").GetProperty("saved").GetBoolean());
        }
    }

    [Fact]
    public void Auditor_learns_the_truth_only_after_a_right_answer_and_only_privately()
    {
        var t = Start(7);
        var auditor = t.With(DarkGame.Auditor)[0];
        var hacker = t.With(DarkGame.Hacker)[0];
        var victim = t.With(DarkGame.Student)[0];
        Night(t, victim, check: hacker, wrong: [hacker]);
        var mine = t.View(auditor).GetProperty("last");
        Assert.True(mine.GetProperty("audit").GetProperty("isHacker").GetBoolean());
        Assert.Equal(hacker, mine.GetProperty("audit").GetProperty("target").GetInt32());
        // the hacker answered wrong: a dirty trace on the hacker's cell, seen by the auditor only
        Assert.Single(mine.GetProperty("dirty").EnumerateArray());
        var other = t.View(t.With(DarkGame.Student)[1]).GetProperty("last");
        Assert.Equal(JsonValueKind.Null, other.GetProperty("audit").ValueKind);
        Assert.Equal(JsonValueKind.Null, other.GetProperty("dirty").ValueKind);

        var t2 = Start(7);
        Night(t2, t2.With(DarkGame.Student)[0], check: t2.With(DarkGame.Hacker)[0], wrong: [t2.With(DarkGame.Auditor)[0]]);
        Assert.Equal(JsonValueKind.Null, t2.View(t2.With(DarkGame.Auditor)[0]).GetProperty("last").GetProperty("audit").ValueKind);
    }

    [Fact]
    public void The_injected_bug_shows_in_the_cell_log_from_the_hackers_cell()
    {
        var t = Start(7);
        var hacker = t.With(DarkGame.Hacker)[0];
        var target = t.With(DarkGame.Student)[0];
        var hv = t.View(hacker);
        var hackerCell = hv.GetProperty("myCell").GetString()![0];
        var targetCell = t.View(target).GetProperty("myCell").GetString()!;
        // hackers can't edit their own crew's cells
        Assert.Equal("bad", t.Game.Intent(t.P(hacker), "swap", J(new { cell = hackerCell.ToString() })));
        Assert.Null(t.Game.Intent(t.P(hacker), "swap", J(new { cell = targetCell })));
        Night(t, victim: t.With(DarkGame.Student)[1]);
        var last = t.View(target).GetProperty("last");
        Assert.Equal(hackerCell.ToString(), last.GetProperty("swapFrom").GetString());
        Assert.Equal(targetCell, last.GetProperty("swapTo").GetString());
        var edited = last.GetProperty("cells").EnumerateArray().Single(c => c.GetProperty("edited").GetBoolean());
        Assert.Equal(targetCell, edited.GetProperty("cell").GetString());
        Assert.False(edited.GetProperty("ok").GetBoolean());   // a right answer turned wrong — the evidence
    }

    [Fact]
    public void Voting_out_the_last_hacker_wins_for_the_students()
    {
        var t = Start(6);
        var hacker = t.With(DarkGame.Hacker)[0];
        Night(t, victim: t.With(DarkGame.Student)[0], protect: t.With(DarkGame.Admin)[0]);
        Assert.Equal("morning", t.Game.Phase);
        // tester tells everyone how many hackers are left, once
        var tester = t.With(DarkGame.Tester)[0];
        Assert.Null(t.Game.Intent(t.P(tester), "tests", J(new { })));
        Assert.Equal(1, t.View(null).GetProperty("testerReport").GetInt32());
        Assert.Equal("phase", t.Game.Intent(t.P(tester), "tests", J(new { })));

        t.Game.Tick(DateTime.UtcNow.AddMinutes(1));   // morning → discuss
        t.Game.Tick(DateTime.UtcNow.AddMinutes(3));   // discuss → vote
        Assert.Equal("vote", t.Game.Phase);
        foreach (var id in t.Room.Players.Select(p => p.UserId).Where(t.Game.IsAlive))
            Assert.Null(t.Game.Intent(t.P(id), "vote", J(new { target = id == hacker ? t.With(DarkGame.Admin)[0] : hacker })));
        Assert.Equal("lastword", t.Game.Phase);
        Assert.Null(t.Game.Intent(t.P(hacker), "word", J(new { text = "It wasn't me!" })));
        Assert.Equal("reveal", t.Game.Phase);
        var end = t.View(t.With(DarkGame.Student)[1]);
        Assert.Equal("students", end.GetProperty("winner").GetString());
        Assert.Equal(DarkGame.Hacker, end.GetProperty("roles").GetProperty(hacker.ToString()).GetString());
        Assert.True(t.P(t.With(DarkGame.Student)[1]).Score >= 200);
        Assert.Equal("It wasn't me!", end.GetProperty("lastWord").GetString());
    }

    [Fact]
    public void Hackers_win_when_they_are_as_many_as_the_rest()
    {
        var t = Start(6);   // 1 hacker vs 5
        var hacker = t.With(DarkGame.Hacker)[0];
        // nights without protection of the victim: 5 → 4 → … until 1 vs 1
        for (var guard = 0; guard < 40 && t.Game.Phase != "reveal"; guard++)
        {
            if (t.Game.Phase == "night")
            {
                var victim = t.Room.Players.Select(p => p.UserId).First(id => id != hacker && t.Game.IsAlive(id));
                Night(t, victim);
            }
            else t.Game.Tick(DateTime.UtcNow.AddMinutes(5));   // nobody votes: the day passes
        }
        Assert.Equal("hackers", t.View(hacker).GetProperty("winner").GetString());
    }
}
