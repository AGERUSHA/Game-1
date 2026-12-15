using System.Text.Json;
using Game1.Services;

namespace Game1.Tests;

/// <summary>"Spy" party game: the concept never reaches the spy, chain of questions, early vote, the spy's guess.</summary>
public class SpyGameTests
{
    private static readonly List<PartyQuestion> Questions =
    [
        new(1, "sql.join", "JOIN", "Which JOIN keeps every row of the left table?", ["INNER", "LEFT", "CROSS", "SELF"], 1, "LEFT keeps unmatched left rows."),
        new(2, "sql.group", "GROUP BY", "What filters groups?", ["WHERE", "HAVING", "ORDER BY", "LIMIT"], 1, "HAVING filters groups."),
        new(3, "sql.index", "Index", "What speeds up lookups?", ["Index", "View", "Trigger", "Cursor"], 0, "An index speeds up lookups."),
        new(4, "sql.key", "Primary key", "What identifies a row?", ["Foreign key", "Primary key", "Check", "Default"], 1, null),
        new(5, "sql.null", "NULL", "What does NULL mean?", ["Zero", "Unknown", "Empty string", "False"], 1, null),
        new(6, "sql.tx", "Transaction", "All or nothing?", ["Transaction", "View", "Index", "Cursor"], 0, null),
        new(7, "sql.view", "View", "A stored query?", ["View", "Table", "Key", "Index"], 0, null),
    ];

    private static (PartyRoom Room, SpyGame Game) Start(int players = 5)
    {
        var room = new PartyRoom { Code = "SPY234", GameId = "spy", HostId = 1, Questions = Questions, Status = "playing" };
        for (var id = 1; id <= players; id++)
        {
            var p = new PartyPlayer { UserId = id, Name = "P" + id };
            p.Connections.Add("c" + id);
            room.Players.Add(p);
        }
        var game = (SpyGame)PartyGame.Create(room);
        room.Game = game;
        game.Start();
        return (room, game);
    }

    private static JsonElement View(PartyGame g, PartyPlayer? p) => JsonSerializer.SerializeToElement(g.View(p));
    private static JsonElement J(object o) => JsonSerializer.SerializeToElement(o);

    private static int SpyOf(PartyRoom room, PartyGame g) => room.Players.Single(p => View(g, p).GetProperty("isSpy").GetBoolean()).UserId;
    private static string ConceptOf(PartyRoom room, PartyGame g, int spy) => View(g, room.Players.First(p => p.UserId != spy)).GetProperty("card").GetString()!;

    /// <summary>The spy's view must never carry the concept outside the six guess options.</summary>
    private static void AssertSpyBlind(PartyRoom room, PartyGame g, int spy)
    {
        var v = View(g, room.Player(spy));
        Assert.Equal(JsonValueKind.Null, v.GetProperty("card").ValueKind);
        Assert.Equal(JsonValueKind.Null, v.GetProperty("concept").ValueKind);
        Assert.Equal(JsonValueKind.Null, v.GetProperty("spy").ValueKind);
        Assert.Equal(JsonValueKind.Null, v.GetProperty("note").ValueKind);
        var concept = ConceptOf(room, g, spy);
        var withoutOptions = v.ToString().Replace(v.GetProperty("guessOptions").ToString(), "");
        Assert.DoesNotContain(concept, withoutOptions);
    }

    [Fact]
    public void Exactly_one_spy_and_everyone_else_holds_the_same_concept()
    {
        var (room, g) = Start(6);
        var spy = SpyOf(room, g);
        var cards = room.Players.Where(p => p.UserId != spy).Select(p => View(g, p).GetProperty("card").GetString()).Distinct().ToList();
        Assert.Single(cards);
        Assert.False(string.IsNullOrEmpty(cards[0]));
        // a watcher sees neither the concept nor the spy
        var w = View(g, null);
        Assert.Equal(JsonValueKind.Null, w.GetProperty("card").ValueKind);
        Assert.Equal(JsonValueKind.Null, w.GetProperty("spy").ValueKind);
    }

    [Fact]
    public void Spy_never_sees_the_concept_through_the_whole_chain()
    {
        var (room, g) = Start();
        var spy = SpyOf(room, g);
        AssertSpyBlind(room, g, spy);
        Assert.Equal(6, View(g, room.Player(spy)).GetProperty("guessOptions").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, View(g, room.Players.First(p => p.UserId != spy)).GetProperty("guessOptions").ValueKind);

        for (var turn = 0; turn < 4; turn++)
        {
            var asker = View(g, null).GetProperty("asker").GetInt32();
            var to = room.Players.First(p => p.UserId != asker).UserId;
            Assert.Null(g.Intent(room.Player(asker)!, "ask", J(new { target = to, text = "Is it about tables?" })));
            Assert.Equal("answer", g.Phase);
            AssertSpyBlind(room, g, spy);
            Assert.Null(g.Intent(room.Player(to)!, "answer", J(new { text = "Kind of, yes." })));
            Assert.Equal("ask", g.Phase);
            Assert.Equal(to, View(g, null).GetProperty("asker").GetInt32());   // whoever answered asks next
            AssertSpyBlind(room, g, spy);
        }
        Assert.Equal(4, View(g, null).GetProperty("chain").GetArrayLength());
    }

    [Fact]
    public void Naming_the_concept_in_a_question_is_refused()
    {
        var (room, g) = Start();
        var spy = SpyOf(room, g);
        var concept = ConceptOf(room, g, spy);
        var asker = View(g, null).GetProperty("asker").GetInt32();
        var to = room.Players.First(p => p.UserId != asker).UserId;
        Assert.Equal("named", g.Intent(room.Player(asker)!, "ask", J(new { target = to, text = $"Is it {concept.ToLowerInvariant()}?" })));
        Assert.Equal("ask", g.Phase);
        // only the asker may ask
        var other = room.Players.First(p => p.UserId != asker);
        Assert.Equal("phase", g.Intent(other, "ask", J(new { target = asker, text = "Me first?" })));
    }

    [Fact]
    public void Right_guess_wins_for_the_spy_and_wrong_guess_loses()
    {
        foreach (var right in new[] { true, false })
        {
            var (room, g) = Start();
            var spy = SpyOf(room, g);
            var concept = ConceptOf(room, g, spy);
            var options = View(g, room.Player(spy)).GetProperty("guessOptions").EnumerateArray().Select(x => x.GetString()).ToList();
            var index = right ? options.IndexOf(concept) : options.FindIndex(o => o != concept);
            // only the spy can guess
            Assert.Equal("phase", g.Intent(room.Players.First(p => p.UserId != spy), "guess", J(new { index })));
            Assert.Null(g.Intent(room.Player(spy)!, "guess", J(new { index })));
            Assert.Equal("reveal", g.Phase);
            Assert.Equal(right, View(g, null).GetProperty("spyWon").GetBoolean());
            Assert.Equal(right ? 250 : 0, room.Player(spy)!.Score);
            Assert.Equal(right ? 0 : 100, room.Players.First(p => p.UserId != spy).Score);
            Assert.Equal(right ? 0 : 1, g.Mistakes.Count);
        }
    }

    [Fact]
    public void Early_vote_can_be_called_once_and_catching_the_spy_wins_for_the_group()
    {
        var (room, g) = Start();
        var spy = SpyOf(room, g);
        var caller = room.Players.First(p => p.UserId != spy);
        Assert.Null(g.Intent(caller, "accuse", J(new { })));
        Assert.Equal("vote", g.Phase);
        foreach (var p in room.Players)
            Assert.Null(g.Intent(p, "vote", J(new { target = p.UserId == spy ? room.Players.First(x => x.UserId != spy).UserId : spy })));
        Assert.Equal("reveal", g.Phase);
        Assert.False(View(g, null).GetProperty("spyWon").GetBoolean());
        Assert.Equal(150, caller.Score);   // group win + right vote
        // the reveal shows the spy and the concept to everyone
        var v = View(g, room.Player(spy));
        Assert.Equal(spy, v.GetProperty("spy").GetInt32());
        Assert.Equal(ConceptOf(room, g, spy), v.GetProperty("concept").GetString());
    }

    [Fact]
    public void A_wrong_vote_lets_the_spy_win_and_the_cry_is_once_per_player()
    {
        var (room, g) = Start();
        var spy = SpyOf(room, g);
        var innocent = room.Players.First(p => p.UserId != spy);
        var caller = room.Players.Last(p => p.UserId != spy);
        Assert.Null(g.Intent(caller, "accuse", J(new { })));
        foreach (var p in room.Players)
            Assert.Null(g.Intent(p, "vote", J(new { target = p.UserId == innocent.UserId ? caller.UserId : innocent.UserId })));
        Assert.True(View(g, null).GetProperty("spyWon").GetBoolean());
        Assert.Equal(250, room.Player(spy)!.Score);

        // a fresh game: the same player can't cry twice
        var (room2, g2) = Start();
        var p1 = room2.Players[0];
        Assert.Null(g2.Intent(p1, "accuse", J(new { })));
        Assert.Equal("used", g2.Intent(p1, "accuse", J(new { })));
    }
}
