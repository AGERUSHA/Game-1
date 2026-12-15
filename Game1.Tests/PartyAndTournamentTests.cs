using System.Text;
using System.Text.Json;
using Game1.Hubs;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

/// <summary>Party games (server-side rules), Glicko-2, tournament brackets and their lifecycle on a real database.</summary>
public class PartyAndTournamentTests
{
    // ------------------------------------------------------------------ helpers

    private static readonly List<PartyQuestion> Questions =
    [
        new(1, "sql.join", "JOIN", "Which JOIN keeps every row of the left table?", ["INNER", "LEFT", "CROSS", "SELF"], 1, "LEFT keeps unmatched left rows."),
        new(2, "sql.group", "GROUP BY", "What filters groups?", ["WHERE", "HAVING", "ORDER BY", "LIMIT"], 1, null),
        new(3, "sql.index", "Index", "What speeds up lookups?", ["Index", "View", "Trigger", "Cursor"], 0, null),
        new(4, "sql.key", "Primary key", "What identifies a row?", ["Foreign key", "Primary key", "Check", "Default"], 1, null),
    ];

    private static PartyRoom Room(string game, params int[] players)
    {
        var room = new PartyRoom { Code = "ABC234", GameId = game, HostId = players[0], Questions = Questions, Status = "playing" };
        foreach (var id in players)
        {
            var p = new PartyPlayer { UserId = id, Name = "P" + id };
            p.Connections.Add("c" + id);
            room.Players.Add(p);
        }
        return room;
    }

    private static JsonElement J(object o) => JsonSerializer.SerializeToElement(o);

    // ------------------------------------------------------------------ Glicko-2

    [Fact]
    public void Glicko_winner_goes_up_loser_goes_down_and_uncertainty_shrinks()
    {
        var after = Glicko2.RateMatch(new Dictionary<int, (Glicko2.Player, int)> { [1] = (new(), 1), [2] = (new(), 2) });
        Assert.True(after[1].Rating > 1500);
        Assert.True(after[2].Rating < 1500);
        Assert.Equal(after[1].Rating - 1500, 1500 - after[2].Rating, 3);
        Assert.True(after[1].Rd < Glicko2.DefaultRd);
    }

    [Fact]
    public void Glicko_draw_between_equals_keeps_the_rating_and_idle_rd_grows()
    {
        var after = Glicko2.RateMatch(new Dictionary<int, (Glicko2.Player, int)> { [1] = (new(), 1), [2] = (new(), 1) });
        Assert.Equal(1500, after[1].Rating, 3);
        var idle = Glicko2.Rate(new Glicko2.Player(1600, 80, 0.06), []);
        Assert.True(idle.Rd > 80);
        Assert.Equal(1600, idle.Rating);
    }

    [Fact]
    public void Glicko_matches_the_example_from_glickmans_paper()
    {
        // Glickman (2012), section "Example of the Glicko-2 system": 1500/200 vs 1400/30 (win), 1550/100 (loss), 1700/300 (loss)
        var p = Glicko2.Rate(new Glicko2.Player(1500, 200, 0.06),
            [new(new(1400, 30), 1), new(new(1550, 100), 0), new(new(1700, 300), 0)]);
        Assert.Equal(1464.06, p.Rating, 1);
        Assert.Equal(151.52, p.Rd, 1);
        Assert.Equal(0.05999, p.Vol, 4);
    }

    // ------------------------------------------------------------------ brackets

    [Fact]
    public void Seed_order_pairs_best_with_worst()
    {
        Assert.Equal([1, 8, 4, 5, 2, 7, 3, 6], TournamentService.SeedOrder(8));
        Assert.Equal([1, 2], TournamentService.SeedOrder(2));
    }

    [Fact]
    public void First_round_gives_byes_to_the_best_seeds()
    {
        var pairs = TournamentService.FirstRound(5);
        Assert.Equal(4, pairs.Count);
        var byes = pairs.Where(p => p.A == null || p.B == null).Select(p => p.A ?? p.B).OrderBy(x => x).ToList();
        Assert.Equal([1, 2, 3], byes);
        Assert.Contains(pairs, p => (p.A, p.B) is (4, 5) or (5, 4));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    public void Round_robin_meets_everyone_exactly_once(int n)
    {
        var games = TournamentService.RoundRobin(n).SelectMany(r => r).Where(p => p.A != null && p.B != null)
            .Select(p => (Math.Min(p.A!.Value, p.B!.Value), Math.Max(p.A.Value, p.B.Value))).ToList();
        Assert.Equal(n * (n - 1) / 2, games.Count);
        Assert.Equal(games.Count, games.Distinct().Count());
        // nobody plays twice in one round
        foreach (var round in TournamentService.RoundRobin(n))
        {
            var ids = round.SelectMany(p => new[] { p.A, p.B }).Where(x => x != null).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
    }

    [Fact]
    public void Ranks_share_places_on_equal_scores()
    {
        var r = PartyRooms.Rank([(1, 300), (2, 100), (3, 300), (4, 0)]);
        Assert.Equal(1, r[1]); Assert.Equal(1, r[3]); Assert.Equal(3, r[2]); Assert.Equal(4, r[4]);
    }

    [Fact]
    public void Stored_results_are_read_back_in_rank_order()
    {
        var json = JsonSerializer.Serialize(new object[] { new { UserId = 7, Name = "B", Team = 1, Score = 50, rank = 2 }, new { UserId = 3, Name = "A", Team = 0, Score = 90, rank = 1 } });
        var rows = PartyResults.Parse(json);
        Assert.Equal([3, 7], rows.Select(x => x.UserId));
        Assert.Equal(90, rows[0].Score);
        Assert.Empty(PartyResults.Parse("not json"));
        Assert.Empty(PartyResults.Parse(null));
    }

    // ------------------------------------------------------------------ game rules

    [Fact]
    public void False_answer_scores_right_picks_and_fooled_players()
    {
        var room = Room("fake", 1, 2, 3);
        var game = (FakeAnswerGame)(room.Game = PartyGame.Create(room));
        game.Start();
        Assert.Equal("write", game.Phase);
        var shown = JsonSerializer.SerializeToElement(game.View(room.Player(1))).GetProperty("question").GetProperty("Text").GetString();
        var q = Questions.First(x => x.Text == shown);

        Assert.Equal("too_right", game.Intent(room.Player(1)!, "fake", J(new { text = q.Options[q.Correct] })));
        Assert.Equal("length", game.Intent(room.Player(1)!, "fake", J(new { text = new string('x', 200) })));
        Assert.Null(game.Intent(room.Player(1)!, "fake", J(new { text = "fake one" })));
        Assert.Null(game.Intent(room.Player(2)!, "fake", J(new { text = "fake two" })));
        Assert.Null(game.Intent(room.Player(3)!, "fake", J(new { text = "fake three" })));
        Assert.Equal("vote", game.Phase);   // everyone wrote → vote opens early

        var options = OptionsOf(game, room.Player(1)!);
        int Index(string text) => options.First(o => o.Text == text).I;
        Assert.Equal("own", game.Intent(room.Player(1)!, "vote", J(new { index = Index("fake one") })));
        Assert.Null(game.Intent(room.Player(1)!, "vote", J(new { index = Index(q.Options[q.Correct]) })));   // right: +100
        Assert.Null(game.Intent(room.Player(2)!, "vote", J(new { index = Index("fake one") })));               // fooled by 1: +50 to P1
        Assert.Null(game.Intent(room.Player(3)!, "vote", J(new { index = Index("fake one") })));               // fooled by 1: +50 to P1
        Assert.Equal("reveal", game.Phase);
        Assert.Equal(200, room.Player(1)!.Score);
        Assert.Equal(0, room.Player(2)!.Score);
        Assert.Equal(2, game.Mistakes.Count);
        Assert.Contains(game.GoodFakes, f => f.Text == "fake one");
    }

    private record Opt(int I, string Text);
    private static List<Opt> OptionsOf(PartyGame g, PartyPlayer p)
    {
        var el = JsonSerializer.SerializeToElement(g.View(p));
        return el.GetProperty("options").EnumerateArray().Select(o => new Opt(o.GetProperty("i").GetInt32(), o.GetProperty("text").GetString()!)).ToList();
    }

    [Fact]
    public void Interception_wrong_answer_locks_the_player_and_reopens_the_question()
    {
        var room = Room("buzz", 1, 2);
        var game = PartyGame.Create(room);
        game.Start();
        var view = JsonSerializer.SerializeToElement(game.View(room.Player(1)));
        var text = view.GetProperty("question").GetProperty("Text").GetString();
        var q = Questions.First(x => x.Text == text);
        var wrong = Enumerable.Range(0, q.Options.Length).First(i => i != q.Correct);

        Assert.Equal("phase", game.Intent(room.Player(1)!, "answer", J(new { index = q.Correct })));   // must buzz first
        Assert.Null(game.Intent(room.Player(1)!, "buzz", J(new { })));
        Assert.Equal("answer", game.Phase);
        Assert.Equal("phase", game.Intent(room.Player(2)!, "answer", J(new { index = q.Correct })));   // not their turn
        Assert.Null(game.Intent(room.Player(1)!, "answer", J(new { index = wrong })));
        Assert.Equal(-50, room.Player(1)!.Score);
        Assert.Equal("question", game.Phase);
        Assert.Equal("locked", game.Intent(room.Player(1)!, "buzz", J(new { })));
        Assert.Null(game.Intent(room.Player(2)!, "buzz", J(new { })));
        Assert.Null(game.Intent(room.Player(2)!, "answer", J(new { index = q.Correct })));
        Assert.True(room.Player(2)!.Score >= 100);
        Assert.Equal("reveal", game.Phase);
    }

    [Fact]
    public void Traitor_role_stays_secret_until_the_reveal()
    {
        var room = Room("traitor", 1, 2, 3, 4);
        var game = PartyGame.Create(room);
        game.Start();
        var traitorCount = 0;
        foreach (var p in room.Players)
        {
            var v = JsonSerializer.SerializeToElement(game.View(p));
            Assert.Equal(JsonValueKind.Null, v.GetProperty("traitor").ValueKind);
            Assert.Equal(JsonValueKind.Null, v.GetProperty("conceptA").ValueKind);
            if (v.GetProperty("isTraitor").GetBoolean()) traitorCount++;
        }
        Assert.Equal(1, traitorCount);
        // a clue that names the concept is refused
        var giver = JsonSerializer.SerializeToElement(game.View(null)).GetProperty("clueGiver").GetInt32();
        var card = JsonSerializer.SerializeToElement(game.View(room.Player(giver))).GetProperty("card").GetString()!;
        Assert.Equal("named", game.Intent(room.Player(giver)!, "clue", J(new { text = card })));
    }

    [Fact]
    public void Chat_filter_masks_swear_words_only()
    {
        Assert.Equal("what the ****", PartyRooms.Clean("what the fuck"));
        Assert.Equal("hello class", PartyRooms.Clean("hello class"));
    }

    // ------------------------------------------------------------------ tournament lifecycle on a database

    private sealed class NoHub : IHubContext<GameHub>
    {
        public IHubClients Clients { get; } = new C();
        public IGroupManager Groups => throw new NotSupportedException();
        private sealed class C : IHubClients
        {
            private static readonly P Proxy = new();
            public IClientProxy All => Proxy;
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Client(string connectionId) => Proxy;
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
            public IClientProxy Group(string groupName) => Proxy;
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
            public IClientProxy User(string userId) => Proxy;
            public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
        }
        private sealed class P : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }

    private static TournamentService Service(TestDb t)
    {
        var notifier = new Notifier(t.Db);
        return new TournamentService(t.Db, notifier, new Progression(t.Db, notifier), new NoHub());
    }

    [Fact]
    public async Task Playoff_of_three_runs_from_registration_to_a_champion()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("teacher@x.kz", "teacher");
        var course = t.AddCourse(teacher.Id);
        var s = new[] { t.AddUser("a@x.kz"), t.AddUser("b@x.kz"), t.AddUser("c@x.kz") };
        var outsider = t.AddUser("out@x.kz");
        foreach (var u in s) t.Db.Enrollments.Add(new Enrollment { UserId = u.Id, CourseId = course.Id });
        // the best-rated player gets seed 1 (and the bye)
        t.Db.PlayerRatings.Add(new PlayerRating { UserId = s[2].Id, Rating = 1800 });
        var tour = new Tournament { Title = "Cup", GameId = "fake", CourseId = course.Id, CreatedById = teacher.Id, PrizeXp = 100, StartsAt = DateTime.UtcNow };
        t.Db.Tournaments.Add(tour);
        t.Db.SaveChanges();
        var svc = Service(t);

        Assert.Equal((false, "course"), await svc.JoinAsync(tour, outsider));
        Assert.Equal((false, "role"), await svc.JoinAsync(tour, teacher));
        foreach (var u in s) Assert.True((await svc.JoinAsync(tour, u)).Ok);
        Assert.True((await svc.JoinAsync(tour, s[0])).Ok);   // joining twice is harmless
        Assert.Equal(3, t.Db.TournamentEntries.Count());

        Assert.True((await svc.StartAsync(tour)).Ok);
        Assert.Equal((false, "started"), await svc.StartAsync(tour));
        var matches = t.Db.TournamentMatches.Where(m => m.TournamentId == tour.Id).ToList();
        var bye = matches.Single(m => m.Round == 1 && m.Status == "done");
        Assert.Equal(s[2].Id, bye.WinnerId);
        var semi = matches.Single(m => m.Round == 1 && m.Status == "ready");
        var final = matches.Single(m => m.Round == 2);
        Assert.Equal(s[2].Id, final.PlayerA ?? final.PlayerB);   // the bye already fills the final

        await svc.ReportAsync(semi.Id, 1, [semi.PlayerA!.Value]);
        t.Db.ChangeTracker.Clear();
        final = t.Db.TournamentMatches.Single(m => m.Id == final.Id);
        Assert.Equal("ready", final.Status);

        // a draw in the final goes to the better seed
        await svc.ReportAsync(final.Id, 2, [final.PlayerA!.Value, final.PlayerB!.Value]);
        t.Db.ChangeTracker.Clear();
        var done = t.Db.Tournaments.Single(x => x.Id == tour.Id);
        Assert.Equal("finished", done.Status);
        Assert.Equal(s[2].Id, done.WinnerId);
        Assert.Equal(100, t.Db.XpEvents.Where(x => x.UserId == s[2].Id && x.RefKey == $"tour:{tour.Id}").Sum(x => x.Amount));
        Assert.Equal(20, t.Db.XpEvents.Where(x => x.UserId == s[0].Id && x.RefKey == $"tour:{tour.Id}").Sum(x => x.Amount));
        Assert.True(t.Db.Notifications.Any(n => n.UserId == s[2].Id && n.Kind == "tournament" && n.Args.Contains("won")));
    }

    [Fact]
    public async Task No_show_loses_the_match_by_forfeit()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("teacher@x.kz", "teacher");
        var course = t.AddCourse(teacher.Id);
        var a = t.AddUser("a@x.kz"); var b = t.AddUser("b@x.kz");
        t.Db.Enrollments.AddRange(new Enrollment { UserId = a.Id, CourseId = course.Id }, new Enrollment { UserId = b.Id, CourseId = course.Id });
        var tour = new Tournament { Title = "Duel", CourseId = course.Id, CreatedById = teacher.Id, NoShowMinutes = 10, StartsAt = DateTime.UtcNow };
        t.Db.Tournaments.Add(tour);
        t.Db.SaveChanges();
        var svc = Service(t);
        await svc.JoinAsync(tour, a); await svc.JoinAsync(tour, b);
        await svc.StartAsync(tour);
        var m = t.Db.TournamentMatches.Single(x => x.TournamentId == tour.Id);
        m.ReadyAt = DateTime.UtcNow.AddMinutes(-11); m.RoomCode = "ROOM22";
        t.Db.SaveChanges();

        var loaded = t.Db.Tournaments.Include(x => x.Matches).Include(x => x.Entries).Single(x => x.Id == tour.Id);
        await svc.ForfeitsAsync(loaded, code => code == "ROOM22" ? [b.Id] : []);
        t.Db.ChangeTracker.Clear();
        m = t.Db.TournamentMatches.Single(x => x.Id == m.Id);
        Assert.True(m.Forfeit);
        Assert.Equal(b.Id, m.WinnerId);
        Assert.Equal("finished", t.Db.Tournaments.Single(x => x.Id == tour.Id).Status);
    }

    // ------------------------------------------------------------------ exports

    [Fact]
    public void Faculty_csv_neutralises_formulas_typed_into_names()
    {
        var L = new LangService(TestDb.As(null));
        var csv = Encoding.UTF8.GetString(CohortStats.ToCsv(
            [new(1, "=HYPERLINK(\"http://evil\")", "a@x.kz", null, "IT-1", 1, 50, 80, 10, 3, null, 0, false, [])], L));
        Assert.DoesNotContain(",=HYPERLINK", csv);
        Assert.StartsWith("\"'=HYPERLINK", csv.Split('\n')[1].TrimStart('﻿'));
    }
}
