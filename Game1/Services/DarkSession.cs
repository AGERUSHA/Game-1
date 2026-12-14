using System.Text.Json;

namespace Game1.Services;

/// <summary>
/// "Dark session" — social deduction in the spirit of the classic "Mafia" game, where knowledge is the weapon
/// (GAMES_HEROES_PROMPT.md §3.1).
///
/// Roles (only the player sees their own; hackers see each other): hackers (1–3), Admin (protects one player a night,
/// themself at most once), Auditor (checks one player a night), Tester Tiken (once a game tells everyone how many hackers
/// are left), students.
///
/// Night: every living player answers the same course question. Everyone has an anonymous cell letter, shuffled each
/// night. Hackers pick a victim and may "inject a bug": replace the answer of another cell. In the morning the log of
/// cells shows every answer and the edit "from cell X to cell Y" — evidence for those who know the material.
/// The Admin and the Auditor use their power only if they answered the night question right; a hacker who answered
/// wrong leaves a "dirty trace" the Auditor sees.
///
/// Day: discussion → vote → last word of the expelled → their role is revealed. Students win when every hacker is out,
/// hackers when they are at least as many as the rest. Night actions and roles are decided here only; the hackers'
/// channel and the knocked-out players' chat never reach other clients.
/// </summary>
public class DarkGame(PartyRoom room) : PartyGame(room)
{
    public const int NightSec = 45, MorningSec = 10, DiscussSec = 90, VoteSec = 30, LastWordSec = 15, RoleSec = 7, RevealSec = 20;
    /// <summary>The exam comes after this many nights: hackers still at large then win (an idle room can't run forever).</summary>
    public const int MaxNights = 7;
    public const string Hacker = "hacker", Admin = "admin", Auditor = "auditor", Tester = "tester", Student = "student";

    private readonly Dictionary<int, string> roles = [];
    private readonly HashSet<int> alive = [];
    private int night;
    private string? winner;   // "students" | "hackers"

    // ---- the current night
    private PartyQuestion? question;
    private List<PartyQuestion> deck = [];
    private string[] options = [];
    private int correct;
    private readonly Dictionary<int, int> answers = [];
    private readonly Dictionary<int, char> cells = [];
    private readonly Dictionary<int, int> hackPicks = [];
    private (int By, char Cell, int Option)? swap;
    private int? protect, check;
    private bool adminSelfUsed, testerUsed;

    // ---- what the last night left (shown from the morning on)
    private record NightLog(int Night, string Question, string Right, List<(char Cell, string Answer, bool Ok, bool Edited)> Cells,
        char? SwapFrom, char? SwapTo, int? Victim, bool Saved, (int Target, bool IsHacker)? AuditorResult, List<char> Dirty);
    private NightLog? last;
    private int? testerReport;

    // ---- the current day
    private readonly Dictionary<int, int> votes = [];
    private int? expelled;
    private string? lastWord;
    private readonly List<(int UserId, string Text)> hackerChat = [];

    public bool IsAlive(int userId) => alive.Contains(userId);
    public string? RoleOf(int userId) => roles.GetValueOrDefault(userId);

    public static int HackersFor(int players) => players <= 7 ? 1 : players <= 10 ? 2 : 3;

    public override void Start()
    {
        var players = Shuffle(Active.Select(p => p.UserId));
        var n = players.Count;
        var h = HackersFor(n);
        for (var i = 0; i < n; i++)
            roles[players[i]] = i < h ? Hacker : i == h ? Admin : i == h + 1 ? Auditor : i == h + 2 && n >= 6 ? Tester : Student;
        foreach (var id in players) alive.Add(id);
        Room.Log("roles", roles);
        StartNight();
    }

    private IEnumerable<int> Hackers => roles.Where(r => r.Value == Hacker).Select(r => r.Key);
    private int HackersAlive => Hackers.Count(alive.Contains);
    private int OthersAlive => alive.Count - HackersAlive;
    private bool Has(int id, string role) => alive.Contains(id) && roles.GetValueOrDefault(id) == role;

    private void StartNight()
    {
        if (night >= MaxNights) { ExamCame(); return; }
        night++;
        answers.Clear(); hackPicks.Clear(); swap = null; protect = null; check = null; votes.Clear(); expelled = null; lastWord = null;
        // a question with 2–4 options, a different one each night while the course has them
        if (deck.Count == 0)
        {
            var pool = Room.Questions.Where(q => q.Options.Length is >= 2 and <= 4).ToList();
            deck = Shuffle(pool.Count > 0 ? pool : Room.Questions);
        }
        question = deck[0]; deck.RemoveAt(0);
        options = question.Options; correct = question.Correct;
        var letters = Shuffle("ABCDEFGHIJKL".Take(alive.Count));
        cells.Clear();
        foreach (var (id, i) in Shuffle(alive).Select((id, i) => (id, i))) cells[id] = letters[i];
        Host = Room.T($"Ночь {night}. Кампус засыпает… Все решают задачу, а хакеры выходят на дело.", $"{night}-түн. Кампус ұйықтап жатыр… Бәрі есеп шығарады, ал хакерлер іске кіріседі.", $"Night {night}. The campus falls asleep… Everyone solves a task, and the hackers get to work.");
        Go("night", NightSec);
    }

    /// <summary>The night ends early once every living player answered and every power role acted.</summary>
    private bool NightDone() =>
        alive.All(answers.ContainsKey)
        && (HackersAlive == 0 || hackPicks.Keys.Any(alive.Contains))
        && (!alive.Any(id => Has(id, Admin)) || protect != null)
        && (!alive.Any(id => Has(id, Auditor)) || check != null);

    private bool AnsweredRight(int id) => answers.TryGetValue(id, out var a) && a == correct;

    private void Morning()
    {
        // the hackers' victim: the most picked target; on a tie, the latest pick
        var picks = hackPicks.Where(x => alive.Contains(x.Key)).Select(x => x.Value).ToList();
        int? victim = picks.Count == 0 ? null : picks.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenByDescending(g => picks.LastIndexOf(g.Key)).First().Key;
        var adminId = alive.FirstOrDefault(id => Has(id, Admin));
        var saved = victim != null && protect == victim && adminId != 0 && AnsweredRight(adminId);
        if (victim is int v && !saved) alive.Remove(v);

        var auditorId = alive.Concat(victim is int vv ? [vv] : []).FirstOrDefault(id => roles.GetValueOrDefault(id) == Auditor);
        (int, bool)? audit = auditorId != 0 && check is int c && AnsweredRight(auditorId) ? (c, roles.GetValueOrDefault(c) == Hacker) : null;
        var dirty = Hackers.Where(id => cells.ContainsKey(id) && answers.ContainsKey(id) && !AnsweredRight(id)).Select(id => cells[id]).OrderBy(x => x).ToList();

        var log = cells.OrderBy(x => x.Value).Select(x =>
        {
            var edited = swap is { } s && s.Cell == x.Value;
            var shown = edited ? swap!.Value.Option : answers.TryGetValue(x.Key, out var a) ? a : -1;
            return (x.Value, shown < 0 ? "—" : options[shown], shown == correct, edited);
        }).ToList();
        last = new NightLog(night, question!.Text, options[correct], log, swap is { } sw ? cells.GetValueOrDefault(sw.By) : null, swap?.Cell, victim, saved, audit, dirty);

        // learning record: a wrong night answer goes to the teacher's mistakes; right ones earn points
        foreach (var (id, a) in answers)
        {
            if (a == correct) { if (Room.Player(id) is { } p) p.Score += 20; }
            else Mistakes.Add((id, question.Topic, question.Id, question.Text));
        }
        Room.Log("night", new { night, victim, saved, protect, check, swap = swap?.Cell, answers });

        var name = victim is int x2 ? Room.Player(x2)?.Name ?? "?" : null;
        Host = victim == null
            ? Room.T("Утро. Этой ночью никого не взломали.", "Таң. Бұл түні ешкім бұзылмады.", "Morning. Nobody was hacked tonight.")
            : saved
                ? Room.T($"Утро. Хакеры атаковали {name}, но Админ успел закрыть доступ!", $"Таң. Хакерлер {name} аккаунтына шабуыл жасады, бірақ Админ қорғап үлгерді!", $"Morning. The hackers went after {name}, but the Admin locked them out!")
                : Room.T($"Утро. Аккаунт {name} взломан — {name} выбывает.", $"Таң. {name} аккаунты бұзылды — {name} ойыннан шығады.", $"Morning. {name}'s account was hacked — {name} is out.");
        if (CheckWin()) return;
        Go("morning", MorningSec);
    }

    private void CountVotes()
    {
        var valid = votes.Where(x => alive.Contains(x.Key)).Select(x => x.Value).ToList();
        var top = valid.GroupBy(v => v).Select(g => (Id: g.Key, N: g.Count())).OrderByDescending(x => x.N).ToList();
        expelled = top.Count > 0 && (top.Count == 1 || top[0].N > top[1].N) && top[0].Id != 0 ? top[0].Id : null;
        Room.Log("vote", new { votes, expelled });
        if (expelled is int e)
        {
            foreach (var (voter, target) in votes) if (target == e && roles.GetValueOrDefault(e) == Hacker && Room.Player(voter) is { } p) p.Score += 50;
            Host = Room.T($"Группа решила: {Room.Player(e)?.Name} отчисляется. Последнее слово!", $"Топ шешті: {Room.Player(e)?.Name} шығарылады. Соңғы сөз!", $"The group decided: {Room.Player(e)?.Name} is expelled. Last words!");
            Go("lastword", LastWordSec);
        }
        else
        {
            Host = Room.T("Голоса разделились — никто не отчислен.", "Дауыстар бөлінді — ешкім шығарылмады.", "The vote is split — nobody is expelled.");
            StartNight();
        }
    }

    private void RevealExpelled()
    {
        var e = expelled!.Value;
        alive.Remove(e);
        Host = roles.GetValueOrDefault(e) == Hacker
            ? Room.T($"{Room.Player(e)?.Name} — хакер! Один из взломщиков пойман.", $"{Room.Player(e)?.Name} — хакер! Бұзушылардың бірі ұсталды.", $"{Room.Player(e)?.Name} was a hacker! One intruder caught.")
            : Room.T($"{Room.Player(e)?.Name} не был хакером…", $"{Room.Player(e)?.Name} хакер емес еді…", $"{Room.Player(e)?.Name} was not a hacker…");
        if (CheckWin()) return;
        Go("role", RoleSec);
    }

    private void ExamCame()
    {
        winner = "hackers";
        foreach (var (id, role) in roles)
            if (role == Hacker && Room.Player(id) is { } p) p.Score += 200;
        Host = Room.T("Наступило утро экзамена, а хакеры так и не пойманы… Победа Түлкі и её команды.", "Емтихан таңы атты, ал хакерлер ұсталмады… Түлкі мен оның командасы жеңді.", "The exam morning came and the hackers were never caught… Tulki's crew wins.");
        Room.Log("winner", new { winner, exam = true });
        Go("reveal", RevealSec);
    }

    private bool CheckWin()
    {
        if (HackersAlive == 0) winner = "students";
        else if (HackersAlive >= OthersAlive) winner = "hackers";
        if (winner == null) return false;
        foreach (var (id, role) in roles)
            if ((winner == "hackers") == (role == Hacker) && Room.Player(id) is { } p) p.Score += 200;
        Host = winner == "students"
            ? Room.T("Все хакеры найдены — экзамен спасён! Победа студентов.", "Барлық хакер табылды — емтихан аман! Студенттер жеңді.", "Every hacker is found — the exam is saved! The students win.")
            : Room.T("Хакеры захватили систему… Победа Түлкі и её команды.", "Хакерлер жүйені басып алды… Түлкі мен оның командасы жеңді.", "The hackers took over the system… Tulki's crew wins.");
        Room.Log("winner", new { winner });
        Go("reveal", RevealSec);
        return true;
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        switch (Phase)
        {
            case "night": Morning(); break;
            case "morning": Host = Room.T("Обсуждение: кто похож на хакера? Изучите лог ячеек.", "Талқылау: кім хакерге ұқсайды? Ұяшықтар журналын қараңыз.", "Discussion: who looks like a hacker? Study the cell log."); Go("discuss", DiscussSec); break;
            case "discuss": Host = Room.T("Голосуем: кого отчислить?", "Дауыс береміз: кімді шығарамыз?", "Vote: whom do we expel?"); Go("vote", VoteSec); break;
            case "vote": CountVotes(); break;
            case "lastword": RevealExpelled(); break;
            case "role": StartNight(); break;
            case "reveal": Finish(); break;
            default: return false;
        }
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        var me = p.UserId;
        if (!alive.Contains(me) && !(kind == "word" && expelled == me)) return "out";
        var role = roles.GetValueOrDefault(me);
        bool Target(out int t) => TryInt(data, "target", out t) && alive.Contains(t);

        // the hackers' closed channel works day and night
        if (kind == "hchat" && role == Hacker && TryString(data, "text", out var hm))
        {
            if (hm.Length is < 1 or > 200) return "length";
            hackerChat.Add((me, PartyRooms.Clean(hm)));
            Room.Changed();
            return null;
        }
        if (Phase == "night")
        {
            string? done = null;
            switch (kind)
            {
                case "answer" when TryInt(data, "index", out var i) && i >= 0 && i < options.Length && !answers.ContainsKey(me):
                    answers[me] = i; break;
                case "hack" when role == Hacker && Target(out var t) && roles[t] != Hacker:
                    hackPicks[me] = t; break;
                case "swap" when role == Hacker && TryString(data, "cell", out var cs) && cs.Length == 1:
                    var owner = cells.FirstOrDefault(x => x.Value == cs[0]).Key;
                    if (owner == 0 || roles.GetValueOrDefault(owner) == Hacker) return "bad";
                    // the bug: a wrong option, different from what the owner answered if possible
                    var wrong = Enumerable.Range(0, options.Length).Where(o => o != correct).ToList();
                    var pick = wrong.Where(o => !answers.TryGetValue(owner, out var oa) || o != oa).DefaultIfEmpty(wrong.FirstOrDefault()).First();
                    swap = (me, cs[0], pick); break;
                case "protect" when role == Admin && Target(out var t):
                    if (t == me && adminSelfUsed && protect != me) return "self";
                    if (protect == me && t != me) adminSelfUsed = false;
                    if (t == me) adminSelfUsed = true;
                    protect = t; break;
                case "check" when role == Auditor && Target(out var t) && t != me:
                    check = t; break;
                default: done = "phase"; break;
            }
            if (done != null) return done;
            Room.Changed();
            if (NightDone()) Morning();
            return null;
        }
        if (kind == "tests" && Phase is "morning" or "discuss" && role == Tester && !testerUsed)
        {
            testerUsed = true; testerReport = HackersAlive;
            Host = Room.T($"Тікен запустил тесты: хакеров в системе — {HackersAlive}.", $"Тікен тесттерді іске қосты: жүйеде {HackersAlive} хакер бар.", $"Tiken ran the tests: hackers in the system — {HackersAlive}.");
            Room.Log("tests", new { HackersAlive });
            Room.Changed();
            return null;
        }
        if (kind == "skip_discuss" && Phase == "discuss" && me == Room.HostId) { Go("vote", VoteSec); return null; }
        if (kind == "vote" && Phase == "vote" && TryInt(data, "target", out var who))
        {
            if (who != 0 && (who == me || !alive.Contains(who))) return "bad";
            votes[me] = who;
            Room.Changed();
            if (alive.Where(id => Room.Player(id)?.Connected ?? false).All(votes.ContainsKey)) CountVotes();
            return null;
        }
        if (kind == "word" && Phase == "lastword" && expelled == me && TryString(data, "text", out var w))
        {
            if (w.Length is < 1 or > 200) return "length";
            lastWord = PartyRooms.Clean(w);
            Room.Log("word", new { me, lastWord });
            RevealExpelled();
            return null;
        }
        return "phase";
    }

    // ------------------------------------------------------------------ chat: the night is quiet, the knocked-out talk among themselves

    public override string? ChatChannel(PartyPlayer p, string? requested)
    {
        if (p.IsTeacher) return "all";
        if (roles.ContainsKey(p.UserId) && !alive.Contains(p.UserId) && !Finished && Phase != "reveal") return "dead";
        if (Phase == "night") return roles.GetValueOrDefault(p.UserId) == Hacker ? "hackers" : null;
        return "all";
    }

    public override bool CanSee(ChatLine c, PartyPlayer? me) => c.Channel switch
    {
        "all" => true,
        "dead" => me != null && (me.IsTeacher || (roles.ContainsKey(me.UserId) && !alive.Contains(me.UserId)) || Finished),
        "hackers" => me != null && roles.GetValueOrDefault(me.UserId) == Hacker,
        _ => false,
    };

    // ------------------------------------------------------------------ the view of one player

    public override object View(PartyPlayer? v)
    {
        var me = v?.UserId ?? 0;
        var role = roles.GetValueOrDefault(me);
        var isHacker = role == Hacker;
        var over = Phase is "reveal" or "final";
        var teacher = v?.IsTeacher ?? false;
        var all = over || teacher;
        var inNight = Phase == "night";
        var myAlive = alive.Contains(me);
        return new
        {
            night,
            role,
            alive = alive.ToArray(),
            hackersCount = HackersFor(roles.Count),
            // partners only for hackers; everybody's role only at the end (and for the teacher running the room)
            partners = isHacker ? Hackers.Where(id => id != me).ToArray() : null,
            roles = all ? roles : null,
            winner,
            // ---- night
            myCell = cells.TryGetValue(me, out var mc) ? mc : (char?)null,
            hackerCells = isHacker && inNight ? Hackers.Where(cells.ContainsKey).Select(id => cells[id]).ToArray() : null,
            cellLetters = inNight ? cells.Values.OrderBy(x => x).ToArray() : null,
            question = inNight && (myAlive || teacher) ? new { question!.TopicTitle, question.Text, options } : null,
            answered = inNight ? answers.Count : 0,
            myAnswer = answers.TryGetValue(me, out var ma) && inNight ? ma : (int?)null,
            myTarget = !inNight ? null : role switch
            {
                Hacker => hackPicks.TryGetValue(me, out var hp) ? hp : (int?)null,
                Admin => protect,
                Auditor => check,
                _ => (int?)null,
            },
            hackPicks = isHacker && inNight ? hackPicks.Select(x => new { by = x.Key, target = x.Value }) : null,
            swapCell = isHacker && inNight ? swap?.Cell : null,
            adminSelfUsed = role == Admin ? adminSelfUsed : (bool?)null,
            // ---- after the night
            last = last == null ? null : new
            {
                last.Night, last.Question, last.Right,
                cells = last.Cells.Select(c => new { cell = c.Cell, answer = c.Answer, ok = c.Ok, edited = c.Edited }),
                swapFrom = last.SwapFrom, swapTo = last.SwapTo, victim = last.Victim, saved = last.Saved,
                // private to the Auditor (and shown to everyone at the end)
                audit = (role == Auditor || all) && last.AuditorResult is { } ar ? new { target = ar.Target, isHacker = ar.IsHacker } : null,
                dirty = role == Auditor || all ? last.Dirty : null,
            },
            testerUsed = role == Tester ? testerUsed : (bool?)null,
            testerReport,
            // ---- day
            voted = votes.Keys.ToArray(),
            myVote = votes.TryGetValue(me, out var mv) ? mv : (int?)null,
            votes = Phase is "lastword" or "role" or "reveal" or "final" ? votes : null,
            tally = Phase == "vote" ? votes.Values.Where(x => x != 0).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count()) : null,
            expelled,
            lastWord,
            expelledRole = Phase is "role" or "reveal" or "final" && expelled is int ex ? roles.GetValueOrDefault(ex) : null,
            hackerChat = isHacker ? hackerChat.TakeLast(30).Select(x => new { userId = x.UserId, text = x.Text }) : null,
        };
    }
}
