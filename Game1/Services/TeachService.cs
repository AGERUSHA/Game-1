using System.Security.Cryptography;
using System.Text.Json;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// "Teach Mysykai": the kitten confesses a misconception, the student explains, the explanation is labeled
/// (ML.NET model → LLM → keyword rule), BKT updates the kitten's P(know), the LLM voices the kitten; finally the kitten
/// takes an exam of real course questions and answers each by its own probability. The kitten's grade is the student's.
/// </summary>
public class TeachService(AppDbContext db, ExplanationClassifier classifier, AiTutor ai, ContentText content, Progression progression, ILogger<TeachService> log)
{
    public const int MaxTurnsPerTopic = 6, ExamSize = 5, XpSessionsPerDay = 5;

    public record Concept(string Topic, string Title, int Questions, double PKnow, int Explanations);

    /// <summary>Concepts of a course = topics of its questions, with the student's kitten knowledge.</summary>
    public async Task<List<Concept>> ConceptsAsync(int userId, int courseId, string lang)
    {
        var topics = await db.Questions.Where(q => q.Test.CourseId == courseId && q.Topic != "").GroupBy(q => q.Topic)
            .Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var known = await db.KittenKnowledges.Where(k => k.UserId == userId && k.CourseId == courseId).ToDictionaryAsync(k => k.Topic);
        return topics.Select(t => new Concept(t.Key, content.X(t.Key, lang), t.N,
                known.TryGetValue(t.Key, out var k) ? k.PKnow : Bkt.PInit, known.TryGetValue(t.Key, out var k2) ? k2.Explanations : 0))
            .OrderBy(c => c.PKnow).ThenBy(c => c.Title).ToList();
    }

    private async Task<KittenKnowledge> KnowledgeAsync(int userId, int courseId, string topic)
    {
        var k = await db.KittenKnowledges.FirstOrDefaultAsync(x => x.UserId == userId && x.CourseId == courseId && x.Topic == topic);
        if (k == null)
        {
            k = new KittenKnowledge { UserId = userId, CourseId = courseId, Topic = topic, PKnow = Bkt.PInit };
            db.KittenKnowledges.Add(k);
        }
        return k;
    }

    private static string T(string lang, string ru, string kk, string en) => lang == "kk" ? kk : lang == "en" ? en : ru;

    // ------------------------------------------------------------------ start

    public async Task<TeachSession> StartAsync(int userId, int courseId, IReadOnlyList<string> topics, string lang)
    {
        var valid = await db.Questions.Where(q => q.Test.CourseId == courseId && topics.Contains(q.Topic)).Select(q => q.Topic).Distinct().ToListAsync();
        if (valid.Count == 0) throw new InvalidOperationException("no topics");
        var s = new TeachSession { UserId = userId, CourseId = courseId, Topics = string.Join("|", valid.Take(3)), Lang = lang };
        db.TeachSessions.Add(s);
        await db.SaveChangesAsync();
        await OpenTopicAsync(s, valid[0]);
        return s;
    }

    public static string[] TopicsOf(TeachSession s) => s.Topics.Split('|', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The kitten's first line on a concept: a misconception from the bank (or a new one from AI, saved to the bank).</summary>
    public async Task OpenTopicAsync(TeachSession s, string topic)
    {
        var title = content.X(topic, s.Lang);
        var bank = await db.Misconceptions.Where(m => m.CourseId == s.CourseId && m.Topic == topic && m.Lang == s.Lang && m.Approved).Select(m => m.Text).ToListAsync();
        string? line = bank.Count > 0 ? bank[RandomNumberGenerator.GetInt32(bank.Count)] : null;
        if (line == null && ai.IsConfigured)
        {
            var reply = await ai.AskAsync(
                $"Ты — котёнок-новичок Мысықай. Пиши на языке: {LangName(s.Lang)}. Одна-две фразы, от первого лица, о себе в женском роде, без приветствий.",
                [new(true, $"Тема курса: «{title}». Признайся в одном типичном заблуждении студентов по этой теме (уверенно скажи неправильную мысль) и попроси объяснить.")],
                maxTokens: 300);
            if (reply.Text is { Length: > 0 } t)
            {
                line = t.Trim().Length > 480 ? t.Trim()[..480] : t.Trim();
                db.Misconceptions.Add(new Misconception { CourseId = s.CourseId, Topic = topic, Text = line, Lang = s.Lang, Source = "ai" });
            }
        }
        line ??= T(s.Lang, $"Мяу… Я совсем не понимаю, что такое «{title}». Объяснишь мне своими словами? Можно с примером.",
            $"Мияу… «{title}» деген не екенін мүлде түсінбеймін. Өз сөзіңмен түсіндіріп бересің бе? Мысалмен болса да болады.",
            $"Meow… I really don't get what “{title}” is. Can you explain it in your own words? An example helps.");
        db.TeachTurns.Add(new TeachTurn { SessionId = s.Id, Topic = topic, Who = "kitten", Text = line });
        await db.SaveChangesAsync();
    }

    private static string LangName(string lang) => lang switch { "kk" => "казахский", "en" => "английский", _ => "русский" };

    // ------------------------------------------------------------------ explain

    public record TurnResult(string Label, double Confidence, string Source, double Before, double After, string Reply);

    public async Task<TurnResult?> ExplainAsync(TeachSession s, string topic, string text)
    {
        if (s.Status != "teaching" || !TopicsOf(s).Contains(topic)) return null;
        text = text.Trim();
        if (text.Length is 0 or > 3000) return null;
        var turns = await db.TeachTurns.Where(t => t.SessionId == s.Id && t.Topic == topic).OrderBy(t => t.Id).ToListAsync();
        if (turns.Count(t => t.Who == "student") >= MaxTurnsPerTopic) return null;

        // features: key terms from the concept's questions and explanations (original + course language)
        var qs = await db.Questions.Where(q => q.Test.CourseId == s.CourseId && q.Topic == topic).Select(q => new { q.Text, q.Explanation }).ToListAsync();
        var refTexts = qs.SelectMany(q => new[] { q.Text, q.Explanation ?? "", content.X(q.Text, s.Lang), content.X(q.Explanation ?? "", s.Lang) });
        var terms = ExplanationFeatures.KeyTerms(topic + " " + content.X(topic, s.Lang), refTexts);
        var x = ExplanationFeatures.Build(text, topic, terms);

        // 1) own model, 2) LLM (labels and voices in one call), 3) rule
        string label; double confidence; string source; string? reply = null;
        if (classifier.Predict(x) is { } p) { (label, confidence, source) = (p.Label, p.Confidence, "model"); }
        else if (ai.IsConfigured && await LlmJudgeAsync(s, topic, turns, text) is { } j) { (label, confidence, source, reply) = (j.Label, 0.7, "llm", j.Reply); }
        else { (label, confidence) = ExplanationFeatures.Rule(x); source = "rule"; }

        var k = await KnowledgeAsync(s.UserId, s.CourseId, topic);
        var before = k.PKnow;
        k.PKnow = Bkt.Update(k.PKnow, Bkt.Evidence(label));
        k.Explanations++;
        k.UpdatedAt = DateTime.UtcNow;

        db.TeachTurns.Add(new TeachTurn { SessionId = s.Id, Topic = topic, Who = "student", Text = text, Label = label, Confidence = confidence, LabelSource = source, PKnowBefore = before, PKnowAfter = k.PKnow });
        reply ??= await VoiceAsync(s, topic, turns, text, label, k.PKnow);
        db.TeachTurns.Add(new TeachTurn { SessionId = s.Id, Topic = topic, Who = "kitten", Text = reply });
        await db.SaveChangesAsync();
        return new TurnResult(label, confidence, source, before, k.PKnow, reply);
    }

    private record Judge(string Label, string Reply);

    private static readonly object JudgeSchema = new
    {
        type = "object", additionalProperties = false, required = new[] { "label", "reply" },
        properties = new
        {
            label = new { type = "string", @enum = new[] { "correct", "partial", "wrong" } },
            reply = new { type = "string" },
        },
    };

    private async Task<Judge?> LlmJudgeAsync(TeachSession s, string topic, List<TeachTurn> turns, string text)
    {
        var transcript = string.Join("\n", turns.TakeLast(6).Select(t => (t.Who == "kitten" ? "Мысықай: " : "Студент: ") + t.Text));
        var (v, err) = await ai.JsonAsync<Judge>(
            "Ты оцениваешь объяснение студента и озвучиваешь котёнка-новичка Мысықай (о себе в женском роде).",
            $"""
            Тема: «{content.X(topic, s.Lang)}». Язык ответа котёнка: {LangName(s.Lang)}.
            Диалог:
            {transcript}
            Новое объяснение студента: {text}

            1) label: "correct" — верно и по сути; "partial" — частично верно или неполно; "wrong" — неверно или не по теме.
            2) reply: реплика котёнка (1–3 предложения) на языке {LangName(s.Lang)}. Если label=correct — котёнок понял и пересказывает своими словами, может задать уточняющий вопрос.
               partial — понял частично, переспрашивает о недостающем. wrong — остаётся при заблуждении или приводит неверный пример (можно короткий код с ошибкой), просит объяснить иначе.
               Не раскрывай правильный ответ сам — котёнок учится у студента.
            """, JudgeSchema, maxTokens: 800);
        if (v == null || v.Label is not ("correct" or "partial" or "wrong") || string.IsNullOrWhiteSpace(v.Reply))
        {
            if (err != null) log.LogInformation("LLM judge unavailable: {Error}", err);
            return null;
        }
        return v with { Reply = v.Reply.Trim().Length > 1500 ? v.Reply.Trim()[..1500] : v.Reply.Trim() };
    }

    /// <summary>The kitten's words after the model decided: the LLM if configured, otherwise a template.</summary>
    private async Task<string> VoiceAsync(TeachSession s, string topic, List<TeachTurn> turns, string text, string label, double pKnow)
    {
        if (ai.IsConfigured)
        {
            var transcript = string.Join("\n", turns.TakeLast(6).Select(t => (t.Who == "kitten" ? "Мысықай: " : "Студент: ") + t.Text));
            var r = await ai.AskAsync($"Ты — котёнок-новичок Мысықай, ученица студента. Говори на языке: {LangName(s.Lang)}. 1–3 предложения, о себе в женском роде. Не выдавай правильный ответ сам.",
                [new(true, $"Тема «{content.X(topic, s.Lang)}». Твоё знание темы P(know) = {pKnow:0.00}. Оценка последнего объяснения моделью: {label}.\nДиалог:\n{transcript}\nСтудент: {text}\n" +
                    (label == "correct" ? "Ты поняла: перескажи своими словами и задай уточняющий вопрос." : label == "partial" ? "Поняла частично: спроси о том, чего не хватает." : "Не поняла: приведи неверный пример (можно короткий код с ошибкой) и попроси объяснить иначе."))],
                maxTokens: 500);
            if (r.Text is { Length: > 0 } t) return t.Trim().Length > 1500 ? t.Trim()[..1500] : t.Trim();
        }
        return label switch
        {
            "correct" => T(s.Lang, "Ой, кажется, я поняла! 🎉 Ещё один пример — и я точно запомню.", "Ой, түсіндім сияқты! 🎉 Тағы бір мысал — сонда міндетті түрде есте сақтаймын.", "Oh, I think I get it! 🎉 One more example and I'll remember for sure."),
            "partial" => T(s.Lang, "Хм, кое-что поняла, но не всё… А в каком случае это не сработает?", "Хм, біразын түсіндім, бірақ бәрін емес… Қай жағдайда бұл жұмыс істемейді?", "Hmm, I got part of it… When would this not work?"),
            _ => T(s.Lang, "Мяу? Я всё ещё запутана… Можешь объяснить по-другому, проще?", "Мияу? Әлі шатасып жүрмін… Басқаша, қарапайымырақ түсіндіре аласың ба?", "Meow? I'm still confused… Can you explain it differently, more simply?"),
        };
    }

    // ------------------------------------------------------------------ exam

    public record ExamItem(int QuestionId, string Question, string[] Options, int Chosen, int Correct, string Topic, string? Explanation);

    /// <summary>The kitten takes the exam: up to 5 real questions of the taught concepts, each answered by its own P(correct).</summary>
    public async Task<List<ExamItem>> ExamAsync(TeachSession s)
    {
        if (s.Status == "done" && s.Exam != null) return JsonSerializer.Deserialize<List<ExamItem>>(s.Exam) ?? [];
        var topics = TopicsOf(s);
        var pool = await db.Questions.Where(q => q.Test.CourseId == s.CourseId && topics.Contains(q.Topic)).ToListAsync();
        var picked = pool.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).Take(ExamSize).ToList();
        var know = await db.KittenKnowledges.Where(k => k.UserId == s.UserId && k.CourseId == s.CourseId && topics.Contains(k.Topic)).ToDictionaryAsync(k => k.Topic, k => k.PKnow);
        var items = picked.Select(q =>
        {
            var options = content.X(q.Options, s.Lang).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(o => o.Trim()).ToArray();
            if (options.Length < 2) options = q.Options.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(o => o.Trim()).ToArray();
            var p = Bkt.PCorrect(know.GetValueOrDefault(q.Topic, Bkt.PInit), pGuess: options.Length > 0 ? 1.0 / options.Length : Bkt.PGuess);
            var right = RandomNumberGenerator.GetInt32(10000) < p * 10000;
            var wrongs = Enumerable.Range(0, options.Length).Where(i => i != q.Correct).ToList();
            var chosen = right || wrongs.Count == 0 ? q.Correct : wrongs[RandomNumberGenerator.GetInt32(wrongs.Count)];
            return new ExamItem(q.Id, content.X(q.Text, s.Lang), options, chosen, q.Correct, q.Topic, content.XN(q.Explanation, s.Lang));
        }).ToList();

        s.Exam = JsonSerializer.Serialize(items);
        s.ExamTotal = items.Count;
        s.ExamCorrect = items.Count(i => i.Chosen == i.Correct);
        var pct = s.ExamTotal == 0 ? 0 : s.ExamCorrect * 100 / s.ExamTotal;
        s.Stars = pct >= 80 ? 3 : pct >= 60 ? 2 : pct >= 40 ? 1 : 0;
        s.Status = "done";
        s.FinishedAt = DateTime.UtcNow;

        // XP only for a real lesson (at least one explanation that wasn't wrong) and at most 5 sessions a day
        var today = DateTime.UtcNow.Date;
        var taught = await db.TeachTurns.AnyAsync(t => t.SessionId == s.Id && t.Who == "student" && t.Label != "wrong");
        var paidToday = await db.TeachSessions.CountAsync(x => x.UserId == s.UserId && x.Xp > 0 && x.FinishedAt >= today);
        if (taught && paidToday < XpSessionsPerDay) s.Xp = 10 + 10 * s.ExamCorrect;
        await db.SaveChangesAsync();
        if (s.Xp > 0)
        {
            var course = await db.Courses.Where(c => c.Id == s.CourseId).Select(c => c.Title).FirstAsync();
            await progression.AwardAsync(s.UserId, s.Xp, "teach", content.X(course, s.Lang), $"teach:{s.Id}");
        }
        return items;
    }
}
