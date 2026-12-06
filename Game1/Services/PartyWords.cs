using System.Text.Json;

namespace Game1.Services;

/// <summary>Concepts of the room's course: the topics of its questions (what Spy and Traitor use too).</summary>
internal static class PartyConcepts
{
    public static List<(string Topic, string Title)> Of(PartyRoom room) =>
        room.Questions.GroupBy(q => q.Topic).Select(g => (g.Key, g.First().TopicTitle)).Where(x => !string.IsNullOrWhiteSpace(x.TopicTitle)).ToList();
}

// ====================================================================== "Secret word"

/// <summary>
/// Each round one leader sees a concept of the course and writes clues; the others type guesses. The leader may not
/// write the word itself. A right guess pays by speed; the leader earns for every player who got it. The word reaches
/// only the leader until the reveal.
/// </summary>
public class SecretWordGame(PartyRoom room) : PartyGame(room)
{
    public const int ClueSec = 75, RevealSec = 6, MaxRounds = 5;
    private List<int> leaders = [];
    private List<(string Topic, string Title)> words = [];
    private int round = -1;
    private readonly List<(int UserId, string Text, bool Clue, bool Ok)> feed = [];
    private readonly HashSet<int> solved = [];

    private int Leader => leaders[round];
    private string Word => words[round].Title;

    public override void Start()
    {
        leaders = Shuffle(Active.Select(p => p.UserId)).Take(MaxRounds).ToList();
        words = Shuffle(PartyConcepts.Of(Room)).Take(leaders.Count).ToList();
        if (words.Count < leaders.Count) leaders = leaders.Take(words.Count).ToList();
        Next();
    }

    private void Next()
    {
        round++; feed.Clear(); solved.Clear();
        if (round >= leaders.Count) { Finish(); return; }
        Host = Room.T($"Раунд {round + 1}: {Room.Player(Leader)?.Name} объясняет слово. Угадывайте!", $"{round + 1}-раунд: {Room.Player(Leader)?.Name} сөзді түсіндіреді. Табыңыз!", $"Round {round + 1}: {Room.Player(Leader)?.Name} gives clues. Guess the word!");
        Room.Log("word", new { leader = Leader, word = Word });
        Go("clue", ClueSec);
    }

    private void Reveal()
    {
        Host = Room.T($"Слово было: «{Word}». Угадали: {solved.Count}.", $"Сөз: «{Word}». Тапқандар: {solved.Count}.", $"The word was “{Word}”. Guessed by {solved.Count}.");
        Go("reveal", RevealSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        if (Phase == "clue") Reveal(); else Next();
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (Phase != "clue") return "phase";
        if (!TryString(data, "text", out var text) || text.Length is 0 or > 80) return "length";
        var guessers = Active.Where(x => x.UserId != Leader && x.Connected).ToList();
        if (kind == "hint")
        {
            if (p.UserId != Leader) return "phase";
            if (Norm(text).Contains(Norm(Word)) || Norm(Word).Split(' ').Any(w => w.Length > 2 && Norm(text).Split(' ').Contains(w))) return "named";
            feed.Add((p.UserId, text, true, false));
            Room.Changed();
            return null;
        }
        if (kind == "guess")
        {
            if (p.UserId == Leader || !Active.Contains(p)) return "phase";
            if (solved.Contains(p.UserId)) return "done";
            var ok = Norm(text) == Norm(Word);
            feed.Add((p.UserId, ok ? "" : text, false, ok));
            if (ok)
            {
                solved.Add(p.UserId);
                var left = Math.Max(0, (int)(PhaseEnds - DateTime.UtcNow).TotalSeconds);
                p.Score += 100 + left;
                if (Room.Player(Leader) is { } lp) lp.Score += 50;
                Host = Room.T($"{p.Name} угадал(а)!", $"{p.Name} тапты!", $"{p.Name} got it!");
                if (guessers.All(x => solved.Contains(x.UserId))) { Reveal(); return null; }
            }
            Room.Changed();
            return null;
        }
        return "phase";
    }

    public override object View(PartyPlayer? v)
    {
        var inRange = round >= 0 && round < leaders.Count;
        var lead = inRange ? Leader : 0;
        return new
        {
            round = round + 1, rounds = leaders.Count, leader = lead,
            word = inRange && (Phase == "reveal" || v?.UserId == lead) ? Word : null,
            letters = inRange ? Word.Length : 0,
            solved = solved.ToArray(),
            feed = feed.TakeLast(40).Select(f => new { f.UserId, f.Text, f.Clue, f.Ok }),
        };
    }
}

// ====================================================================== "Who am I?"

/// <summary>
/// Each round one player is the "hero": everyone but the hero sees a course concept. The hero asks yes/no questions,
/// the others answer with buttons, and the hero has three tries to name the concept. Faster = more points; players
/// who answered the hero's questions share a small bonus when the hero gets it.
/// </summary>
public class WhoAmIGame(PartyRoom room) : PartyGame(room)
{
    public const int PlaySec = 120, RevealSec = 7, MaxRounds = 5, Tries = 3;
    private List<int> heroes = [];
    private List<(string Topic, string Title)> words = [];
    private int round = -1;
    private readonly List<(string Q, Dictionary<int, string> Answers)> questions = [];
    private readonly List<string> guesses = [];
    private bool? won;

    private int Hero => heroes[round];
    private string Word => words[round].Title;

    public override void Start()
    {
        heroes = Shuffle(Active.Select(p => p.UserId)).Take(MaxRounds).ToList();
        words = Shuffle(PartyConcepts.Of(Room)).Take(heroes.Count).ToList();
        if (words.Count < heroes.Count) heroes = heroes.Take(words.Count).ToList();
        Next();
    }

    private void Next()
    {
        round++; questions.Clear(); guesses.Clear(); won = null;
        if (round >= heroes.Count) { Finish(); return; }
        Host = Room.T($"{Room.Player(Hero)?.Name}, кто ты? Задавай вопросы «да / нет»!", $"{Room.Player(Hero)?.Name}, сен кімсің? «Иә / жоқ» сұрақтарын қой!", $"{Room.Player(Hero)?.Name}, who are you? Ask yes / no questions!");
        Room.Log("hero", new { hero = Hero, word = Word });
        Go("play", PlaySec);
    }

    private void Reveal(bool ok)
    {
        won = ok;
        Host = ok
            ? Room.T($"{Room.Player(Hero)?.Name} угадал(а): «{Word}»!", $"{Room.Player(Hero)?.Name} тапты: «{Word}»!", $"{Room.Player(Hero)?.Name} got it: “{Word}”!")
            : Room.T($"Не угадано. Это было «{Word}».", $"Табылмады. Бұл «{Word}» еді.", $"Not this time. It was “{Word}”.");
        Go("reveal", RevealSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        if (Phase == "play") Reveal(false); else Next();
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (Phase != "play") return "phase";
        switch (kind)
        {
            case "ask":
                if (p.UserId != Hero) return "phase";
                if (!TryString(data, "text", out var q) || q.Length is 0 or > 120) return "length";
                if (questions.Count >= 15) return "phase";
                questions.Add((q, []));
                Room.Changed();
                return null;
            case "reply":
                if (p.UserId == Hero || !Active.Contains(p) || questions.Count == 0) return "phase";
                if (!TryString(data, "value", out var a) || a is not ("yes" or "no" or "maybe")) return "bad";
                questions[^1].Answers[p.UserId] = a;
                Room.Changed();
                return null;
            case "guess":
                if (p.UserId != Hero) return "phase";
                if (!TryString(data, "text", out var g) || g.Length is 0 or > 60) return "length";
                if (guesses.Count >= Tries) return "used";
                guesses.Add(g);
                if (Norm(g) == Norm(Word))
                {
                    var left = Math.Max(0, (int)(PhaseEnds - DateTime.UtcNow).TotalSeconds);
                    p.Score += 150 + left * 2 - (guesses.Count - 1) * 30;
                    // the helpers: everyone who answered at least one question
                    foreach (var h in questions.SelectMany(x => x.Answers.Keys).Distinct()) if (Room.Player(h) is { } hp) hp.Score += 30;
                    Reveal(true);
                    return null;
                }
                if (guesses.Count >= Tries) { Reveal(false); return null; }
                Host = Room.T($"Нет, это не «{g}». Попыток осталось: {Tries - guesses.Count}.", $"Жоқ, бұл «{g}» емес. Қалған әрекет: {Tries - guesses.Count}.", $"No, it's not “{g}”. Tries left: {Tries - guesses.Count}.");
                Room.Changed();
                return null;
        }
        return "phase";
    }

    public override object View(PartyPlayer? v)
    {
        var inRange = round >= 0 && round < heroes.Count;
        var hero = inRange ? Hero : 0;
        return new
        {
            round = round + 1, rounds = heroes.Count, hero,
            // before the reveal only seated players other than the hero see the word: a spectator view could be the hero in another tab
            word = inRange && (Phase == "reveal" || (v != null && v.UserId != hero)) ? Word : null,
            questions = questions.Select((x, i) => new
            {
                q = x.Q, i,
                yes = x.Answers.Count(a => a.Value == "yes"), no = x.Answers.Count(a => a.Value == "no"), maybe = x.Answers.Count(a => a.Value == "maybe"),
                mine = v != null && x.Answers.TryGetValue(v.UserId, out var m) ? m : null,
            }),
            guesses, triesLeft = Tries - guesses.Count, won,
        };
    }
}
