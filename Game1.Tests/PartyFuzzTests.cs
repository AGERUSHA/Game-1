using System.Text.Json;
using Game1.Services;
using Xunit.Abstractions;

namespace Game1.Tests;

/// <summary>
/// Plays every party game to the end with bots that send right, wrong and broken intents, drop out mid-game and let the
/// timers run out. No intent, tick or view may throw, every view must serialize, and every game must reach its final.
/// </summary>
public class PartyFuzzTests(ITestOutputHelper output)
{
    private static readonly List<PartyQuestion> Bank = Enumerable.Range(1, 24).Select(i => new PartyQuestion(
        i, "topic." + (i % 6), "Тема " + (i % 6), $"Вопрос номер {i}: что верно?", [$"Ответ A{i}", $"Ответ B{i}", $"Ответ C{i}", $"Ответ D{i}"], i % 4,
        i % 3 == 0 ? null : "Пояснение " + i)).ToList();

    private static readonly string[] Kinds =
        ["write", "fake", "vote", "buzz", "answer", "clue", "guess", "ask", "accuse", "hint", "skip", "flip", "reply",
         "check", "hack", "protect", "swap", "hchat", "word", "discuss", "question", "reveal", "nonsense", ""];

    /// <summary>The intents each game understands (bots pick these most of the time).</summary>
    private static readonly Dictionary<string, string[]> Own = new()
    {
        ["fake"] = ["write", "vote"], ["buzz"] = ["buzz", "answer"], ["traitor"] = ["clue", "vote", "guess"],
        ["spy"] = ["ask", "answer", "accuse", "vote", "guess"], ["dark"] = ["answer", "hack", "protect", "check", "swap", "word", "hchat", "vote", "skip_discuss"],
        ["taboo"] = ["hint", "guess", "skip"], ["run"] = ["answer"], ["battle"] = ["answer"], ["memory"] = ["flip"],
        ["secret"] = ["hint", "guess"], ["whoami"] = ["ask", "reply", "guess"],
    };

    private static IEnumerable<string> Strings(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String: yield return e.GetString()!; break;
            case JsonValueKind.Object: foreach (var p in e.EnumerateObject()) foreach (var s in Strings(p.Value)) yield return s; break;
            case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) foreach (var s in Strings(x)) yield return s; break;
        }
    }

    private static JsonElement RandomData(Random rnd, PartyRoom room, JsonElement view)
    {
        var pool = Strings(view).Where(s => s.Length is > 0 and < 80).Distinct().ToList();
        pool.AddRange(["", "a", "да", new string('x', 200), "  ", "<script>alert(1)</script>"]);
        object Str() => pool[rnd.Next(pool.Count)];
        object Int() => rnd.Next(10) switch
        {
            0 => -1, 1 => 999, 2 => int.MaxValue,
            3 or 4 => room.Players[rnd.Next(room.Players.Count)].UserId,
            _ => rnd.Next(0, 12),
        };
        object Any() => rnd.Next(4) == 0 ? Str() : Int();
        return rnd.Next(12) switch
        {
            0 => JsonSerializer.SerializeToElement((object?)null),
            1 => JsonSerializer.SerializeToElement(new[] { 1, 2 }),
            2 => JsonSerializer.SerializeToElement(7),
            _ => JsonSerializer.SerializeToElement(new Dictionary<string, object>
            {
                ["text"] = rnd.Next(5) == 0 ? Int() : Str(),
                ["index"] = rnd.Next(6) == 0 ? Str() : Int(),
                ["target"] = rnd.Next(6) == 0 ? Str() : Int(),
                ["value"] = rnd.Next(3) switch { 0 => "yes", 1 => "no", _ => rnd.Next(2) == 0 ? "maybe" : Any() },
                ["cell"] = rnd.Next(3) == 0 ? Int() : Str(),
            }),
        };
    }

    [Theory]
    [InlineData("fake")] [InlineData("buzz")] [InlineData("traitor")] [InlineData("spy")] [InlineData("dark")]
    [InlineData("run")] [InlineData("battle")] [InlineData("memory")] [InlineData("secret")] [InlineData("whoami")] [InlineData("taboo")]
    public void Bots_play_every_party_game_to_the_end_without_errors(string gameId)
    {
        var info = PartyCatalog.Find(gameId)!;
        var problems = new List<string>();
        // PARTY_DUMP_DIR set: the states every viewer saw are written out, to feed the browser renderer (party.js)
        var dumpDir = Environment.GetEnvironmentVariable("PARTY_DUMP_DIR");
        var dump = new Dictionary<int, List<object>>();
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        void Snap(PartyRoom r, int viewerKey, PartyPlayer? viewer)
        {
            if (dumpDir == null) return;
            var list = dump.TryGetValue(viewerKey, out var l) ? l : dump[viewerKey] = [];
            if (list.Count < 400) list.Add(JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(PartyRooms.ViewFor(r, viewer), web)));
        }
        var counts = new[] { info.MinPlayers, (info.MinPlayers + info.MaxPlayers) / 2, Math.Min(info.MaxPlayers, 12) }.Distinct().ToArray();
        for (var run = 0; run < 40; run++)
        {
            var rnd = new Random(run * 7919 + gameId.GetHashCode());
            var n = counts[run % counts.Length];
            var room = new PartyRoom { Code = "FUZ" + run, GameId = gameId, HostId = 1, Questions = Bank, Status = "playing", Lang = new[] { "ru", "kk", "en" }[run % 3] };
            for (var id = 1; id <= n; id++)
            {
                var p = new PartyPlayer { UserId = id, Name = "Bot" + id, Team = (id - 1) % 2, IsTeacher = gameId == "buzz" && id == n && run % 2 == 0 };
                p.Connections.Add("c" + id);
                room.Players.Add(p);
            }
            var stage = "start";
            try
            {
                var game = PartyGame.Create(room);
                room.Game = game;
                game.Start();
                var steps = 0;
                while (!game.Finished && steps < 4000)
                {
                    steps++;
                    var roll = rnd.Next(100);
                    if (roll < 72)
                    {
                        var p = room.Players[rnd.Next(room.Players.Count)];
                        stage = "view before intent";
                        var view = JsonSerializer.SerializeToElement(game.View(p));
                        var kind = rnd.Next(5) == 0 ? Kinds[rnd.Next(Kinds.Length)] : Own[gameId][rnd.Next(Own[gameId].Length)];
                        stage = $"intent {kind} in phase {game.Phase}";
                        game.Intent(p, kind, RandomData(rnd, room, view));
                    }
                    else if (roll < 74 && room.Players.Count(x => x.Connected) > 1)
                    {
                        // someone's connection drops (or comes back)
                        var p = room.Players[rnd.Next(room.Players.Count)];
                        if (p.Connected) p.Connections.Clear(); else p.Connections.Add("c" + p.UserId);
                    }
                    else
                    {
                        stage = $"tick in phase {game.Phase}";
                        game.Tick(DateTime.UtcNow.AddMinutes(rnd.Next(3) == 0 ? 0 : 30));
                    }
                    if (steps % 5 == 0)
                    {
                        stage = $"views in phase {game.Phase}";
                        foreach (var p in room.Players) JsonSerializer.Serialize(game.View(p));
                        JsonSerializer.Serialize(game.View(null));
                        if (run < 6 && steps % 15 == 0) { foreach (var p in room.Players) Snap(room, p.UserId, p); Snap(room, 0, null); }
                    }
                }
                if (run < 6) { room.Status = "finished"; foreach (var p in room.Players) Snap(room, p.UserId, p); Snap(room, 0, null); room.Status = "playing"; }
                stage = "final views";
                foreach (var p in room.Players) JsonSerializer.Serialize(game.View(p));
                JsonSerializer.Serialize(game.View(null));
                if (!game.Finished) problems.Add($"{gameId} run {run} ({n} players): never finished, stuck in phase '{game.Phase}'");
            }
            catch (Exception ex)
            {
                problems.Add($"{gameId} run {run} ({n} players) at {stage}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Game1.Services"))?.Trim()}");
            }
        }
        if (dumpDir != null) File.WriteAllText(Path.Combine(dumpDir, gameId + ".json"), JsonSerializer.Serialize(dump));
        foreach (var p in problems.Distinct().Take(12)) output.WriteLine(p);
        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("fake")] [InlineData("buzz")] [InlineData("traitor")] [InlineData("spy")] [InlineData("dark")]
    [InlineData("run")] [InlineData("battle")] [InlineData("memory")] [InlineData("secret")] [InlineData("whoami")] [InlineData("taboo")]
    public void A_game_everybody_left_still_ends_on_its_own(string gameId)
    {
        var info = PartyCatalog.Find(gameId)!;
        foreach (var leave in new[] { true, false })   // everyone gone, or everyone still there but nobody plays
        {
            var room = new PartyRoom { Code = "AFK" + gameId, GameId = gameId, HostId = 1, Questions = Bank, Status = "playing" };
            for (var id = 1; id <= info.MinPlayers; id++)
            {
                var p = new PartyPlayer { UserId = id, Name = "P" + id, Team = (id - 1) % 2 };
                p.Connections.Add("c" + id);
                room.Players.Add(p);
            }
            var game = PartyGame.Create(room);
            room.Game = game;
            game.Start();
            if (leave) foreach (var p in room.Players) p.Connections.Clear();
            var ticks = 0;
            while (!game.Finished && ticks++ < 600) game.Tick(DateTime.UtcNow.AddHours(1));
            Assert.True(game.Finished, $"{gameId} (players {(leave ? "left" : "idle")}) is still in phase '{game.Phase}' after 600 timer runs");
        }
    }
}
