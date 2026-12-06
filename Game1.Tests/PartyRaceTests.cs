using System.Text.Json;
using Game1.Services;

namespace Game1.Tests;

/// <summary>Code Run, Code Battle 3×3 and Memory duel: server rules, hidden information and the end of the game.</summary>
public class PartyRaceTests
{
    private static readonly List<PartyQuestion> Questions =
    [
        new(1, "sql.join", "JOIN", "Which JOIN keeps every row of the left table?", ["INNER", "LEFT", "CROSS", "SELF"], 1, "LEFT keeps unmatched left rows."),
        new(2, "sql.group", "GROUP BY", "What filters groups?", ["WHERE", "HAVING", "ORDER BY", "LIMIT"], 1, null),
        new(3, "sql.index", "Index", "What speeds up lookups?", ["Index", "View", "Trigger", "Cursor"], 0, null),
        new(4, "sql.key", "Primary key", "What identifies a row?", ["Foreign key", "Primary key", "Check", "Default"], 1, null),
        new(5, "sql.null", "NULL", "What does NULL mean?", ["Zero", "Unknown", "Empty string", "False"], 1, null),
        new(6, "sql.tx", "Transaction", "All or nothing?", ["Transaction", "View", "Index", "Cursor"], 0, null),
        new(7, "sql.view", "View", "A stored query?", ["View", "Table", "Key", "Index"], 0, null),
    ];

    private static (PartyRoom Room, T Game) Start<T>(string id, int players) where T : PartyGame
    {
        var room = new PartyRoom { Code = "RUN234", GameId = id, HostId = 1, Questions = Questions, Status = "playing" };
        for (var u = 1; u <= players; u++)
        {
            var p = new PartyPlayer { UserId = u, Name = "P" + u };
            p.Connections.Add("c" + u);
            room.Players.Add(p);
        }
        var game = (T)PartyGame.Create(room);
        room.Game = game;
        game.Start();
        return (room, game);
    }

    private static JsonElement View(PartyGame g, PartyPlayer? p) => JsonSerializer.SerializeToElement(g.View(p));
    private static JsonElement J(object o) => JsonSerializer.SerializeToElement(o);
    private static PartyQuestion ByText(string text) => Questions.Single(q => q.Text == text);
    private static int RightFor(PartyGame g, PartyPlayer p) => ByText(View(g, p).GetProperty("question").GetProperty("Text").GetString()!).Correct;

    // ---------------------------------------------------------------- Code Run

    [Fact]
    public void Run_right_answers_move_forward_wrong_ones_back_with_a_penalty()
    {
        var (room, g) = Start<CodeRunGame>("run", 2);
        var p1 = room.Player(1)!;
        Assert.Null(g.Intent(p1, "answer", J(new { index = RightFor(g, p1) })));
        var pos = View(g, p1).GetProperty("lanes").EnumerateArray().Single(l => l.GetProperty("userId").GetInt32() == 1).GetProperty("pos").GetInt32();
        Assert.Equal(2, pos);   // answered at once: the fast double step

        var wrong = (RightFor(g, p1) + 1) % 4;
        Assert.Null(g.Intent(p1, "answer", J(new { index = wrong })));
        pos = View(g, p1).GetProperty("lanes").EnumerateArray().Single(l => l.GetProperty("userId").GetInt32() == 1).GetProperty("pos").GetInt32();
        Assert.Equal(1, pos);
        Assert.Equal("locked", g.Intent(p1, "answer", J(new { index = 0 })));   // penalty seconds
        Assert.Single(g.Mistakes);
    }

    [Fact]
    public void Run_ends_when_the_podium_is_full_and_pays_the_places()
    {
        var (room, g) = Start<CodeRunGame>("run", 2);
        foreach (var p in room.Players)
            while (!g.Finished && View(g, p).GetProperty("question").ValueKind != JsonValueKind.Null)
                Assert.Null(g.Intent(p, "answer", J(new { index = RightFor(g, p) })));
        Assert.True(g.Finished);
        // five fast answers (5 × 30) and the place points
        Assert.Equal(150 + 300, room.Player(1)!.Score);
        Assert.Equal(150 + 200, room.Player(2)!.Score);
    }

    // ---------------------------------------------------------------- Code Battle

    [Fact]
    public void Battle_hides_picks_until_the_reveal_and_scores_teams()
    {
        var (room, g) = Start<CodeBattleGame>("battle", 4);
        Assert.Equal(2, room.Players.Count(p => p.Team == 0));
        var first = room.Players[0];
        var right = RightFor(g, first);
        Assert.Null(g.Intent(first, "answer", J(new { index = right })));
        Assert.Equal("done", g.Intent(first, "answer", J(new { index = right })));
        Assert.Equal(JsonValueKind.Null, View(g, room.Players[1]).GetProperty("picks").ValueKind);
        Assert.Equal(JsonValueKind.Null, View(g, room.Players[1]).GetProperty("correct").ValueKind);

        // the team of the first player answers right, the other team wrong
        foreach (var p in room.Players.Skip(1)) g.Intent(p, "answer", J(new { index = p.Team == first.Team ? right : (right + 1) % 4 }));
        Assert.Equal("reveal", g.Phase);   // everyone answered: no waiting for the clock
        var v = View(g, first);
        Assert.Equal(4, v.GetProperty("picks").GetArrayLength());
        var scores = v.GetProperty("teamScore").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        Assert.True(scores[first.Team] >= 250);   // two right answers + the whole-team bonus
        Assert.Equal(0, scores[1 - first.Team]);
        Assert.Equal(2, g.Mistakes.Count);
    }

    // ---------------------------------------------------------------- Memory duel

    [Fact]
    public void Memory_keeps_faces_secret_and_only_the_current_player_flips()
    {
        var (room, g) = Start<MemoryDuelGame>("memory", 2);
        var v = View(g, room.Player(1));
        Assert.All(v.GetProperty("cards").EnumerateArray(), c => Assert.Equal(JsonValueKind.Null, c.GetProperty("text").ValueKind));
        var current = v.GetProperty("current").GetInt32();
        var other = room.Players.Single(p => p.UserId != current);
        Assert.Equal("turn", g.Intent(other, "flip", J(new { index = 0 })));
    }

    [Fact]
    public void Memory_is_played_to_the_end_with_a_winner()
    {
        var (room, g) = Start<MemoryDuelGame>("memory", 2);
        var seen = new Dictionary<int, string>();   // perfect memory of every face seen
        string? Pair(string text) => Questions.FirstOrDefault(q => q.Text == text)?.Options is { } o ? o[Questions.First(q => q.Text == text).Correct]
            : Questions.FirstOrDefault(q => q.Options[q.Correct] == text)?.Text;
        for (var guard = 0; guard < 200 && !g.Finished; guard++)
        {
            if (g.Phase == "peek") { g.Tick(DateTime.UtcNow.AddMinutes(1)); continue; }
            var v = View(g, null);
            var me = room.Player(v.GetProperty("current").GetInt32())!;
            var cards = v.GetProperty("cards").EnumerateArray().ToList();
            var closed = cards.Where(c => !c.GetProperty("up").GetBoolean()).Select(c => c.GetProperty("i").GetInt32()).ToList();
            // a known pair among the closed cards, else the first closed card
            var known = closed.Where(seen.ContainsKey).FirstOrDefault(i => closed.Any(j => j != i && seen.ContainsKey(j) && Pair(seen[i]) == seen[j]), -1);
            var a = known >= 0 ? known : closed.First(i => !seen.ContainsKey(i));
            Assert.Null(g.Intent(me, "flip", J(new { index = a })));
            var face = View(g, null).GetProperty("cards")[a].GetProperty("text").GetString()!;
            seen[a] = face;
            var match = closed.FirstOrDefault(j => j != a && seen.ContainsKey(j) && Pair(face) == seen[j], -1);
            var b = match >= 0 ? match : closed.Where(j => j != a).OrderBy(j => seen.ContainsKey(j)).First();
            Assert.Null(g.Intent(me, "flip", J(new { index = b })));
            seen[b] = View(g, null).GetProperty("cards")[b].GetProperty("text").GetString() ?? seen.GetValueOrDefault(b, "");
        }
        Assert.True(g.Finished);
        Assert.All(View(g, null).GetProperty("cards").EnumerateArray(), c => Assert.True(c.GetProperty("done").GetBoolean()));
        Assert.True(room.Players.Sum(p => p.Score) >= MemoryDuelGame.Pairs * 100);
    }

    // ---------------------------------------------------------------- Secret word

    [Fact]
    public void Secret_word_reaches_only_the_leader_and_a_guess_scores()
    {
        var (room, g) = Start<SecretWordGame>("secret", 3);
        var leaderId = View(g, null).GetProperty("leader").GetInt32();
        var leader = room.Player(leaderId)!;
        var word = View(g, leader).GetProperty("word").GetString()!;
        foreach (var p in room.Players.Where(p => p.UserId != leaderId)) Assert.Equal(JsonValueKind.Null, View(g, p).GetProperty("word").ValueKind);
        Assert.Equal(JsonValueKind.Null, View(g, null).GetProperty("word").ValueKind);

        Assert.Equal("named", g.Intent(leader, "hint", J(new { text = "it is " + word.ToLowerInvariant() })));
        Assert.Null(g.Intent(leader, "hint", J(new { text = "about tables" })));
        var guesser = room.Players.First(p => p.UserId != leaderId);
        Assert.Null(g.Intent(guesser, "guess", J(new { text = "nope" })));
        Assert.Null(g.Intent(guesser, "guess", J(new { text = " " + word.ToUpperInvariant() + "!" })));
        Assert.True(guesser.Score >= 100);
        Assert.Equal(50, leader.Score);
        Assert.Equal("done", g.Intent(guesser, "guess", J(new { text = word })));
        var last = room.Players.Single(p => p.UserId != leaderId && p != guesser);
        g.Intent(last, "guess", J(new { text = word }));
        Assert.Equal("reveal", g.Phase);   // everyone got it
    }

    // ---------------------------------------------------------------- Who am I?

    [Fact]
    public void Who_am_I_hides_the_word_from_the_hero_only()
    {
        var (room, g) = Start<WhoAmIGame>("whoami", 3);
        var heroId = View(g, null).GetProperty("hero").GetInt32();
        var hero = room.Player(heroId)!;
        Assert.Equal(JsonValueKind.Null, View(g, hero).GetProperty("word").ValueKind);
        Assert.Equal(JsonValueKind.Null, View(g, null).GetProperty("word").ValueKind);   // the spectator view too
        var helper = room.Players.First(p => p.UserId != heroId);
        var word = View(g, helper).GetProperty("word").GetString()!;

        Assert.Equal("phase", g.Intent(helper, "ask", J(new { text = "Am I a table?" })));
        Assert.Equal("phase", g.Intent(helper, "reply", J(new { value = "yes" })));   // no question yet
        Assert.Null(g.Intent(hero, "ask", J(new { text = "Am I about SQL?" })));
        Assert.Null(g.Intent(helper, "reply", J(new { value = "yes" })));
        Assert.Equal("bad", g.Intent(helper, "reply", J(new { value = "42" })));
        Assert.Equal(1, View(g, hero).GetProperty("questions")[0].GetProperty("yes").GetInt32());

        Assert.Null(g.Intent(hero, "guess", J(new { text = "wrong one" })));
        Assert.Equal("play", g.Phase);
        Assert.Null(g.Intent(hero, "guess", J(new { text = word })));
        Assert.Equal("reveal", g.Phase);
        Assert.True(hero.Score > 100);
        Assert.Equal(30, helper.Score);
    }

    [Fact]
    public void Who_am_I_ends_the_round_after_three_wrong_tries()
    {
        var (room, g) = Start<WhoAmIGame>("whoami", 2);
        var hero = room.Player(View(g, null).GetProperty("hero").GetInt32())!;
        for (var i = 0; i < WhoAmIGame.Tries; i++) g.Intent(hero, "guess", J(new { text = "zzz" + i }));
        Assert.Equal("reveal", g.Phase);
        Assert.Equal(0, hero.Score);
    }
}
