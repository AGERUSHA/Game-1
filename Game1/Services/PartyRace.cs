using System.Text.Json;

namespace Game1.Services;

// ====================================================================== "Code Run" — a race on answers

/// <summary>
/// Every runner answers their own stream of course questions. A right answer moves them one step forward (two when
/// answered within <see cref="FastSec"/> seconds), a wrong one moves them back a step and locks them for a moment.
/// The first <see cref="Track"/> steps win; places are paid by the order of the finish line.
/// </summary>
public class CodeRunGame(PartyRoom room) : PartyGame(room)
{
    public const int Track = 10, RaceSec = 180, FastSec = 6, PenaltySec = 3;
    private static readonly int[] PlacePoints = [300, 200, 120, 80];

    private sealed class Runner
    {
        public int Pos, Next, Right, Wrong;
        public DateTime Shown, LockedUntil;
        public DateTime? FinishedAt;
        public int? LastOk;   // 1 right, 0 wrong (the flash of the last answer)
    }

    private readonly Dictionary<int, Runner> runners = [];
    private List<PartyQuestion> deck = [];
    private readonly List<int> order = [];   // finish order

    public override void Start()
    {
        deck = Shuffle(Room.Questions).ToList();
        if (deck.Count == 0) { Finish(); return; }
        foreach (var p in Active) runners[p.UserId] = new Runner { Next = Rnd(Math.Max(1, deck.Count)), Shown = DateTime.UtcNow };
        Host = Room.T("На старт! Верный ответ — шаг вперёд, быстрый — два. Ошибка отбрасывает назад.",
            "Сәрге! Дұрыс жауап — бір қадам алға, жылдамы — екі. Қате артқа лақтырады.",
            "Ready, go! A right answer is a step forward, a fast one two. A mistake throws you back.");
        Go("race", RaceSec);
    }

    private PartyQuestion QOf(Runner r) => deck[r.Next % deck.Count];

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        End();
        return true;
    }

    private void End()
    {
        var place = 0;
        foreach (var id in order) if (Room.Player(id) is { } p) p.Score += PlacePoints.ElementAtOrDefault(place++);
        Room.Log("result", new { order, pos = runners.ToDictionary(x => x.Key, x => x.Value.Pos) });
        Finish();
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (kind != "answer" || Phase != "race") return "phase";
        if (!runners.TryGetValue(p.UserId, out var r)) return "watch";
        if (r.FinishedAt != null) return "done";
        var now = DateTime.UtcNow;
        if (now < r.LockedUntil) return "locked";
        if (!TryInt(data, "index", out var idx)) return "bad";
        var q = QOf(r);
        if (idx < 0 || idx >= q.Options.Length) return "bad";
        if (idx == q.Correct)
        {
            var fast = (now - r.Shown).TotalSeconds <= FastSec;
            r.Pos = Math.Min(Track, r.Pos + (fast ? 2 : 1));
            r.Right++; r.LastOk = 1;
            p.Score += fast ? 30 : 20;
        }
        else
        {
            r.Pos = Math.Max(0, r.Pos - 1);
            r.Wrong++; r.LastOk = 0;
            r.LockedUntil = now.AddSeconds(PenaltySec);
            Mistakes.Add((p.UserId, q.Topic, q.Id, q.Options[idx]));
        }
        Room.Log("step", new { p.UserId, ok = idx == q.Correct, r.Pos });
        r.Next++;
        r.Shown = now > r.LockedUntil ? now : r.LockedUntil;
        if (r.Pos >= Track)
        {
            r.FinishedAt = now;
            order.Add(p.UserId);
            Host = order.Count == 1
                ? Room.T($"{p.Name} первым пересекает финиш! 🏁", $"{p.Name} мәреге бірінші жетті! 🏁", $"{p.Name} crosses the line first! 🏁")
                : Room.T($"{p.Name} финиширует {order.Count}-м!", $"{p.Name} {order.Count}-болып мәреге жетті!", $"{p.Name} finishes #{order.Count}!");
            // everyone (still connected) is home, or the podium is full: no need to wait for the clock
            if (runners.Where(x => Room.Player(x.Key)?.Connected == true).All(x => x.Value.FinishedAt != null) || order.Count >= Math.Min(3, runners.Count)) End();
        }
        Room.Changed();
        return null;
    }

    private DateTime ghostNext;

    /// <summary>The ghost answers its own stream at the recorded pace, right as often as the recorded player was.</summary>
    public override bool GhostTick(PartyPlayer ghost, DateTime now)
    {
        if (Phase != "race" || !runners.TryGetValue(ghost.UserId, out var r) || r.FinishedAt != null || now < r.LockedUntil) return false;
        if (ghostNext == default) ghostNext = now + Ghost.Delay(ghost.Ghost!);
        if (now < ghostNext) return false;
        ghostNext = now + Ghost.Delay(ghost.Ghost!);
        var q = QOf(r);
        var pick = Random.Shared.NextDouble() < ghost.Ghost!.Accuracy ? q.Correct : (q.Correct + 1 + Rnd(q.Options.Length - 1)) % q.Options.Length;
        return Intent(ghost, "answer", JsonSerializer.SerializeToElement(new { index = pick })) == null;
    }

    public override object View(PartyPlayer? v)
    {
        runners.TryGetValue(v?.UserId ?? 0, out var me);
        var q = me != null && me.FinishedAt == null && deck.Count > 0 ? QOf(me) : null;
        return new
        {
            track = Track,
            lanes = runners.Select(x => new { userId = x.Key, pos = x.Value.Pos, done = x.Value.FinishedAt != null, place = order.IndexOf(x.Key) + 1, right = x.Value.Right, wrong = x.Value.Wrong }),
            question = q == null ? null : new { q.Text, topic = q.TopicTitle, q.Options, n = me!.Next },
            lockedUntil = me?.LockedUntil,
            last = me?.LastOk,
            fastSec = FastSec,
        };
    }
}

// ====================================================================== "Code Battle 3×3" — teams answer together

/// <summary>
/// Two teams (up to three players each). Every round everyone answers the same question at once; a right answer earns
/// 100 plus a speed bonus for the team, the team that answered right in full earns +50 more. After the round the
/// answers are revealed. Players' own scores add up their contributions.
/// </summary>
public class CodeBattleGame(PartyRoom room) : PartyGame(room)
{
    public const int Rounds = 8, AnswerSec = 20, RevealSec = 6;
    private List<PartyQuestion> rounds = [];
    private int round = -1;
    private DateTime shownAt;
    private readonly Dictionary<int, (int Choice, int Ms)> answers = [];
    private readonly int[] teamScore = [0, 0];
    private readonly int[] lastGain = [0, 0];

    private PartyQuestion Q => rounds[round];
    private readonly Dictionary<int, DateTime> ghostAt = [];

    /// <summary>A ghost teammate answers each round once, after its own recorded delay.</summary>
    public override bool GhostTick(PartyPlayer ghost, DateTime now)
    {
        if (Phase != "answer" || answers.ContainsKey(ghost.UserId)) { ghostAt.Remove(ghost.UserId); return false; }
        if (!ghostAt.TryGetValue(ghost.UserId, out var at)) ghostAt[ghost.UserId] = at = now + Ghost.Delay(ghost.Ghost!);
        if (now < at) return false;
        var pick = Random.Shared.NextDouble() < ghost.Ghost!.Accuracy ? Q.Correct : (Q.Correct + 1 + Rnd(Q.Options.Length - 1)) % Q.Options.Length;
        return Intent(ghost, "answer", JsonSerializer.SerializeToElement(new { index = pick })) == null;
    }

    public override void Start()
    {
        rounds = Shuffle(Room.Questions).Take(Rounds).ToList();
        var players = Shuffle(Active).ToList();
        for (var i = 0; i < players.Count; i++) players[i].Team = i % 2;
        Room.Log("teams", players.Select(p => new { p.UserId, p.Team }));
        Next();
    }

    private void Next()
    {
        round++;
        answers.Clear();
        if (round >= rounds.Count) { End(); return; }
        Host = Room.T($"Раунд {round + 1}! Отвечайте всей командой — скорость тоже приносит очки.", $"{round + 1}-раунд! Бүкіл командамен жауап беріңіз — жылдамдық та ұпай әкеледі.", $"Round {round + 1}! Answer as a team — speed scores too.");
        Go("answer", AnswerSec);
        shownAt = DateTime.UtcNow;
    }

    private void Reveal()
    {
        lastGain[0] = lastGain[1] = 0;
        foreach (var team in new[] { 0, 1 })
        {
            var members = Active.Where(p => p.Team == team).ToList();
            var gain = 0;
            foreach (var p in members)
                if (answers.TryGetValue(p.UserId, out var a) && a.Choice == Q.Correct)
                {
                    var pts = 100 + Math.Max(0, (AnswerSec * 1000 - a.Ms) / 200);   // up to +100 for an instant answer
                    p.Score += pts; gain += pts;
                }
                else if (answers.TryGetValue(p.UserId, out var w)) Mistakes.Add((p.UserId, Q.Topic, Q.Id, Q.Options[w.Choice]));
            if (members.Count > 0 && members.All(p => answers.TryGetValue(p.UserId, out var a) && a.Choice == Q.Correct)) gain += 50;
            teamScore[team] += gain; lastGain[team] = gain;
        }
        Room.Log("round", new { round, teamScore, answers = answers.Select(x => new { x.Key, x.Value.Choice }) });
        Host = lastGain[0] == lastGain[1]
            ? Room.T("Ничья в раунде!", "Раундта тең!", "A tie this round!")
            : Room.T($"Раунд за командой {(lastGain[0] > lastGain[1] ? "А" : "Б")}!", $"Раунд {(lastGain[0] > lastGain[1] ? "А" : "Б")} командасында!", $"Round to team {(lastGain[0] > lastGain[1] ? "A" : "B")}!");
        Go("reveal", RevealSec);
    }

    private void End()
    {
        // the winning team gets a bonus each
        if (teamScore[0] != teamScore[1])
        {
            var w = teamScore[0] > teamScore[1] ? 0 : 1;
            foreach (var p in Active.Where(p => p.Team == w)) p.Score += 150;
            Host = Room.T($"Победила команда {(w == 0 ? "А" : "Б")}! +150 каждому.", $"{(w == 0 ? "А" : "Б")} командасы жеңді! Әрқайсысына +150.", $"Team {(w == 0 ? "A" : "B")} wins! +150 each.");
        }
        Room.Log("teamResult", new { teamScore });
        Finish();
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        if (Phase == "answer") Reveal(); else Next();
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (kind != "answer" || Phase != "answer") return "phase";
        if (!Active.Contains(p)) return "watch";
        if (answers.ContainsKey(p.UserId)) return "done";
        if (!TryInt(data, "index", out var idx) || idx < 0 || idx >= Q.Options.Length) return "bad";
        answers[p.UserId] = (idx, (int)(DateTime.UtcNow - shownAt).TotalMilliseconds);
        // all connected players answered — no need to wait for the clock
        if (Active.Where(x => x.Connected).All(x => answers.ContainsKey(x.UserId))) Reveal(); else Room.Changed();
        return null;
    }

    public override object View(PartyPlayer? v)
    {
        var rev = Phase == "reveal";
        var inRange = round >= 0 && round < rounds.Count;
        return new
        {
            round = round + 1, rounds = rounds.Count,
            question = inRange ? new { Q.Text, topic = Q.TopicTitle, Q.Options } : null,
            teamScore, lastGain = rev ? lastGain : null,
            answered = answers.Keys.ToArray(),
            myAnswer = v != null && answers.TryGetValue(v.UserId, out var a) ? a.Choice : (int?)null,
            correct = rev && inRange ? Q.Correct : (int?)null,
            // during the round each side sees only who answered; the picks show at the reveal
            picks = rev ? answers.Select(x => new { userId = x.Key, choice = x.Value.Choice }) : null,
            explanation = rev && inRange ? Q.Explanation : null,
        };
    }
}

// ====================================================================== "Memory duel" — two players, one board

/// <summary>
/// Two players take turns turning two cards: a question and its answer make a pair. A pair scores and the same player
/// goes again; a miss shows the cards for a moment and passes the turn. The faces of closed cards never leave the server.
/// </summary>
public class MemoryDuelGame(PartyRoom room) : PartyGame(room)
{
    public const int Pairs = 6, TurnSec = 20, PeekSec = 2;
    /// <summary>Turns in a row that ran out with no card turned: the duel ends there (players left or went idle).</summary>
    public const int MaxIdleTurns = 4;
    private int idleTurns;
    private sealed record Card(int Pair, bool IsAnswer, string Text, string Topic);
    private List<Card> cards = [];
    private readonly HashSet<int> matched = [];
    private readonly List<int> open = [];
    private readonly Dictionary<int, int> owner = [];   // card → who matched it
    private int[] duelists = [];
    private int turn;
    private readonly Dictionary<int, int> streak = [];
    /// <summary>Cards that were face up at some point (what a ghost may remember).</summary>
    private readonly HashSet<int> seen = [];
    private DateTime ghostNext;

    private int Current => duelists[turn % duelists.Length];

    public override void Start()
    {
        // short questions with short answers fit on a card
        var pool = Shuffle(Room.Questions.Where(q => q.Text.Length <= 110 && q.Options[q.Correct].Length <= 48)).Take(Pairs).ToList();
        if (pool.Count < Pairs) pool = Shuffle(Room.Questions).Take(Pairs).ToList();
        cards = Shuffle(pool.SelectMany((q, i) => new[] { new Card(i, false, q.Text, q.TopicTitle), new Card(i, true, q.Options[q.Correct], q.TopicTitle) })).ToList();
        duelists = Shuffle(Active).Take(2).Select(p => p.UserId).ToArray();
        turn = 0;
        Room.Log("duel", new { duelists });
        Host = Room.T($"Дуэль! Первым ходит {Room.Player(Current)?.Name}. Найдите вопрос и ответ к нему.", $"Жекпе-жек! Алдымен {Room.Player(Current)?.Name} жүреді. Сұрақ пен оның жауабын табыңыз.", $"Duel! {Room.Player(Current)?.Name} starts. Match each question with its answer.");
        Go("turn", TurnSec);
    }

    private void PassTurn()
    {
        open.Clear();
        streak[Current] = 0;
        turn++;
        Host = Room.T($"Ход: {Room.Player(Current)?.Name}", $"Жүріс: {Room.Player(Current)?.Name}", $"Turn: {Room.Player(Current)?.Name}");
        Go("turn", TurnSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        if (Phase == "peek") PassTurn();
        else if (Phase == "turn")   // too slow — the turn goes over; a duel nobody plays any more ends with the score so far
        {
            if (++idleTurns >= MaxIdleTurns || !duelists.Any(id => Room.Player(id)?.Connected == true)) { End(); return true; }
            PassTurn();
        }
        // a duelist who left doesn't hold the turn for 20 seconds
        if (!Finished && Phase == "turn" && Room.Player(Current)?.Connected != true && duelists.Any(id => Room.Player(id)?.Connected == true)) PassTurn();
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (kind != "flip" || Phase != "turn") return "phase";
        if (!duelists.Contains(p.UserId)) return "watch";
        if (p.UserId != Current) return "turn";
        if (!TryInt(data, "index", out var i) || i < 0 || i >= cards.Count || matched.Contains(i) || open.Contains(i)) return "bad";
        open.Add(i);
        seen.Add(i);
        idleTurns = 0;
        if (open.Count < 2) { Room.Changed(); return null; }

        var (a, b) = (cards[open[0]], cards[open[1]]);
        if (a.Pair == b.Pair && a.IsAnswer != b.IsAnswer)
        {
            matched.Add(open[0]); matched.Add(open[1]);
            owner[open[0]] = owner[open[1]] = p.UserId;
            streak[p.UserId] = streak.GetValueOrDefault(p.UserId) + 1;
            p.Score += 100 + 25 * (streak[p.UserId] - 1);
            Room.Log("pair", new { p.UserId, a.Pair });
            open.Clear();
            if (matched.Count == cards.Count) { End(); return null; }
            Host = Room.T($"Пара! {p.Name} ходит ещё раз.", $"Жұп! {p.Name} тағы жүреді.", $"A pair! {p.Name} goes again.");
            Go("turn", TurnSec);
            return null;
        }
        if (a.IsAnswer != b.IsAnswer)   // a question with someone else's answer is a real mistake
        {
            var q = a.IsAnswer ? b : a; var ans = a.IsAnswer ? a : b;
            Mistakes.Add((p.UserId, q.Topic, null, $"{q.Text} → {ans.Text}"));
        }
        Host = Room.T("Мимо! Запоминайте карточки…", "Қате! Карточкаларды есте сақтаңыз…", "Miss! Remember those cards…");
        Go("peek", PeekSec);
        return null;
    }

    /// <summary>
    /// The ghost's turn: with probability Accuracy it remembers a card it has seen — finishing a known pair or the
    /// partner of the card it just turned; otherwise it turns a card it hasn't seen (or any closed card).
    /// </summary>
    public override bool GhostTick(PartyPlayer ghost, DateTime now)
    {
        if (Phase != "turn" || duelists.Length == 0 || Current != ghost.UserId) { ghostNext = default; return false; }
        if (ghostNext == default) ghostNext = now + Ghost.Delay(ghost.Ghost!) / 2;
        if (now < ghostNext) return false;
        ghostNext = now + Ghost.Delay(ghost.Ghost!) / 2;
        bool Recall() => Random.Shared.NextDouble() < ghost.Ghost!.Accuracy;
        bool Closed(int i) => !matched.Contains(i) && !open.Contains(i);
        int PartnerOf(int i) => cards.FindIndex(c => c.Pair == cards[i].Pair && c.IsAnswer != cards[i].IsAnswer);
        int pick = -1;
        if (open.Count == 1)
        {
            var partner = PartnerOf(open[0]);
            if (seen.Contains(partner) && Closed(partner) && Recall()) pick = partner;
        }
        else if (Recall())
        {
            pick = seen.Where(Closed).FirstOrDefault(i => seen.Contains(PartnerOf(i)) && Closed(PartnerOf(i)), -1);
        }
        if (pick < 0)
        {
            var fresh = Enumerable.Range(0, cards.Count).Where(i => Closed(i) && !seen.Contains(i)).ToList();
            if (fresh.Count == 0) fresh = Enumerable.Range(0, cards.Count).Where(Closed).ToList();
            if (fresh.Count == 0) return false;
            pick = fresh[Rnd(fresh.Count)];
        }
        return Intent(ghost, "flip", JsonSerializer.SerializeToElement(new { index = pick })) == null;
    }

    private void End()
    {
        var a = Room.Player(duelists[0]); var b = duelists.Length > 1 ? Room.Player(duelists[1]) : null;
        var winner = b == null || a!.Score > b.Score ? a : b.Score > a.Score ? b : null;
        if (winner != null) winner.Score += 150;
        Host = winner != null
            ? Room.T($"{winner.Name} выигрывает дуэль! +150", $"{winner.Name} жекпе-жекті жеңді! +150", $"{winner.Name} wins the duel! +150")
            : Room.T("Ничья! Отличная память у обоих.", "Тең! Екеуінің де есте сақтауы керемет.", "A draw! Great memory on both sides.");
        Finish();
    }

    public override object View(PartyPlayer? v) => new
    {
        duelists, current = duelists.Length > 0 ? Current : 0,
        cards = cards.Select((c, i) =>
        {
            var up = matched.Contains(i) || open.Contains(i) || Finished;
            return new { i, up, done = matched.Contains(i), by = owner.GetValueOrDefault(i), kind = up ? (c.IsAnswer ? "a" : "q") : null, text = up ? c.Text : null };
        }),
        left = (cards.Count - matched.Count) / 2,
    };
}
