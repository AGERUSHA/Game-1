using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// "Teach Mysykai" — student screens (/Teach), teacher screens (transcripts, labeling, misconception bank)
/// and the admin's model page (metrics, retrain).
/// </summary>
[Authorize]
public class TeachController(AppDbContext db, TeachService teach, ExplanationClassifier classifier, CourseLang courseLang, ContentText content,
    AccessService access, AiTutor ai, LangService L, AuditLog audit) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ------------------------------------------------------------------ student

    public record HomeModel(List<(int Id, string Title)> Courses, int? CourseId, string Lang, List<TeachService.Concept> Concepts, List<TeachSession> Recent);

    [HttpGet("/Teach"), Authorize(Roles = "student,admin")]
    public async Task<IActionResult> Index(int? course)
    {
        var courses = await db.Enrollments.Where(e => e.UserId == MyId && e.Course.Status == "published")
            .Select(e => new { e.CourseId, e.Course.Title }).ToListAsync();
        var list = courses.Select(c => (c.CourseId, content.X(c.Title, courseLang.For(c.CourseId)))).ToList();
        var pick = course is int c0 && list.Any(c => c.CourseId == c0) ? c0 : list.FirstOrDefault().CourseId;
        var lang = pick > 0 ? courseLang.For(pick) : L.Current;
        var concepts = pick > 0 ? await teach.ConceptsAsync(MyId, pick, lang) : [];
        var recent = await db.TeachSessions.Include(s => s.Course).Where(s => s.UserId == MyId).OrderByDescending(s => s.Id).Take(8).ToListAsync();
        return View(new HomeModel(list, pick > 0 ? pick : null, lang, concepts, recent));
    }

    [HttpPost("/Teach/Start"), Authorize(Roles = "student,admin"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Start(int courseId, string[]? topics)
    {
        if (!await db.Enrollments.AnyAsync(e => e.UserId == MyId && e.CourseId == courseId)) return NotFound();
        if (topics is not { Length: > 0 })
        {
            TempData["Error"] = L.T("Выберите 1–3 темы.", "1–3 тақырып таңдаңыз.", "Pick 1–3 topics.");
            return Redirect($"/Teach?course={courseId}");
        }
        try
        {
            var s = await teach.StartAsync(MyId, courseId, topics.Take(3).ToList(), courseLang.For(courseId));
            return Redirect($"/Teach/Session/{s.Id}");
        }
        catch (InvalidOperationException)
        {
            TempData["Error"] = L.T("В этих темах нет вопросов — выберите другие.", "Бұл тақырыптарда сұрақ жоқ — басқасын таңдаңыз.", "These topics have no questions — pick others.");
            return Redirect($"/Teach?course={courseId}");
        }
    }

    private Task<TeachSession?> MineAsync(int id) =>
        db.TeachSessions.Include(s => s.Course).Include(s => s.Turns.OrderBy(t => t.Id)).FirstOrDefaultAsync(s => s.Id == id && s.UserId == MyId);

    [HttpGet("/Teach/Session/{id:int}"), Authorize(Roles = "student,admin")]
    public async Task<IActionResult> Session(int id)
    {
        var s = await MineAsync(id);
        if (s == null) return NotFound();
        if (s.Status == "done") return Redirect($"/Teach/Result/{id}");
        var topics = TeachService.TopicsOf(s);
        ViewData["Know"] = await db.KittenKnowledges.Where(k => k.UserId == MyId && k.CourseId == s.CourseId && topics.Contains(k.Topic)).ToDictionaryAsync(k => k.Topic, k => k.PKnow);
        ViewData["Titles"] = topics.ToDictionary(t => t, t => content.X(t, s.Lang));
        return View(s);
    }

    [HttpPost("/Teach/Explain"), Authorize(Roles = "student,admin"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Explain(int id, string? topic, string? text)
    {
        var s = await MineAsync(id);
        if (s == null || topic == null || string.IsNullOrWhiteSpace(text)) return BadRequest(new { ok = false });
        var r = await teach.ExplainAsync(s, topic, text);
        if (r == null) return Conflict(new { ok = false, error = L.T("По этой теме уже достаточно объяснений — переходите к следующей или к экзамену.", "Бұл тақырып бойынша түсіндірме жеткілікті — келесісіне немесе емтиханға өтіңіз.", "Enough explanations on this topic — move to the next one or to the exam.") });
        return Json(new { ok = true, label = r.Label, source = r.Source, before = r.Before, after = r.After, reply = r.Reply });
    }

    /// <summary>Opens the next concept of the session (the kitten confesses its misconception about it).</summary>
    [HttpPost("/Teach/Topic"), Authorize(Roles = "student,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Topic(int id, string? topic)
    {
        var s = await MineAsync(id);
        if (s == null || s.Status != "teaching" || topic == null || !TeachService.TopicsOf(s).Contains(topic)) return NotFound();
        if (!s.Turns.Any(t => t.Topic == topic)) await teach.OpenTopicAsync(s, topic);
        return Redirect($"/Teach/Session/{id}?topic={Uri.EscapeDataString(topic)}");
    }

    [HttpPost("/Teach/Exam"), Authorize(Roles = "student,admin"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Exam(int id)
    {
        var s = await MineAsync(id);
        if (s == null) return NotFound();
        if (!s.Turns.Any(t => t.Who == "student"))
        {
            TempData["Error"] = L.T("Сначала объясните Мысықай хотя бы одну тему.", "Алдымен Мысықайға кемінде бір тақырыпты түсіндіріңіз.", "Explain at least one topic to Mysykai first.");
            return Redirect($"/Teach/Session/{id}");
        }
        await teach.ExamAsync(s);
        return Redirect($"/Teach/Result/{id}");
    }

    [HttpGet("/Teach/Result/{id:int}"), Authorize(Roles = "student,admin")]
    public async Task<IActionResult> Result(int id)
    {
        var s = await MineAsync(id);
        if (s == null) return NotFound();
        if (s.Status != "done") return Redirect($"/Teach/Session/{id}");
        var topics = TeachService.TopicsOf(s);
        ViewData["Exam"] = await teach.ExamAsync(s);
        ViewData["Know"] = await db.KittenKnowledges.Where(k => k.UserId == MyId && k.CourseId == s.CourseId && topics.Contains(k.Topic)).ToDictionaryAsync(k => k.Topic, k => k.PKnow);
        ViewData["Titles"] = topics.ToDictionary(t => t, t => content.X(t, s.Lang));
        ViewData["Lessons"] = await db.Lessons.Where(l => l.Module.CourseId == s.CourseId).OrderBy(l => l.Module.Order).ThenBy(l => l.Order)
            .Select(l => new { l.Id, l.Title }).ToListAsync() is var ls ? ls.Select(l => (l.Id, content.X(l.Title, s.Lang))).ToList() : [];
        return View(s);
    }

    // ------------------------------------------------------------------ teacher: transcripts, labels, misconceptions

    public record TeacherModel(List<(int Id, string Title)> Courses, int? CourseId, string Filter, List<TeachTurn> Turns, Dictionary<int, string> Students,
        List<Misconception> Bank, List<string> Topics, int Labeled, int Unlabeled);

    [HttpGet("/Teacher/Teach"), Authorize(Roles = "teacher,admin")]
    public async Task<IActionResult> Teacher(int? course, string? filter)
    {
        var courses = (await access.TaughtCourses(MyId).OrderBy(c => c.Title).Select(c => new { c.Id, c.Title }).ToListAsync()).Select(c => (c.Id, content.X(c.Title, L.Current))).ToList();
        var pick = course is int c0 && courses.Any(c => c.Id == c0) ? c0 : courses.FirstOrDefault().Id;
        filter = filter is "wrong" or "unlabeled" or "all" ? filter : "unlabeled";
        var students = access.TaughtEnrollments(MyId).Where(e => e.CourseId == pick).Select(e => e.UserId);
        var q = db.TeachTurns.Include(t => t.Session).Where(t => t.Who == "student" && t.Session.CourseId == pick && students.Contains(t.Session.UserId));
        var labeled = await q.CountAsync(t => t.TeacherLabel != null);
        var unlabeled = await q.CountAsync(t => t.TeacherLabel == null);
        q = filter switch { "wrong" => q.Where(t => (t.TeacherLabel ?? t.Label) == "wrong"), "unlabeled" => q.Where(t => t.TeacherLabel == null), _ => q };
        var turns = await q.OrderByDescending(t => t.Id).Take(100).ToListAsync();
        var ids = turns.Select(t => t.Session.UserId).Distinct().ToList();
        var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());
        var bank = pick > 0 ? await db.Misconceptions.Where(m => m.CourseId == pick).OrderBy(m => m.Topic).ThenBy(m => m.Id).ToListAsync() : [];
        var topics = pick > 0 ? await db.Questions.Where(x => x.Test.CourseId == pick && x.Topic != "").Select(x => x.Topic).Distinct().OrderBy(x => x).ToListAsync() : [];
        return View(new TeacherModel(courses, pick > 0 ? pick : null, filter, turns, names, bank, topics, labeled, unlabeled));
    }

    /// <summary>The teacher's label is both a check of the student and a training example of the classifier.</summary>
    [HttpPost("/Teacher/Teach/Label"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Label(int id, string? label, string? back)
    {
        if (label is not ("correct" or "partial" or "wrong")) return BadRequest();
        var students = access.TaughtEnrollments(MyId).Select(e => new { e.UserId, e.CourseId });
        var t = await db.TeachTurns.Include(x => x.Session).FirstOrDefaultAsync(x => x.Id == id && x.Who == "student"
            && students.Any(e => e.UserId == x.Session.UserId && e.CourseId == x.Session.CourseId));
        if (t == null) return NotFound();
        t.TeacherLabel = label; t.LabeledById = MyId; t.LabeledAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (Request.Headers.Accept.ToString().Contains("application/json")) return Json(new { ok = true });
        return LocalRedirect(back != null && Url.IsLocalUrl(back) ? back : "/Teacher/Teach");
    }

    [HttpPost("/Teacher/Teach/Bank"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMisconception(int courseId, string? topic, string? text, string? lang)
    {
        if (!await access.TaughtCourses(MyId).AnyAsync(c => c.Id == courseId)) return NotFound();
        text = (text ?? "").Trim(); topic = (topic ?? "").Trim();
        if (text.Length is 0 or > 500 || topic.Length is 0 or > 100)
        {
            TempData["Error"] = L.T("Выберите тему и напишите заблуждение (до 500 символов).", "Тақырыпты таңдап, қате түсінікті жазыңыз (500 таңбаға дейін).", "Pick a topic and write the misconception (up to 500 characters).");
            return Redirect($"/Teacher/Teach?course={courseId}#bank");
        }
        db.Misconceptions.Add(new Misconception { CourseId = courseId, Topic = topic, Text = text, Lang = CourseLang.IsLocale(lang) ? lang! : "ru", Source = "teacher", CreatedById = MyId });
        await db.SaveChangesAsync();
        TempData["Success"] = L.T("Заблуждение добавлено в банк.", "Қате түсінік банкке қосылды.", "Misconception added to the bank.");
        return Redirect($"/Teacher/Teach?course={courseId}#bank");
    }

    [HttpPost("/Teacher/Teach/Bank/{id:int}/Delete"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMisconception(int id)
    {
        var m = await db.Misconceptions.FindAsync(id);
        if (m == null || !await access.TaughtCourses(MyId).AnyAsync(c => c.Id == m.CourseId)) return NotFound();
        db.Misconceptions.Remove(m);
        await db.SaveChangesAsync();
        return Redirect($"/Teacher/Teach?course={m.CourseId}#bank");
    }

    /// <summary>Fakes that fooled players in party games wait here until the teacher approves them for the kitten.</summary>
    [HttpPost("/Teacher/Teach/Bank/{id:int}/Approve"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveMisconception(int id)
    {
        var m = await db.Misconceptions.FindAsync(id);
        if (m == null || !await access.TaughtCourses(MyId).AnyAsync(c => c.Id == m.CourseId)) return NotFound();
        m.Approved = true;
        await db.SaveChangesAsync();
        TempData["Success"] = L.T("Заблуждение одобрено — Мысықай будет его использовать.", "Қате түсінік мақұлданды — Мысықай оны қолданады.", "Approved — Mysykai will use it.");
        return Redirect($"/Teacher/Teach?course={m.CourseId}#bank");
    }

    private record Suggested(List<string> Items);

    /// <summary>AI proposes typical misconceptions for a topic; the teacher keeps or deletes them.</summary>
    [HttpPost("/Teacher/Teach/Suggest"), Authorize(Roles = "teacher,admin"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Suggest(int courseId, string? topic, string? lang)
    {
        if (!await access.TaughtCourses(MyId).AnyAsync(c => c.Id == courseId) || string.IsNullOrWhiteSpace(topic)) return NotFound();
        var l = CourseLang.IsLocale(lang) ? lang! : "ru";
        var (v, err) = await ai.JsonAsync<Suggested>("Ты — методист. Пиши кратко.",
            $"Тема курса: «{content.X(topic, l)}». Дай 3 типичных заблуждения студентов по этой теме — каждое как реплику котёнка-новичка от первого лица (женский род), уверенно высказывающего неверную мысль. Язык: {(l == "kk" ? "казахский" : l == "en" ? "английский" : "русский")}.",
            new { type = "object", additionalProperties = false, required = new[] { "items" }, properties = new { items = new { type = "array", items = new { type = "string" } } } }, maxTokens: 1200);
        if (v?.Items is not { Count: > 0 })
        {
            TempData["Error"] = AiTutor.ErrorText(err ?? "failed", L);
            return Redirect($"/Teacher/Teach?course={courseId}#bank");
        }
        foreach (var t in v.Items.Take(5).Where(x => !string.IsNullOrWhiteSpace(x)))
            db.Misconceptions.Add(new Misconception { CourseId = courseId, Topic = topic, Text = t.Trim().Length > 500 ? t.Trim()[..500] : t.Trim(), Lang = l, Source = "ai", CreatedById = MyId });
        await db.SaveChangesAsync();
        TempData["Success"] = L.T("ИИ добавил заблуждения — проверьте и удалите лишние.", "ЖИ қате түсініктерді қосты — тексеріп, артығын жойыңыз.", "AI added misconceptions — review them and delete what you don't need.");
        return Redirect($"/Teacher/Teach?course={courseId}#bank");
    }

    // ------------------------------------------------------------------ admin: the model

    [HttpGet("/Admin/Mascot"), Authorize(Roles = "admin")]
    public async Task<IActionResult> Model()
    {
        ViewData["Labels"] = await db.TeachTurns.Where(t => t.TeacherLabel != null).GroupBy(t => t.TeacherLabel!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        ViewData["Sources"] = await db.TeachTurns.Where(t => t.Who == "student" && t.LabelSource != null).GroupBy(t => t.LabelSource!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        ViewData["Agreement"] = await db.TeachTurns.Where(t => t.TeacherLabel != null && t.Label != null).GroupBy(t => t.LabelSource!)
            .Select(g => new { g.Key, N = g.Count(), Same = g.Count(t => t.Label == t.TeacherLabel) }).ToDictionaryAsync(x => x.Key, x => (x.N, x.Same));
        ViewData["Sessions"] = await db.TeachSessions.CountAsync();
        return View(classifier.Metrics);
    }

    [HttpPost("/Admin/Mascot/Retrain"), Authorize(Roles = "admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Retrain()
    {
        var rows = await db.TeachTurns.Include(t => t.Session).Where(t => t.TeacherLabel != null && t.Who == "student")
            .Select(t => new { t.Text, t.Topic, t.TeacherLabel, t.Session.CourseId, t.Session.Lang }).ToListAsync();
        // key terms per concept, as at prediction time
        var terms = new Dictionary<(int, string), HashSet<string>>();
        var data = new List<ExplanationInput>();
        foreach (var r in rows)
        {
            if (!terms.TryGetValue((r.CourseId, r.Topic), out var set))
            {
                var qs = await db.Questions.Where(q => q.Test.CourseId == r.CourseId && q.Topic == r.Topic).Select(q => new { q.Text, q.Explanation }).ToListAsync();
                set = ExplanationFeatures.KeyTerms(r.Topic + " " + content.X(r.Topic, r.Lang), qs.SelectMany(q => new[] { q.Text, q.Explanation ?? "", content.X(q.Text, r.Lang), content.X(q.Explanation ?? "", r.Lang) }));
                terms[(r.CourseId, r.Topic)] = set;
            }
            data.Add(ExplanationFeatures.Build(r.Text, r.Topic, set, r.TeacherLabel!));
        }
        var m = await Task.Run(() => classifier.Train(data));
        await audit.LogAsync("settings", "mascot_retrained", $"{m.Labels} labels · acc {m.Accuracy:P0}");
        TempData[m.Note == null ? "Success" : "Error"] = m.Note == null
            ? L.T($"Модель обучена на {m.Labels} метках: точность {m.Accuracy:P0}, macro-F1 {m.MacroF1:0.00}.", $"Модель {m.Labels} белгіде оқытылды: дәлдік {m.Accuracy:P0}, macro-F1 {m.MacroF1:0.00}.", $"Model trained on {m.Labels} labels: accuracy {m.Accuracy:P0}, macro-F1 {m.MacroF1:0.00}.")
            : L.T($"Мало меток: нужно не меньше {ExplanationClassifier.MinLabels} и хотя бы два класса (сейчас {m.Labels}).", $"Белгілер аз: кемінде {ExplanationClassifier.MinLabels} және кемінде екі класс керек (қазір {m.Labels}).", $"Not enough labels: at least {ExplanationClassifier.MinLabels} of two or more classes are needed (now {m.Labels}).");
        return Redirect("/Admin/Mascot");
    }
}
