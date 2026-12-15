using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Game1.Services;

/// <summary>A question from the course question bank, in the room's course language.</summary>
public record PartyQuestion(int Id, string Topic, string TopicTitle, string Text, string[] Options, int Correct, string? Explanation);

public class PartyPlayer
{
    public int UserId { get; init; }
    public string Name { get; init; } = "";
    public bool IsTeacher { get; init; }
    public int Team { get; set; }
    public int Score { get; set; }
    public HashSet<string> Connections { get; } = [];
    /// <summary>Set for the server-side "ghost" opponent of a quick duel (no account, negative UserId).</summary>
    public GhostProfile? Ghost { get; init; }
    public bool Connected => Connections.Count > 0 || Ghost != null;
    public bool ChatMuted { get; set; }
    public bool VoiceMuted { get; set; }
    /// <summary>"Ready" mark in the lobby: only a hint for the host, the start isn't blocked by it. Ghosts are always ready.</summary>
    public bool Ready { get; set; }
    public DateTime LastSeen { get; set; } = DateTime.UtcNow;
    /// <summary>Messages in the current 5-second window (rate limit of the hub).</summary>
    public int Burst { get; set; }
    public DateTime BurstStart { get; set; }
}

public record ChatLine(int UserId, string Name, string Text, string? Phrase, int Team, string Channel, DateTime At);

/// <summary>Catalog entry of a party game (the lobby cards).</summary>
public record PartyGameInfo(string Id, string Icon, string[] Title, string[] Rules, int MinPlayers, int MaxPlayers, bool Teams);

public static class PartyCatalog
{
    public static readonly PartyGameInfo[] All =
    [
        new("fake", "drama", ["Ложный ответ", "Жалған жауап", "False answer"],
            ["Каждый пишет правдоподобный неверный ответ на вопрос курса. Ответы перемешиваются с верным: +100 за верный выбор, +50 за каждого, кого обманули.",
             "Әркім курс сұрағына сенімді жалған жауап жазады. Жауаптар дұрысымен араласады: дұрыс таңдау үшін +100, алданған әр адам үшін +50.",
             "Everyone writes a believable wrong answer to a course question. They are mixed with the right one: +100 for picking it, +50 for everyone you fool."], 2, 10, false),
        new("buzz", "bell-ring", ["Перехват", "Ұстап ал", "Interception"],
            ["Кто первым нажал кнопку — тот отвечает. Ошибся — вопрос уходит остальным. Подходит для проектора на паре.",
             "Кім бірінші батырманы басса — сол жауап береді. Қателессе — сұрақ басқаларға өтеді. Сабақтағы проекторға ыңғайлы.",
             "Whoever presses first answers. A miss passes the question to the others. Great on a classroom projector."], 2, 30, false),
        new("traitor", "venetian-mask", ["Предатель в коде", "Кодтағы сатқын", "Traitor in the code"],
            ["Все получают одно понятие, предатель — близкое. По кругу подсказки одним словом, обсуждение и голосование. Пойманный предатель ещё может победить, угадав понятие.",
             "Бәрі бір ұғым алады, сатқын — жақын ұғым. Кезекпен бір сөздік кеңес, талқылау және дауыс беру. Ұсталған сатқын ұғымды тапса, жеңіп шығады.",
             "Everyone gets one concept, the traitor a close one. One-word clues in turn, discussion and a vote. A caught traitor still wins by guessing the concept."], 3, 8, false),
        new("spy", "glasses", ["Шпион", "Тыңшы", "Spy"],
            ["Все знают понятие курса, кроме шпиона. Задавайте друг другу вопросы так, чтобы свои поняли, а шпион не догадался. Шпион может в любой момент назвать понятие — угадал, значит победил.",
             "Тыңшыдан басқаның бәрі курс ұғымын біледі. Бір-біріңізге сұрақты өзіңіздікілер түсінетіндей, ал тыңшы аңғармайтындай қойыңыз. Тыңшы кез келген сәтте ұғымды атай алады — тапса, жеңеді.",
             "Everyone knows a course concept except the spy. Ask each other questions so your side understands and the spy doesn't. The spy may name the concept at any time — a right guess wins."], 4, 10, false),
        new("dark", "moon-star", ["Тёмная сессия", "Қараңғы сессия", "Dark session"],
            ["Ночь перед экзаменом: среди вас хакеры. Ночью все решают задачу курса, а хакеры взламывают аккаунт и подменяют ответ. Днём ищите улики в логе ответов и голосуйте. Админ защищает, Аудитор проверяет, Тестировщик считает хакеров.",
             "Емтихан алдындағы түн: араларыңызда хакерлер бар. Түнде бәрі курс есебін шығарады, ал хакерлер аккаунт бұзып, жауапты ауыстырады. Күндіз жауаптар журналынан дәлел іздеп, дауыс беріңіз. Админ қорғайды, Аудитор тексереді, Тестілеуші хакерлерді санайды.",
             "The night before the exam: hackers are among you. At night everyone solves a course task while the hackers break into an account and swap an answer. By day look for evidence in the answer log and vote. The Admin protects, the Auditor checks, the Tester counts the hackers."], 6, 12, false),
        new("run", "footprints", ["Code Run", "Code Run", "Code Run"],
            ["Гонка на ответах: у каждого свой поток вопросов курса. Верно — шаг вперёд, быстро (до 6 с) — два шага, ошибка — шаг назад и 3 секунды штрафа. Первые на финише получают больше всех.",
             "Жауаптар жарысы: әркімнің өз сұрақ ағыны бар. Дұрыс — бір қадам алға, жылдам (6 с дейін) — екі қадам, қате — бір қадам артқа және 3 секунд айып. Мәреге бірінші жеткендер көп алады.",
             "A race on answers: everyone gets their own stream of course questions. Right is a step forward, fast (under 6 s) two steps, wrong a step back and a 3-second penalty. The first at the finish earn the most."], 2, 12, false),
        new("battle", "swords", ["Code Battle 3×3", "Code Battle 3×3", "Code Battle 3×3"],
            ["Две команды до трёх человек. 8 раундов: все отвечают на один вопрос одновременно, за верный ответ — 100 и бонус за скорость, вся команда верно — ещё +50. Победившая команда получает +150 каждому.",
             "Үш адамға дейінгі екі команда. 8 раунд: бәрі бір сұраққа бір уақытта жауап береді, дұрыс жауапқа — 100 және жылдамдық бонусы, бүкіл команда дұрыс — тағы +50. Жеңген команданың әрқайсысына +150.",
             "Two teams of up to three. 8 rounds: everyone answers the same question at once; a right answer is 100 plus a speed bonus, a whole team right +50 more. The winning team gets +150 each."], 2, 6, true),
        new("memory", "brain", ["Дуэль памяти", "Есте сақтау жекпе-жегі", "Memory duel"],
            ["Двое по очереди открывают по две карточки: вопрос курса и ответ на него — пара. Нашёл пару — ходи ещё раз, серия даёт бонус. Промах — карточки закрываются, ход переходит.",
             "Екеуі кезекпен екі карточкадан ашады: курс сұрағы мен оның жауабы — жұп. Жұп тапсаң — тағы жүр, серия бонус береді. Қате — карточкалар жабылып, жүріс ауысады.",
             "Two players take turns turning two cards: a course question and its answer make a pair. Find one and go again — streaks earn a bonus. A miss closes them and passes the turn."], 2, 2, false),
        new("secret", "key-round", ["Секретное слово", "Құпия сөз", "Secret word"],
            ["Ведущий видит понятие курса и пишет подсказки, не называя его. Остальные угадывают: чем быстрее, тем больше очков. Ведущий получает очки за каждого, кто угадал. Ведущие меняются каждый раунд.",
             "Жүргізуші курс ұғымын көріп, оны атамай кеңес жазады. Қалғандары табады: неғұрлым тез болса, соғұрлым көп ұпай. Жүргізуші тапқан әр адам үшін ұпай алады. Жүргізушілер әр раундта ауысады.",
             "The leader sees a course concept and writes clues without naming it. The others guess: the faster, the more points. The leader scores for everyone who gets it. Leaders change every round."], 3, 10, false),
        new("whoami", "user-round-search", ["Кто я?", "Мен кіммін?", "Who am I?"],
            ["Все, кроме героя раунда, видят понятие курса. Герой задаёт вопросы «да / нет», остальные отвечают кнопками. У героя три попытки назвать понятие — чем быстрее, тем больше очков; помощники тоже получают бонус.",
             "Раунд кейіпкерінен басқаның бәрі курс ұғымын көреді. Кейіпкер «иә / жоқ» сұрақтарын қояды, қалғандары батырмамен жауап береді. Кейіпкерде ұғымды атауға үш әрекет бар — неғұрлым тез болса, соғұрлым көп ұпай; көмектескендер де бонус алады.",
             "Everyone except the round's hero sees a course concept. The hero asks yes / no questions and the others answer with buttons. The hero has three tries to name it — faster means more points, and the helpers get a bonus too."], 2, 10, false),
        new("taboo", "message-circle-off", ["Объясни без слов", "Сөзсіз түсіндір", "Explain without words"],
            ["Две команды. Объясняющий описывает понятие, не используя запрещённые слова, команда угадывает. 60 секунд на ход.",
             "Екі команда. Түсіндіруші ұғымды тыйым салынған сөздерсіз сипаттайды, команда табады. Әр жүріске 60 секунд.",
             "Two teams. The explainer describes a concept without the forbidden words; the team guesses. 60 seconds a turn."], 4, 12, true),
    ];

    public static PartyGameInfo? Find(string? id) => All.FirstOrDefault(g => g.Id == id);
}

/// <summary>
/// One room: players, chat, the current game and the replay. All decisions happen here on the server; clients only send
/// intents ("vote X", "answer Y") through GameHub. Every method is called under <see cref="Gate"/>.
/// </summary>
public class PartyRoom
{
    public Lock Gate { get; } = new();
    public string Code { get; init; } = "";
    public string GameId { get; init; } = "";
    public int HostId { get; set; }
    public int? CourseId { get; init; }
    public string CourseTitle { get; init; } = "";
    public string Lang { get; init; } = "ru";
    public int? TournamentMatchId { get; init; }
    /// <summary>Tournament rooms: only these players may take a seat (others can watch).</summary>
    public HashSet<int>? AllowedUsers { get; init; }
    /// <summary>A quick-match duel: starts by itself as soon as every allowed player is connected.</summary>
    public bool AutoStart { get; init; }
    /// <summary>lobby | playing | finished</summary>
    public string Status { get; set; } = "lobby";
    public List<PartyPlayer> Players { get; } = [];
    public List<ChatLine> Chat { get; } = [];
    public List<object> Replay { get; } = [];
    public List<PartyQuestion> Questions { get; init; } = [];
    public PartyGame? Game { get; set; }
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public DateTime StartedAt { get; set; }
    public DateTime LastActivity { get; set; } = DateTime.UtcNow;
    public bool Saved { get; set; }
    /// <summary>Teacher switched off voice for everyone in this room.</summary>
    public bool VoiceOff { get; set; }
    public int Version { get; set; }

    public PartyPlayer? Player(int userId) => Players.FirstOrDefault(p => p.UserId == userId);
    /// <summary>Replay entry; t = milliseconds since the room was created, so lobby and game events share one timeline.</summary>
    public void Log(string kind, object data) => Replay.Add(new { t = (int)(DateTime.UtcNow - CreatedAt).TotalMilliseconds, kind, data });
    public void Changed() { Version++; LastActivity = DateTime.UtcNow; }

    public string T(string ru, string kk, string en) => Lang == "kk" ? kk : Lang == "en" ? en : ru;
}

/// <summary>Base of a game: phases with deadlines, intents, a personalized view per player.</summary>
public abstract class PartyGame(PartyRoom room)
{
    protected PartyRoom Room { get; } = room;
    public string Phase { get; protected set; } = "intro";
    public DateTime PhaseEnds { get; protected set; }
    public bool Finished { get; protected set; }
    /// <summary>(UserId, Topic, QuestionId, Text) — wrong answers and believed fakes; saved with the match.</summary>
    public List<(int UserId, string Topic, int? QuestionId, string Text)> Mistakes { get; } = [];
    /// <summary>Fakes good enough to fool someone — offered to the teacher for the misconception bank.</summary>
    public List<(string Topic, string Text)> GoodFakes { get; } = [];
    /// <summary>Host line of Mysykai shown above the game ("Round 2! …").</summary>
    public string Host { get; protected set; } = "";

    protected IEnumerable<PartyPlayer> Active => Room.Players.Where(p => !p.IsTeacher || Room.GameId == "buzz");

    protected void Go(string phase, int seconds)
    {
        Phase = phase;
        PhaseEnds = DateTime.UtcNow.AddSeconds(seconds);
        Room.Log("phase", new { phase, seconds });
        Room.Changed();
    }

    public abstract void Start();
    /// <summary>Called a few times a second; returns true when the state changed.</summary>
    public abstract bool Tick(DateTime now);
    /// <summary>A player's intent. Returns an error key for that player, or null when accepted.</summary>
    public abstract string? Intent(PartyPlayer p, string kind, JsonElement data);
    public abstract object View(PartyPlayer? viewer);

    /// <summary>Lets a ghost player act (called by the ticker); returns true when the state changed.
    /// Games without a ghost mode ignore it.</summary>
    public virtual bool GhostTick(PartyPlayer ghost, DateTime now) => false;

    /// <summary>
    /// The chat channel a message goes to: "all", "team" (taboo), or a game's own closed channel. Null refuses the
    /// message in this phase. Games with secret roles override this together with <see cref="CanSee"/>.
    /// </summary>
    public virtual string? ChatChannel(PartyPlayer p, string? requested) => requested == "team" && Room.GameId == "taboo" ? "team" : "all";

    /// <summary>Whether a chat line reaches this viewer (null = a spectator).</summary>
    public virtual bool CanSee(ChatLine c, PartyPlayer? me) => c.Channel == "all" || (me != null && c.Team == me.Team);

    protected void Finish()
    {
        Phase = "final"; Finished = true; PhaseEnds = DateTime.UtcNow;
        Host = Room.T("Игра окончена! Смотрите разбор ниже.", "Ойын аяқталды! Төменде талдау.", "Game over! See the review below.");
        Room.Log("final", Room.Players.Select(p => new { p.UserId, p.Score }));
        Room.Changed();
    }

    protected static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
    protected static int Rnd(int n) => RandomNumberGenerator.GetInt32(n);
    protected static List<T> Shuffle<T>(IEnumerable<T> src) => src.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToList();

    protected static bool TryString(JsonElement d, string prop, out string value)
    {
        value = "";
        if (d.ValueKind != JsonValueKind.Object || !d.TryGetProperty(prop, out var v) || v.ValueKind != JsonValueKind.String) return false;
        value = (v.GetString() ?? "").Trim();
        return true;
    }
    protected static bool TryInt(JsonElement d, string prop, out int value)
    {
        value = 0;
        return d.ValueKind == JsonValueKind.Object && d.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out value);
    }

    public static PartyGame Create(PartyRoom room) => room.GameId switch
    {
        "fake" => new FakeAnswerGame(room),
        "buzz" => new BuzzerGame(room),
        "traitor" => new TraitorGame(room),
        "taboo" => new TabooGame(room),
        "spy" => new SpyGame(room),
        "dark" => new DarkGame(room),
        "run" => new CodeRunGame(room),
        "battle" => new CodeBattleGame(room),
        "memory" => new MemoryDuelGame(room),
        "secret" => new SecretWordGame(room),
        "whoami" => new WhoAmIGame(room),
        _ => throw new ArgumentException(room.GameId),
    };
}

// ====================================================================== "False answer"

public class FakeAnswerGame(PartyRoom room) : PartyGame(room)
{
    private const int WriteSec = 45, VoteSec = 25, RevealSec = 9;
    private readonly List<PartyQuestion> rounds = Shuffle(room.Questions).Take(4).ToList();
    private int round = -1;
    private readonly Dictionary<int, string> fakes = [];
    private readonly Dictionary<int, int> votes = [];
    private List<(string Text, int[] Owners, bool Correct)> options = [];
    private Dictionary<int, int> gained = [];

    private PartyQuestion Q => rounds[round];

    public override void Start() => NextRound();

    private void NextRound()
    {
        round++;
        fakes.Clear(); votes.Clear(); options = []; gained = [];
        if (round >= rounds.Count) { Finish(); return; }
        Host = Room.T($"Раунд {round + 1}! Напишите ответ, который звучит правдоподобно, но неверен.", $"{round + 1}-раунд! Шынайы естілетін, бірақ қате жауап жазыңыз.", $"Round {round + 1}! Write an answer that sounds right but is wrong.");
        Room.Log("question", new { Q.Id, Q.Topic });
        Go("write", WriteSec);
    }

    private void OpenVote()
    {
        var list = new List<(string, int[], bool)> { (Q.Options[Q.Correct], [], true) };
        foreach (var g in fakes.GroupBy(f => Norm(f.Value)))
            list.Add((g.First().Value, g.Select(x => x.Key).ToArray(), false));
        // too few fakes → real distractors of the question join as "the house"
        foreach (var d in Shuffle(Q.Options.Where((_, i) => i != Q.Correct)))
        {
            if (list.Count >= Math.Max(3, Active.Count() + 1)) break;
            if (list.All(o => Norm(o.Item1) != Norm(d))) list.Add((d, [], false));
        }
        options = Shuffle(list);
        Host = Room.T("Найдите верный ответ среди ложных!", "Жалғандар арасынан дұрыс жауапты табыңыз!", "Find the right answer among the fakes!");
        Go("vote", VoteSec);
    }

    private void Reveal()
    {
        foreach (var (uid, idx) in votes)
        {
            var o = options[idx];
            if (o.Correct) Add(uid, 100);
            else
            {
                foreach (var owner in o.Owners.Where(x => x != uid)) Add(owner, 50);
                Mistakes.Add((uid, Q.Topic, Q.Id, o.Text));
                if (o.Owners.Length > 0) GoodFakes.Add((Q.Topic, o.Text));
            }
        }
        Room.Log("reveal", new { votes = votes.ToDictionary(v => v.Key, v => options[v.Value].Text), gained });
        Host = Room.T($"Верный ответ: «{Q.Options[Q.Correct]}».", $"Дұрыс жауап: «{Q.Options[Q.Correct]}».", $"The right answer: “{Q.Options[Q.Correct]}”.");
        Go("reveal", RevealSec);
    }

    private void Add(int uid, int pts)
    {
        if (Room.Player(uid) is { } p) p.Score += pts;
        gained[uid] = gained.GetValueOrDefault(uid) + pts;
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        switch (Phase)
        {
            case "write": OpenVote(); break;
            case "vote": Reveal(); break;
            case "reveal": NextRound(); break;
            default: return false;
        }
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (Phase == "write" && kind == "fake" && TryString(data, "text", out var text))
        {
            if (text.Length is < 1 or > 120) return "length";
            if (Norm(text) == Norm(Q.Options[Q.Correct])) return "too_right";
            fakes[p.UserId] = text;
            Room.Changed();
            if (Active.Where(x => x.Connected).All(x => fakes.ContainsKey(x.UserId))) OpenVote();
            return null;
        }
        if (Phase == "vote" && kind == "vote" && TryInt(data, "index", out var idx))
        {
            if (idx < 0 || idx >= options.Count) return "bad";
            if (options[idx].Owners.Contains(p.UserId)) return "own";
            votes[p.UserId] = idx;
            Room.Changed();
            if (Active.Where(x => x.Connected).All(x => votes.ContainsKey(x.UserId))) Reveal();
            return null;
        }
        return "phase";
    }

    public override object View(PartyPlayer? v) => new
    {
        round = round + 1, rounds = rounds.Count,
        question = round >= 0 && round < rounds.Count ? new { Q.Text, topic = Q.TopicTitle } : null,
        myFake = v != null ? fakes.GetValueOrDefault(v.UserId) : null,
        submitted = fakes.Keys.ToArray(),
        voted = votes.Keys.ToArray(),
        options = Phase is "vote" or "reveal" ? options.Select((o, i) => new
        {
            i, text = o.Text,
            mine = v != null && o.Owners.Contains(v.UserId),
            correct = Phase == "reveal" ? o.Correct : (bool?)null,
            owners = Phase == "reveal" ? o.Owners : null,
            voters = Phase == "reveal" ? votes.Where(x => x.Value == i).Select(x => x.Key).ToArray() : null,
        }) : null,
        myVote = v != null && votes.TryGetValue(v.UserId, out var mv) ? mv : (int?)null,
        gained = Phase == "reveal" ? gained : null,
        explanation = Phase == "reveal" && round < rounds.Count ? Q.Explanation : null,
    };
}

// ====================================================================== "Interception" (buzzer)

public class BuzzerGame(PartyRoom room) : PartyGame(room)
{
    private const int QuestionSec = 25, AnswerSec = 10, RevealSec = 6;
    private readonly List<PartyQuestion> rounds = Shuffle(room.Questions).Take(8).ToList();
    private int round = -1;
    private int? buzzer;
    private readonly HashSet<int> locked = [];
    private DateTime questionEnds;
    private int? winner;
    private readonly List<(int UserId, int Choice)> tries = [];

    private PartyQuestion Q => rounds[round];

    public override void Start() => Next();

    private void Next()
    {
        round++;
        buzzer = null; winner = null; locked.Clear(); tries.Clear();
        if (round >= rounds.Count) { Finish(); return; }
        Host = Room.T($"Вопрос {round + 1}! Жмите кнопку, если знаете ответ.", $"{round + 1}-сұрақ! Жауабын білсеңіз — батырманы басыңыз.", $"Question {round + 1}! Hit the button if you know it.");
        Room.Log("question", new { Q.Id, Q.Topic });
        Go("question", QuestionSec);
        questionEnds = PhaseEnds;
    }

    private void Reveal()
    {
        Host = winner is int w && Room.Player(w) is { } p
            ? Room.T($"{p.Name} перехватывает очки! Ответ: «{Q.Options[Q.Correct]}».", $"{p.Name} ұпайды ұстап алды! Жауап: «{Q.Options[Q.Correct]}».", $"{p.Name} takes it! Answer: “{Q.Options[Q.Correct]}”.")
            : Room.T($"Никто не ответил. Верно: «{Q.Options[Q.Correct]}».", $"Ешкім жауап бермеді. Дұрысы: «{Q.Options[Q.Correct]}».", $"Nobody got it. Right: “{Q.Options[Q.Correct]}”.");
        Go("reveal", RevealSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        switch (Phase)
        {
            case "question": Reveal(); break;
            case "answer":
                // silence counts as a miss
                if (buzzer is int b) { locked.Add(b); if (Room.Player(b) is { } bp) bp.Score -= 25; }
                buzzer = null;
                if (now < questionEnds && Active.Any(p => p.Connected && !locked.Contains(p.UserId))) { Phase = "question"; PhaseEnds = questionEnds; Room.Changed(); }
                else Reveal();
                break;
            case "reveal": Next(); break;
            default: return false;
        }
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (kind == "buzz" && Phase == "question")
        {
            if (locked.Contains(p.UserId)) return "locked";
            buzzer = p.UserId;
            Room.Log("buzz", new { p.UserId });
            Host = Room.T($"{p.Name} отвечает!", $"{p.Name} жауап береді!", $"{p.Name} answers!");
            Go("answer", AnswerSec);
            return null;
        }
        if (kind == "answer" && Phase == "answer" && buzzer == p.UserId && TryInt(data, "index", out var idx))
        {
            if (idx < 0 || idx >= Q.Options.Length) return "bad";
            tries.Add((p.UserId, idx));
            if (idx == Q.Correct)
            {
                var speed = Math.Max(0, (int)(questionEnds - DateTime.UtcNow).TotalSeconds);
                p.Score += 100 + speed * 2;
                winner = p.UserId;
                Reveal();
            }
            else
            {
                p.Score -= 50;
                locked.Add(p.UserId);
                Mistakes.Add((p.UserId, Q.Topic, Q.Id, Q.Options[idx]));
                buzzer = null;
                Host = Room.T($"Мимо! Вопрос снова открыт.", $"Қате! Сұрақ қайта ашық.", $"Miss! The question is open again.");
                if (DateTime.UtcNow < questionEnds && Active.Any(x => x.Connected && !locked.Contains(x.UserId))) { Phase = "question"; PhaseEnds = questionEnds; Room.Changed(); }
                else Reveal();
            }
            return null;
        }
        return "phase";
    }

    public override object View(PartyPlayer? v) => new
    {
        round = round + 1, rounds = rounds.Count,
        question = round >= 0 && round < rounds.Count ? new { Q.Text, topic = Q.TopicTitle, Q.Options } : null,
        buzzer, locked = locked.ToArray(), winner,
        correct = Phase == "reveal" && round < rounds.Count ? Q.Correct : (int?)null,
        tries = Phase == "reveal" ? tries.Select(t => new { t.UserId, t.Choice }) : null,
        explanation = Phase == "reveal" && round < rounds.Count ? Q.Explanation : null,
        questionEnds,
    };
}

// ====================================================================== "Traitor in the code"

public class TraitorGame(PartyRoom room) : PartyGame(room)
{
    private const int ClueSec = 30, DiscussSec = 60, VoteSec = 30, GuessSec = 25, RevealSec = 12, ClueRounds = 2;
    private string conceptA = "", conceptB = "", topicA = "";
    private string[] guessOptions = [];
    private int traitor;
    private List<int> order = [];
    private int turn;
    private readonly List<(int UserId, string Clue)> clues = [];
    private readonly Dictionary<int, int> votes = [];
    private int? accused;
    private bool? traitorWon;
    private int? guess;

    public override void Start()
    {
        var topics = Room.Questions.GroupBy(q => q.Topic).Select(g => g.First()).ToList();
        var a = topics[Rnd(topics.Count)];
        var others = topics.Where(t => t.Topic != a.Topic).ToList();
        topicA = a.Topic; conceptA = a.TopicTitle;
        conceptB = others.Count > 0 ? others[Rnd(others.Count)].TopicTitle : "";
        guessOptions = Shuffle(new[] { conceptA }.Concat(Shuffle(others.Select(o => o.TopicTitle)).Take(3))).ToArray();
        var players = Active.ToList();
        traitor = players[Rnd(players.Count)].UserId;
        order = Shuffle(players.Select(p => p.UserId));
        Room.Log("roles", new { traitor, conceptA, conceptB });
        Host = Room.T("Роли розданы! Посмотрите свою карту и дайте подсказку одним словом — но не называйте понятие.", "Рөлдер таратылды! Картаңызды қарап, бір сөзбен кеңес беріңіз — бірақ ұғымды атамаңыз.", "Roles are dealt! Check your card and give a one-word clue — without naming the concept.");
        turn = 0;
        Go("clue", ClueSec);
    }

    private int CurrentClueGiver => order[turn % order.Count];

    private void NextClue()
    {
        turn++;
        while (turn < order.Count * ClueRounds && !(Room.Player(CurrentClueGiver)?.Connected ?? false)) turn++;
        if (turn >= order.Count * ClueRounds)
        {
            Host = Room.T("Обсуждение! Кто, по-вашему, предатель?", "Талқылау! Сіздіңше, сатқын кім?", "Discussion! Who do you think the traitor is?");
            Go("discuss", DiscussSec);
        }
        else Go("clue", ClueSec);
    }

    private void Count()
    {
        var top = votes.Values.GroupBy(v => v).Select(g => (Id: g.Key, N: g.Count())).OrderByDescending(x => x.N).ToList();
        accused = top.Count > 0 && (top.Count == 1 || top[0].N > top[1].N) && top[0].Id != 0 ? top[0].Id : null;
        Room.Log("vote", new { votes, accused });
        if (accused == traitor)
        {
            Host = Room.T("Предатель пойман! Последний шанс: угадайте понятие команды.", "Сатқын ұсталды! Соңғы мүмкіндік: команданың ұғымын табыңыз.", "Traitor caught! Last chance: guess the team's concept.");
            Go("guess", GuessSec);
        }
        else End(traitorWins: true);
    }

    private void End(bool traitorWins)
    {
        traitorWon = traitorWins;
        foreach (var p in Active)
        {
            if (p.UserId == traitor) p.Score += traitorWins ? 200 : 0;
            else
            {
                if (!traitorWins) p.Score += 100;
                if (votes.GetValueOrDefault(p.UserId) == traitor) p.Score += 50;
            }
        }
        var t = Room.Player(traitor)?.Name ?? "?";
        Host = traitorWins
            ? Room.T($"Победил предатель — {t}! Понятие команды: «{conceptA}».", $"Сатқын жеңді — {t}! Команданың ұғымы: «{conceptA}».", $"The traitor wins — {t}! The team's concept: “{conceptA}”.")
            : Room.T($"Команда победила! Предатель {t} не угадал «{conceptA}».", $"Команда жеңді! Сатқын {t} «{conceptA}» ұғымын таппады.", $"The team wins! Traitor {t} didn't guess “{conceptA}”.");
        if (!traitorWins || guess == null) Mistakes.Add((traitor, topicA, null, conceptB.Length > 0 ? conceptB : "?"));
        Go("reveal", RevealSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        switch (Phase)
        {
            case "clue": NextClue(); break;
            case "discuss": Host = Room.T("Голосуем!", "Дауыс береміз!", "Vote!"); Go("vote", VoteSec); break;
            case "vote": Count(); break;
            case "guess": End(traitorWins: false); break;
            case "reveal": Finish(); break;
            default: return false;
        }
        return true;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (kind == "clue" && Phase == "clue" && CurrentClueGiver == p.UserId && TryString(data, "text", out var clue))
        {
            if (clue.Length is < 1 or > 40) return "length";
            var n = Norm(clue);
            if ((conceptA.Length > 0 && n.Contains(Norm(conceptA))) || (conceptB.Length > 0 && n.Contains(Norm(conceptB)))) return "named";
            clues.Add((p.UserId, clue));
            Room.Log("clue", new { p.UserId, clue });
            NextClue();
            return null;
        }
        if (kind == "vote" && Phase == "vote" && TryInt(data, "target", out var target))
        {
            if (target != 0 && (target == p.UserId || Room.Player(target) == null)) return "bad";
            votes[p.UserId] = target;
            Room.Changed();
            if (Active.Where(x => x.Connected).All(x => votes.ContainsKey(x.UserId))) Count();
            return null;
        }
        if (kind == "guess" && Phase == "guess" && p.UserId == traitor && TryInt(data, "index", out var gi))
        {
            if (gi < 0 || gi >= guessOptions.Length) return "bad";
            guess = gi;
            End(traitorWins: guessOptions[gi] == conceptA);
            return null;
        }
        if (kind == "skip_discuss" && Phase == "discuss" && p.UserId == Room.HostId) { Go("vote", VoteSec); return null; }
        return "phase";
    }

    public override object View(PartyPlayer? v)
    {
        var reveal = Phase is "reveal" or "final";
        var isTraitor = v?.UserId == traitor;
        return new
        {
            card = v == null || v.IsTeacher ? null : isTraitor ? (conceptB.Length > 0 ? conceptB : "???") : conceptA,
            isTraitor = v != null && (isTraitor && (Phase != "intro")),
            clueGiver = Phase == "clue" ? CurrentClueGiver : (int?)null,
            clueRound = turn / Math.Max(1, order.Count) + 1, clueRounds = ClueRounds,
            clues = clues.Select(c => new { c.UserId, c.Clue }),
            voted = votes.Keys.ToArray(),
            myVote = v != null && votes.TryGetValue(v.UserId, out var mv) ? mv : (int?)null,
            votes = reveal || Phase == "guess" ? votes : null,
            accused,
            guessOptions = Phase == "guess" && isTraitor ? guessOptions : null,
            traitor = reveal || (v?.IsTeacher ?? false) ? traitor : (int?)null,
            conceptA = reveal || (v?.IsTeacher ?? false) ? conceptA : null,
            conceptB = reveal || (v?.IsTeacher ?? false) ? conceptB : null,
            traitorWon,
        };
    }
}

// ====================================================================== "Spy"

/// <summary>
/// Everyone but the spy gets a course concept. Questions go along a chain — whoever answered asks next — for a few
/// minutes. Any player may once a game cry "I know who the spy is!" to start the vote early. The spy may at any time
/// name the concept out of six options: right — the spy wins, wrong — the group wins. The group also wins by voting
/// the spy out; a wrong vote lets the spy win. The concept never reaches the spy's view (tests check it).
/// </summary>
public class SpyGame(PartyRoom room) : PartyGame(room)
{
    public const int QuestionsSec = 210, TurnSec = 45, VoteSec = 40, RevealSec = 15, Options = 6;
    private string concept = "", topic = "", note = "";
    private string[] options = [];
    private int spy;
    private DateTime questionsEnd;
    private int asker, target;
    private string? pendingQuestion;
    private readonly List<(int Asker, int Target, string Q, string? A)> chain = [];
    private readonly HashSet<int> accusersUsed = [];
    private int? calledBy;
    private readonly Dictionary<int, int> votes = [];
    private int? accused;
    private bool? spyWon;
    private string? spyGuess;

    public override void Start()
    {
        var topics = Room.Questions.GroupBy(q => q.Topic).Select(g => g.First()).ToList();
        var a = topics[Rnd(topics.Count)];
        topic = a.Topic; concept = a.TopicTitle;
        // What Mysykai says about the concept after the game: an explanation from the same topic, if the course has one
        note = Room.Questions.Where(q => q.Topic == topic && !string.IsNullOrWhiteSpace(q.Explanation)).Select(q => q.Explanation!).FirstOrDefault() ?? "";
        options = Shuffle(new[] { concept }.Concat(Shuffle(topics.Where(t => t.Topic != topic).Select(t => t.TopicTitle).Distinct()).Take(Options - 1))).ToArray();
        var players = Active.ToList();
        spy = players[Rnd(players.Count)].UserId;
        Room.Log("roles", new { spy, concept });
        questionsEnd = DateTime.UtcNow.AddSeconds(QuestionsSec);
        asker = players[Rnd(players.Count)].UserId;
        target = 0;
        Host = Room.T("Роли розданы! Один из вас — шпион и не знает понятия. Задавайте вопросы по цепочке.", "Рөлдер таратылды! Біреуіңіз — тыңшы, ұғымды білмейді. Сұрақтарды тізбекпен қойыңыз.", "Roles are dealt! One of you is the spy and doesn't know the concept. Ask questions along the chain.");
        Go("ask", TurnSec);
    }

    /// <summary>Questions keep going until the time of the phase is up, then the vote.</summary>
    private void NextTurn(int nextAsker, DateTime? now = null)
    {
        pendingQuestion = null; target = 0;
        if ((now ?? DateTime.UtcNow) >= questionsEnd) { OpenVote(null); return; }
        asker = nextAsker;
        if (!(Room.Player(asker)?.Connected ?? false))
        {
            var live = Active.Where(p => p.Connected).ToList();
            if (live.Count == 0) { OpenVote(null); return; }
            asker = live[Rnd(live.Count)].UserId;
        }
        Go("ask", TurnSec);
    }

    private void OpenVote(int? by)
    {
        calledBy = by;
        Host = by is int b
            ? Room.T($"{Room.Player(b)?.Name} знает, кто шпион! Голосуем.", $"{Room.Player(b)?.Name} тыңшының кім екенін біледі! Дауыс береміз.", $"{Room.Player(b)?.Name} knows who the spy is! Vote.")
            : Room.T("Время вопросов вышло. Кто шпион?", "Сұрақ уақыты бітті. Тыңшы кім?", "Time for questions is up. Who is the spy?");
        Go("vote", VoteSec);
    }

    private void Count()
    {
        var top = votes.Values.GroupBy(v => v).Select(g => (Id: g.Key, N: g.Count())).OrderByDescending(x => x.N).ToList();
        accused = top.Count > 0 && (top.Count == 1 || top[0].N > top[1].N) && top[0].Id != 0 ? top[0].Id : null;
        Room.Log("vote", new { votes, accused });
        End(spyWins: accused != spy, byGuess: false);
    }

    private void End(bool spyWins, bool byGuess)
    {
        spyWon = spyWins;
        foreach (var p in Active)
        {
            if (p.UserId == spy) p.Score += spyWins ? 250 : 0;
            else
            {
                if (!spyWins) p.Score += 100;
                if (votes.GetValueOrDefault(p.UserId) == spy) p.Score += 50;
            }
        }
        var name = Room.Player(spy)?.Name ?? "?";
        Host = spyWins
            ? (byGuess
                ? Room.T($"Шпион {name} угадал понятие «{concept}» и победил!", $"Тыңшы {name} «{concept}» ұғымын тауып, жеңді!", $"Spy {name} guessed “{concept}” and wins!")
                : Room.T($"Голосование ошиблось — победил шпион {name}! Понятие: «{concept}».", $"Дауыс беру қателесті — тыңшы {name} жеңді! Ұғым: «{concept}».", $"The vote missed — spy {name} wins! The concept: “{concept}”."))
            : (byGuess
                ? Room.T($"Шпион {name} не угадал понятие «{concept}» — группа победила!", $"Тыңшы {name} «{concept}» ұғымын таппады — топ жеңді!", $"Spy {name} missed “{concept}” — the group wins!")
                : Room.T($"Шпион {name} пойман! Понятие было «{concept}».", $"Тыңшы {name} ұсталды! Ұғым «{concept}» еді.", $"Spy {name} caught! The concept was “{concept}”."));
        if (spyGuess != null && spyGuess != concept) Mistakes.Add((spy, topic, null, spyGuess));
        Go("reveal", RevealSec);
    }

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        switch (Phase)
        {
            // the asker took too long: the turn passes to someone else; an unanswered question is just dropped
            case "ask": NextTurn(Active.Where(p => p.Connected && p.UserId != asker).Select(p => p.UserId).DefaultIfEmpty(asker).OrderBy(_ => Rnd(1000)).First(), now); break;
            case "answer": NextTurn(target, now); break;
            case "vote": Count(); break;
            case "reveal": Finish(); break;
            default: return false;
        }
        return true;
    }

    /// <summary>A question or an answer must not say the concept out loud — that would hand it to the spy.</summary>
    private bool Names(string text) => concept.Length > 0 && Norm(text).Contains(Norm(concept));

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        var live = Phase is "ask" or "answer";
        if (kind == "ask" && Phase == "ask" && p.UserId == asker && TryInt(data, "target", out var to) && TryString(data, "text", out var q))
        {
            if (to == p.UserId || Room.Player(to) is not { } t || t.IsTeacher) return "bad";
            if (q.Length is < 2 or > 140) return "length";
            if (Names(q)) return "named";
            target = to; pendingQuestion = q;
            chain.Add((p.UserId, to, q, null));
            Room.Log("ask", new { p.UserId, to, q });
            Go("answer", TurnSec);
            return null;
        }
        if (kind == "answer" && Phase == "answer" && p.UserId == target && TryString(data, "text", out var a))
        {
            if (a.Length is < 1 or > 140) return "length";
            if (Names(a)) return "named";
            chain[^1] = chain[^1] with { A = a };
            Room.Log("answer", new { p.UserId, a });
            NextTurn(p.UserId);
            return null;
        }
        if (kind == "accuse" && !p.IsTeacher)
        {
            if (accusersUsed.Contains(p.UserId)) return "used";
            if (!live) return "phase";
            accusersUsed.Add(p.UserId);
            OpenVote(p.UserId);
            return null;
        }
        if (kind == "vote" && Phase == "vote" && TryInt(data, "target", out var who))
        {
            if (p.IsTeacher) return "phase";
            if (who != 0 && (who == p.UserId || Room.Player(who) == null)) return "bad";
            votes[p.UserId] = who;
            Room.Changed();
            if (Active.Where(x => x.Connected).All(x => votes.ContainsKey(x.UserId))) Count();
            return null;
        }
        if (kind == "guess" && Phase is "ask" or "answer" or "vote" && p.UserId == spy && TryInt(data, "index", out var gi))
        {
            if (gi < 0 || gi >= options.Length) return "bad";
            spyGuess = options[gi];
            Room.Log("guess", new { spyGuess });
            End(spyWins: spyGuess == concept, byGuess: true);
            return null;
        }
        return "phase";
    }

    public override object View(PartyPlayer? v)
    {
        var reveal = Phase is "reveal" or "final";
        var isSpy = v?.UserId == spy;
        var insider = reveal || (v?.IsTeacher ?? false);
        return new
        {
            // the spy's card is empty in every phase until the reveal; watchers see nothing either
            card = v == null || v.IsTeacher || isSpy ? null : concept,
            isSpy = v != null && isSpy,
            asker = Phase is "ask" or "answer" ? asker : (int?)null,
            target = Phase == "answer" ? target : (int?)null,
            question = Phase == "answer" ? pendingQuestion : null,
            secondsLeft = Phase is "ask" or "answer" ? Math.Max(0, (int)(questionsEnd - DateTime.UtcNow).TotalSeconds) : 0,
            chain = chain.Select(c => new { c.Asker, c.Target, c.Q, c.A }),
            canAccuse = v != null && !v.IsTeacher && !accusersUsed.Contains(v.UserId),
            calledBy,
            voted = votes.Keys.ToArray(),
            myVote = v != null && votes.TryGetValue(v.UserId, out var mv) ? mv : (int?)null,
            votes = reveal ? votes : null,
            accused = reveal ? accused : null,
            guessOptions = isSpy && !reveal ? options : null,
            spy = insider ? spy : (int?)null,
            concept = insider ? concept : null,
            note = reveal ? note : null,
            spyGuess = reveal ? spyGuess : null,
            spyWon,
        };
    }
}

// ====================================================================== "Explain without words"

public class TabooGame(PartyRoom room) : PartyGame(room)
{
    private const int TurnSec = 60, BreakSec = 6;
    private readonly List<(string Topic, string Title, string[] Forbidden)> deck = [];
    private int card;
    private int turnNo = -1;
    private int explainer;
    private int team;
    private readonly int[] teamScore = [0, 0];
    private readonly List<(int UserId, string Text, bool Ok)> feed = [];
    private readonly Dictionary<int, int> explainedBy = [];
    private int turns;

    public override void Start()
    {
        var players = Shuffle(Active);
        for (var i = 0; i < players.Count; i++) players[i].Team = i % 2;
        foreach (var g in Room.Questions.GroupBy(q => q.Topic))
        {
            var title = g.First().TopicTitle;
            var terms = ExplanationFeatures.KeyTerms(title, g.SelectMany(q => new[] { q.Text, q.Explanation ?? "" }))
                .Where(t => !Norm(title).Contains(t) && t.Length >= 4).Take(3).ToArray();
            deck.Add((g.Key, title, terms));
        }
        var shuffled = Shuffle(deck);
        deck.Clear();
        deck.AddRange(shuffled);
        turns = Math.Min(4, players.Count >= 4 ? 4 : 2);
        NextTurn();
    }

    private void NextTurn()
    {
        turnNo++;
        if (turnNo >= turns || deck.Count == 0) { Finish(); return; }
        team = turnNo % 2;
        var members = Active.Where(p => p.Team == team && p.Connected).OrderBy(p => explainedBy.GetValueOrDefault(p.UserId)).ThenBy(p => p.UserId).ToList();
        if (members.Count == 0) { NextTurn(); return; }
        explainer = members[0].UserId;
        explainedBy[explainer] = explainedBy.GetValueOrDefault(explainer) + 1;
        feed.Clear();
        var name = Room.Player(explainer)?.Name;
        Host = Room.T($"Объясняет {name} (команда {(team == 0 ? "А" : "Б")}). Нельзя называть понятие и запрещённые слова!", $"{name} түсіндіреді ({(team == 0 ? "А" : "Б")} командасы). Ұғымды және тыйым салынған сөздерді айтуға болмайды!", $"{name} explains (team {(team == 0 ? "A" : "B")}). Don't say the concept or the forbidden words!");
        Go("explain", TurnSec);
    }

    private (string Topic, string Title, string[] Forbidden) Card => deck[card % deck.Count];

    public override bool Tick(DateTime now)
    {
        if (Finished || now < PhaseEnds) return false;
        if (Phase == "explain") { Host = Room.T("Время! Смена хода.", "Уақыт бітті! Жүріс ауысады.", "Time! Switching turns."); card++; Go("break", BreakSec); return true; }
        if (Phase == "break") { NextTurn(); return true; }
        return false;
    }

    public override string? Intent(PartyPlayer p, string kind, JsonElement data)
    {
        if (Phase != "explain") return "phase";
        if (kind == "hint" && p.UserId == explainer && TryString(data, "text", out var hint))
        {
            if (hint.Length is < 1 or > 200) return "length";
            var words = Norm(hint);
            if (words.Contains(Norm(Card.Title)) || Card.Forbidden.Any(f => words.Split(' ').Any(w => w.StartsWith(f[..Math.Min(f.Length, 5)]))))
            {
                feed.Add((p.UserId, "🚫", false));
                teamScore[team] = Math.Max(0, teamScore[team] - 1);
                Room.Changed();
                return "forbidden";
            }
            feed.Add((p.UserId, hint, true));
            Room.Changed();
            return null;
        }
        if (kind == "guess" && p.UserId != explainer && p.Team == team && TryString(data, "text", out var g))
        {
            if (g.Length is < 1 or > 60) return "length";
            var ok = Close(Norm(g), Norm(Card.Title)) || Close(Norm(g), Norm(Card.Topic));
            feed.Add((p.UserId, g, ok));
            if (ok)
            {
                teamScore[team]++;
                p.Score += 50; Room.Player(explainer)!.Score += 50;
                Room.Log("guessed", new { p.UserId, Card.Topic });
                card++;
                Host = Room.T($"{p.Name} угадал(а)! Следующее понятие.", $"{p.Name} тапты! Келесі ұғым.", $"{p.Name} got it! Next concept.");
            }
            Room.Changed();
            return null;
        }
        if (kind == "skip" && p.UserId == explainer)
        {
            Mistakes.Add((p.UserId, Card.Topic, null, Card.Title));
            card++; Room.Changed(); return null;
        }
        return "phase";
    }

    private static bool Close(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return false;
        if (a == b || (b.Length >= 4 && a.Contains(b))) return true;
        // one typo is fine
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length] <= 1;
    }

    public override object View(PartyPlayer? v)
    {
        var mine = v != null && (v.UserId == explainer || (v.Team != team && Phase == "explain") || v.IsTeacher);
        return new
        {
            turn = turnNo + 1, turns, team, explainer, teamScore,
            card = mine && deck.Count > 0 ? new { Card.Title, Card.Forbidden } : null,
            feed = feed.Select(f => new { f.UserId, f.Text, f.Ok }),
            canGuess = v != null && v.Team == team && v.UserId != explainer && Phase == "explain",
        };
    }

    public int Winner => teamScore[0] == teamScore[1] ? -1 : teamScore[0] > teamScore[1] ? 0 : 1;
}
