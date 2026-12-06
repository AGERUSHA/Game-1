using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Course studio for teachers and admins: create a course, build its programme (modules, lessons,
/// quizzes, assignments), add materials and publish. Teachers change only their own courses;
/// any course can be opened read-only through <see cref="Open"/>.
/// </summary>
[Authorize(Roles = "teacher,admin")]
public class StudioController(CourseStudio studio, AppDbContext db, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("admin");

    private IActionResult Ok(string ru, string kk, string en, string action, object? route = null)
    {
        TempData["Success"] = L.T(ru, kk, en);
        return RedirectToAction(action, route);
    }

    private IActionResult Fail(string ru, string kk, string en, string action, object? route = null)
    {
        TempData["Error"] = L.T(ru, kk, en);
        return RedirectToAction(action, route);
    }

    /// <summary>
    /// Kazakh / English versions of a form's texts: input "title_kk" goes to {"kk":{"Title":…}}.
    /// Russian (the author's language) stays in the plain fields.
    /// </summary>
    private static string? I18n(IFormCollection f, params (string Input, string Field)[] fields) =>
        ContentText.Write(ContentText.Translated.ToDictionary(lang => lang,
            lang => fields.ToDictionary(x => x.Field, x => f[$"{x.Input}_{lang}"].ToString())));

    private static readonly (string, string)[] CourseFields =
        [("title", "Title"), ("subtitle", "Subtitle"), ("description", "Description"), ("outcomes", "Outcomes")];

    private static CourseStudio.CourseInfo Info(IFormCollection f) => new(
        f["title"].ToString(), f["subtitle"].ToString(), f["category"].ToString(), f["description"].ToString(),
        f["outcomes"].ToString(), f["cover"].ToString(), f["icon"].ToString(), f["level"].ToString(),
        int.TryParse(f["hours"], out var h) ? h : 0);

    // ------------------------------------------------------------------ course

    public IActionResult Index() => RedirectToAction("Courses", IsAdmin ? "Admin" : "Teacher");

    [RequirePermission("create")]
    public IActionResult Create() => View(new CourseEntity { Cover = "violet", Icon = "book-open", Level = CourseStudio.Levels[0], Hours = 10 });

    [HttpPost, ValidateAntiForgeryToken]
    [RequirePermission("create")]
    public async Task<IActionResult> Create(IFormCollection form)
    {
        var info = Info(form);
        if (string.IsNullOrWhiteSpace(info.Title))
        {
            ViewData["Error"] = L.T("Введите название курса.", "Курс атауын енгізіңіз.", "Enter the course title.");
            return View(new CourseEntity { Title = info.Title, Subtitle = info.Subtitle, Category = info.Category, Description = info.Description,
                Outcomes = info.Outcomes, Cover = info.Cover, Icon = info.Icon, Level = info.Level, Hours = info.Hours });
        }
        var name = await db.Users.Where(u => u.Id == MyId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstAsync();
        var c = await studio.CreateAsync(info, MyId, name, I18n(form, CourseFields));
        return Ok("Курс создан. Теперь соберите программу.", "Курс жасалды. Енді бағдарламаны құрыңыз.", "Course created. Now build the programme.",
            nameof(Edit), new { id = c.Id, tab = "program" });
    }

    public async Task<IActionResult> Edit(int id, string tab = "program")
    {
        var c = await studio.FindAsync(id, MyId, IsAdmin);
        if (c == null) return await db.Courses.AnyAsync(x => x.Id == id) ? RedirectToAction(nameof(Open), new { id }) : NotFound();

        ViewData["Tab"] = tab;
        ViewData["Stats"] = new
        {
            Students = await db.Enrollments.CountAsync(e => e.CourseId == id),
            Tests = await db.Tests.CountAsync(t => t.CourseId == id),
            Questions = await db.Questions.CountAsync(q => q.Test.CourseId == id),
        };
        ViewData["QuestionCounts"] = await db.Tests.Where(t => t.CourseId == id && t.LessonId != null)
            .ToDictionaryAsync(t => t.LessonId!.Value, t => t.Questions.Count);
        if (IsAdmin)
            ViewData["Teachers"] = await db.Users.Where(u => u.Role == "teacher" && u.Status == "active")
                .OrderBy(u => u.FirstName).Select(u => new { u.Id, Name = (u.FirstName + " " + u.LastName).Trim() })
                .ToListAsync();
        return View(c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveInfo(int id, IFormCollection form)
    {
        if (await studio.FindAsync(id, MyId, IsAdmin) is not { } c) return NotFound();
        var info = Info(form);
        if (string.IsNullOrWhiteSpace(info.Title))
            return Fail("Название курса не может быть пустым.", "Курс атауы бос болмауы керек.", "The title can't be empty.", nameof(Edit), new { id, tab = "info" });
        c.I18n = I18n(form, CourseFields);
        await studio.UpdateInfoAsync(c, info);
        return Ok("Описание курса сохранено", "Курс сипаттамасы сақталды", "Course details saved", nameof(Edit), new { id, tab = "info" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(int id, string status, string? reason)
    {
        if (await studio.FindAsync(id, MyId, IsAdmin) is not { } c) return NotFound();
        if (status == "review" && !c.Modules.SelectMany(m => m.Lessons).Any())
            return Fail("Добавьте хотя бы один урок, прежде чем отправлять курс.", "Курсты жібермес бұрын кемінде бір сабақ қосыңыз.", "Add at least one lesson first.", nameof(Edit), new { id, tab = "publish" });
        if (!await studio.SetStatusAsync(c, status, IsAdmin, reason))
            return Fail("Это действие недоступно.", "Бұл әрекет қолжетімсіз.", "This action is not available.", nameof(Edit), new { id, tab = "publish" });
        TempData["Success"] = status switch
        {
            "review" => L.T("Курс отправлен на проверку администратору", "Курс әкімшіге тексеруге жіберілді", "Sent to the admin for review"),
            "published" => L.T("Курс опубликован — студенты уже видят его в каталоге", "Курс жарияланды", "Course published"),
            "archived" => L.T("Курс перенесён в архив", "Курс мұрағатқа жіберілді", "Course archived"),
            _ => L.T("Курс снова черновик", "Курс қайтадан жоба", "Course is a draft again"),
        };
        return RedirectToAction(nameof(Edit), new { id, tab = "publish" });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "admin")]
    public async Task<IActionResult> Author(int id, int? teacherId)
    {
        if (await studio.FindAsync(id, MyId, true) is not { } c) return NotFound();
        await studio.SetAuthorAsync(c, teacherId);
        return Ok("Автор курса изменён", "Курс авторы өзгертілді", "Author changed", nameof(Edit), new { id, tab = "publish" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? confirm)
    {
        if (await studio.FindAsync(id, MyId, IsAdmin) is not { } c) return NotFound();
        if (!string.Equals(confirm?.Trim(), c.Title, StringComparison.OrdinalIgnoreCase))
            return Fail("Чтобы удалить курс, введите его название точно.", "Курсты жою үшін атауын дәл енгізіңіз.", "Type the exact course title to delete it.", nameof(Edit), new { id, tab = "publish" });
        await studio.DeleteCourseAsync(id);
        TempData["Success"] = L.T($"Курс «{c.Title}» удалён", $"«{c.Title}» курсы жойылды", $"Course “{c.Title}” deleted");
        return RedirectToAction("Courses", IsAdmin ? "Admin" : "Teacher");
    }

    /// <summary>Read-only programme of any course (for colleagues' courses); the author and admins get an Edit button.</summary>
    public async Task<IActionResult> Open(int id)
    {
        var c = await db.Courses
            .Include(x => x.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
            .Include(x => x.Materials).AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id && (x.Status == "published" || IsAdmin || x.TeacherId == MyId));
        if (c == null) return NotFound();
        ViewData["CanEdit"] = IsAdmin || c.TeacherId == MyId;
        ViewData["Students"] = await db.Enrollments.CountAsync(e => e.CourseId == id);
        return View(c);
    }

    // ------------------------------------------------------------------ modules

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddModule(int id, string? title)
    {
        if (await studio.FindAsync(id, MyId, IsAdmin) is not { } c) return NotFound();
        await studio.AddModuleAsync(c, string.IsNullOrWhiteSpace(title) ? $"Модуль {c.Modules.Count + 1}" : title);
        return Ok("Модуль добавлен", "Модуль қосылды", "Module added", nameof(Edit), new { id, tab = "program" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameModule(int id, string? title, IFormCollection form)
    {
        if (await studio.FindModuleAsync(id, MyId, IsAdmin) is not { } m) return NotFound();
        m.I18n = I18n(form, ("title", "Title"));
        if (!string.IsNullOrWhiteSpace(title)) await studio.RenameModuleAsync(m, title);
        return Ok("Модуль переименован", "Модуль атауы өзгертілді", "Module renamed", nameof(Edit), new { id = m.CourseId, tab = "program" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveModule(int id, int dir)
    {
        if (await studio.FindModuleAsync(id, MyId, IsAdmin) is not { } m) return NotFound();
        await studio.MoveModuleAsync(m, dir);
        return RedirectToAction(nameof(Edit), new { id = m.CourseId, tab = "program" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteModule(int id)
    {
        if (await studio.FindModuleAsync(id, MyId, IsAdmin) is not { } m) return NotFound();
        await studio.DeleteModuleAsync(m);
        return Ok("Модуль удалён", "Модуль жойылды", "Module deleted", nameof(Edit), new { id = m.CourseId, tab = "program" });
    }

    // ------------------------------------------------------------------ lessons

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLesson(int id, string type, string? title)
    {
        if (await studio.FindModuleAsync(id, MyId, IsAdmin) is not { } m) return NotFound();
        var l = await studio.AddLessonAsync(m, type, title ?? "");
        return Ok("Урок добавлен — заполните его", "Сабақ қосылды — толтырыңыз", "Lesson added — fill it in", nameof(Lesson), new { id = l.Id });
    }

    public async Task<IActionResult> Lesson(int id, int? q)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l) return NotFound();
        ViewData["Modules"] = await db.Modules.Where(m => m.CourseId == l.Module.CourseId).OrderBy(m => m.Order).ToListAsync();
        ViewData["Test"] = l.Type == "test" ? await studio.TestOfAsync(id) : null;
        ViewData["Assignment"] = l.Type == "assignment" ? await studio.AssignmentOfAsync(id) : null;
        ViewData["EditQuestion"] = q;
        ViewData["Attempts"] = l.Type == "test" ? await db.TestAttempts.CountAsync(a => a.Test.LessonId == id) : 0;
        ViewData["Submissions"] = l.Type == "assignment" ? await db.Submissions.CountAsync(s => s.Assignment.LessonId == id) : 0;
        return View(l);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLesson(int id, string title, string? duration, string? body, string? videoUrl, int? moduleId, IFormCollection form)
    {
        foreach (var lang in ContentText.Translated)
            if (form[$"video_{lang}"].ToString() is { Length: > 0 } v && VideoLinks.Embed(v) == null)
                return Fail($"Ссылка на видео ({lang.ToUpperInvariant()}) не распознана — нужна ссылка YouTube.", $"Бейне сілтемесі ({lang.ToUpperInvariant()}) танылмады.", $"The {lang.ToUpperInvariant()} video link is not a YouTube link.", nameof(Lesson), new { id });
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l) return NotFound();
        if (string.IsNullOrWhiteSpace(title))
            return Fail("Название урока не может быть пустым.", "Сабақ атауы бос болмауы керек.", "The lesson title can't be empty.", nameof(Lesson), new { id });
        if (l.Type == "video" && !string.IsNullOrWhiteSpace(videoUrl) && VideoLinks.Embed(videoUrl) == null)
            return Fail("Ссылка на видео не распознана. Вставьте ссылку YouTube вида https://www.youtube.com/watch?v=…",
                "Бейне сілтемесі танылмады. YouTube сілтемесін қойыңыз.", "Video link not recognised. Paste a YouTube link.", nameof(Lesson), new { id });
        l.I18n = I18n(form, ("title", "Title"), ("body", "Body"), ("video", "VideoUrl"), ("duration", "Duration"));
        await studio.UpdateLessonAsync(l, new(title, duration ?? "", body ?? "", videoUrl, moduleId));
        return Ok("Урок сохранён", "Сабақ сақталды", "Lesson saved", nameof(Lesson), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveLesson(int id, int dir)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l) return NotFound();
        await studio.MoveLessonAsync(l, dir);
        return RedirectToAction(nameof(Edit), new { id = l.Module.CourseId, tab = "program" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLesson(int id)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l) return NotFound();
        var courseId = l.Module.CourseId;
        await studio.DeleteLessonAsync(l);
        return Ok("Урок удалён", "Сабақ жойылды", "Lesson deleted", nameof(Edit), new { id = courseId, tab = "program" });
    }

    // ------------------------------------------------------------------ quiz

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTest(int id, int minutes, int passScore, string difficulty)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l || await studio.TestOfAsync(id) is not { } t) return NotFound();
        await studio.UpdateTestAsync(l, t, new(minutes, passScore, difficulty));
        return Ok("Настройки теста сохранены", "Тест баптаулары сақталды", "Quiz settings saved", nameof(Lesson), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveQuestion(int id, int? qid, string text, string options, int correct, string? topic, string? code, string? explanation, IFormCollection form)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l || await studio.TestOfAsync(id) is not { } t) return NotFound();
        var question = new CourseStudio.QuestionForm(text ?? "", options ?? "", correct, topic, code, explanation);
        switch (CourseStudio.Check(question, out var opts))
        {
            case "text": return Fail("Введите текст вопроса.", "Сұрақ мәтінін енгізіңіз.", "Enter the question.", nameof(Lesson), new { id, q = qid });
            case "options": return Fail("Нужно от 2 до 6 вариантов ответа — каждый с новой строки.", "2–6 жауап нұсқасы керек — әрқайсысы жаңа жолдан.", "Give 2–6 options, one per line.", nameof(Lesson), new { id, q = qid });
            case "correct": return Fail("Номер правильного ответа должен совпадать с одним из вариантов.", "Дұрыс жауап нөмірі нұсқалардың біріне сәйкес келуі керек.", "The right answer number must match an option.", nameof(Lesson), new { id, q = qid });
        }
        // A translation keeps the options in the same order, so the right answer stays at the same position.
        foreach (var lang in ContentText.Translated)
            if (form[$"options_{lang}"].ToString() is { Length: > 0 } o
                && o.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Length != opts.Length)
                return Fail($"В переводе ({lang.ToUpperInvariant()}) должно быть столько же вариантов ответа, сколько в оригинале: {opts.Length}.",
                    $"Аудармада ({lang.ToUpperInvariant()}) жауап нұсқалары түпнұсқадағыдай болуы керек: {opts.Length}.",
                    $"The {lang.ToUpperInvariant()} translation needs the same number of options as the original: {opts.Length}.", nameof(Lesson), new { id, q = qid });
        await studio.SaveQuestionAsync(l, t, qid, question, opts,
            I18n(form, ("text", "Text"), ("options", "Options"), ("explanation", "Explanation"), ("topic", "Topic")));
        return Ok(qid == null ? "Вопрос добавлен" : "Вопрос сохранён", qid == null ? "Сұрақ қосылды" : "Сұрақ сақталды", qid == null ? "Question added" : "Question saved", nameof(Lesson), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuestion(int id, int qid)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l || await studio.TestOfAsync(id) is not { } t) return NotFound();
        await studio.DeleteQuestionAsync(l, t, qid);
        return Ok("Вопрос удалён", "Сұрақ жойылды", "Question deleted", nameof(Lesson), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveQuestion(int id, int qid, int dir)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l || await studio.TestOfAsync(id) is not { } t) return NotFound();
        await studio.MoveQuestionAsync(l, t, qid, dir);
        return RedirectToAction(nameof(Lesson), new { id });
    }

    // ------------------------------------------------------------------ assignment

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAssignment(int id, int maxScore, int xp, int? dueDays, string? formats, int maxMb)
    {
        if (await studio.FindLessonAsync(id, MyId, IsAdmin) is not { } l || await studio.AssignmentOfAsync(id) is not { } a) return NotFound();
        await studio.UpdateAssignmentAsync(l, a, new(maxScore, xp, dueDays, formats ?? "", maxMb));
        return Ok("Настройки задания сохранены", "Тапсырма баптаулары сақталды", "Assignment settings saved", nameof(Lesson), new { id });
    }

    // ------------------------------------------------------------------ materials

    public async Task<IActionResult> Material(int? id, int? courseId)
    {
        if (id is int mid)
        {
            if (await studio.FindMaterialAsync(mid, MyId, IsAdmin) is not { } m) return NotFound();
            return View(m);
        }
        if (courseId is not int cid || await studio.FindAsync(cid, MyId, IsAdmin) is not { } c) return NotFound();
        return View(new MaterialEntity { CourseId = c.Id, Course = c, Type = "article" });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(CourseStudio.MaxMaterialMb * 1024L * 1024 + 1_000_000)]
    public async Task<IActionResult> SaveMaterial(int? id, int courseId, string title, string type, string? meta, string? body, string? videoUrl, IFormFile? file, IFormCollection form)
    {
        MaterialEntity? m = null;
        if (id is int mid && (m = await studio.FindMaterialAsync(mid, MyId, IsAdmin)) == null) return NotFound();
        if (await studio.FindAsync(m?.CourseId ?? courseId, MyId, IsAdmin) is not { } c) return NotFound();
        if (!string.IsNullOrWhiteSpace(videoUrl) && VideoLinks.Embed(videoUrl) == null)
            return Fail("Ссылка на видео не распознана — нужна ссылка YouTube.", "Бейне сілтемесі танылмады.", "Not a YouTube link.", nameof(Material), new { id, courseId });

        var error = await studio.SaveMaterialAsync(c, m, new(title ?? "", type ?? "article", meta ?? "", body ?? "", videoUrl), file,
            I18n(form, ("title", "Title"), ("body", "Body"), ("video", "VideoUrl"), ("meta", "Meta")));
        return error switch
        {
            "title" => Fail("Введите название материала.", "Материал атауын енгізіңіз.", "Enter a title.", nameof(Material), new { id, courseId }),
            "type" => Fail("Этот формат файла нельзя загрузить.", "Бұл файл пішімін жүктеуге болмайды.", "This file type is not allowed.", nameof(Material), new { id, courseId }),
            "size" => Fail($"Файл больше {CourseStudio.MaxMaterialMb} МБ.", $"Файл {CourseStudio.MaxMaterialMb} МБ-тан үлкен.", $"File is larger than {CourseStudio.MaxMaterialMb} MB.", nameof(Material), new { id, courseId }),
            _ => Ok("Материал сохранён", "Материал сақталды", "Material saved", nameof(Edit), new { id = c.Id, tab = "materials" }),
        };
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMaterial(int id)
    {
        if (await studio.FindMaterialAsync(id, MyId, IsAdmin) is not { } m) return NotFound();
        var courseId = m.CourseId;
        await studio.DeleteMaterialAsync(m);
        return Ok("Материал удалён", "Материал жойылды", "Material deleted", nameof(Edit), new { id = courseId, tab = "materials" });
    }
}
