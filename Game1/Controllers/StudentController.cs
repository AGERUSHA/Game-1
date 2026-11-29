using System.Security.Claims;
using Game1.Data;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>Student area. Courses, lessons and materials come from SQL Server; the rest is still mock data (IEduDataService).</summary>
[Authorize(Roles = "student,admin")]
public class StudentController(IEduDataService data, CourseStore store, TestStore tests, AssignmentStore assignments,
    StudyStore study, Progression progression, AppDbContext db, LangService L, AiTutor ai, ContentText content, CourseLang courseLang,
    CalendarFeedTokens feeds) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public IActionResult Index() => RedirectToAction(nameof(Dashboard));

    public async Task<IActionResult> Dashboard()
    {
        await progression.SettleLeagueAsync();   // first visit after Monday 00:00 closes last week's league
        return View(data);
    }

    public IActionResult Courses() => View(data);

    public async Task<IActionResult> CourseDetails(int id = 1)
    {
        var course = data.GetCourse(id);
        if (course is null) return NotFound();
        await courseLang.EnsureAsync(id);   // first open pins the course to the language it is shown in now
        ViewData["Curriculum"] = data.GetCurriculum(id);
        return View(course);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int id)
    {
        if (!await store.EnrollAsync(MyId, id)) return NotFound();
        await courseLang.EnsureAsync(id);
        TempData["Success"] = L.T("Вы записались на курс — начинайте с первого урока!", "Курсқа жазылдыңыз — бірінші сабақтан бастаңыз!", "You're enrolled — start with the first lesson!");
        var first = data.GetCurriculum(id).SelectMany(m => m.Lessons).FirstOrDefault();
        return first != null ? RedirectToAction(nameof(Lesson), new { id = first.Id }) : RedirectToAction(nameof(CourseDetails), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RateCourse(int id, int stars)
    {
        await store.RateAsync(MyId, id, stars);
        TempData["Success"] = L.T("Спасибо за оценку!", "Бағаңызға рахмет!", "Thanks for rating!");
        return RedirectToAction(nameof(CourseDetails), new { id });
    }

    /// <summary>A lesson is open once the previous ones are done (completed lessons stay open for review).</summary>
    public async Task<IActionResult> Lesson(int id)
    {
        var page = data.GetLesson(id);
        if (page == null) return NotFound();
        if (!page.Course.Enrolled)
        {
            TempData["Error"] = L.T("Сначала запишитесь на курс.", "Алдымен курсқа жазылыңыз.", "Enroll in the course first.");
            return RedirectToAction(nameof(CourseDetails), new { id = page.Course.Id });
        }
        if (page.Lesson.Status == "locked")
        {
            TempData["Error"] = L.T("Сначала пройдите предыдущие уроки.", "Алдымен алдыңғы сабақтарды өтіңіз.", "Finish the previous lessons first.");
            return RedirectToAction(nameof(CourseDetails), new { id = page.Course.Id });
        }
        await store.TouchAsync(MyId, page.Course.Id);
        return View(page);
    }

    /// <summary>
    /// Switches the content language of one course (the interface language stays as it is).
    /// Signed in → CourseLanguages; a visitor → the edu_course_lang cookie. fetch gets JSON, a form a redirect.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, AllowAnonymous]
    public async Task<IActionResult> CourseLanguage(int courseId, string? locale, string? returnUrl)
    {
        var ok = CourseLang.IsLocale(locale) && data.GetCourse(courseId) != null && courseLang.Has(courseId, locale!);
        if (ok) await courseLang.SetAsync(courseId, locale!);
        if (Request.Headers.Accept.ToString().Contains("application/json"))
            return ok ? Json(new { ok = true, locale }) : BadRequest(new { ok = false });
        if (!ok) TempData["Error"] = L.T("Этот язык для курса пока недоступен.", "Бұл тіл курс үшін әзірге қолжетімсіз.", "This language is not available for the course yet.");
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(CourseDetails), new { id = courseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteLesson(int id)
    {
        var page = data.GetLesson(id);
        if (page == null) return NotFound();
        if (!page.Course.Enrolled || page.Lesson.Status == "locked") return RedirectToAction(nameof(CourseDetails), new { id = page.Course.Id });
        if (page.TestId != null || page.AssignmentId != null) return RedirectToAction(nameof(Lesson), new { id });   // pass the test / hand in the work

        await store.CompleteLessonAsync(MyId, id, page.Course.Id);
        if (page.NextId is int next) return RedirectToAction(nameof(Lesson), new { id = next });
        TempData["Success"] = L.T("Курс пройден! 🎉 Все уроки завершены.", "Курс аяқталды! 🎉 Барлық сабақ өтілді.", "Course completed! 🎉 All lessons done.");
        return RedirectToAction(nameof(CourseDetails), new { id = page.Course.Id });
    }

    public IActionResult Materials() => View(data.GetMaterials());

    public async Task<IActionResult> Material(int id)
    {
        var page = data.GetMaterial(id);
        if (page == null) return NotFound();
        await store.MarkViewedAsync(MyId, id);
        return View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMaterial(int id, string? returnUrl)
    {
        if (data.GetMaterial(id) == null) return NotFound();
        var saved = await store.ToggleSavedAsync(MyId, id);
        TempData["Success"] = saved
            ? L.T("Сохранено в закладки", "Бетбелгілерге сақталды", "Saved to bookmarks")
            : L.T("Убрано из закладок", "Бетбелгілерден алынды", "Removed from bookmarks");
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Materials));
    }

    public IActionResult Tests() => View(data.GetTests());

    /// <summary>Opens (or resumes) an attempt. The page gets the questions without the right answers.</summary>
    public async Task<IActionResult> TakeTest(int id)
    {
        var test = await db.Tests.FindAsync(id);
        var item = data.GetTest(id);
        if (test == null || item == null || data.GetCourse(test.CourseId) is not { Enrolled: true }) return NotFound();
        if (item.Status == "locked")
        {
            TempData["Error"] = L.T("Тест откроется после предыдущих уроков курса.", "Тест курстың алдыңғы сабақтарынан кейін ашылады.", "The test opens after the earlier lessons of the course.");
            return RedirectToAction(nameof(Tests));
        }
        var attempt = await tests.StartOrResumeAsync(MyId, test);
        var view = data.GetAttempt(attempt.Id)!;
        ViewData["Test"] = item;
        ViewData["AttemptId"] = attempt.Id;
        ViewData["Answers"] = view.Answers;
        ViewData["SecondsLeft"] = Math.Max(0, test.Minutes * 60 - (int)(DateTime.UtcNow - attempt.StartedAt).TotalSeconds);
        return View(view.Questions);
    }

    /// <summary>One answer (fetch from TakeTest). The first choice is final; the reply reveals the right option.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Answer(int attemptId, int index, int option)
    {
        var r = await tests.AnswerAsync(MyId, attemptId, index, option);
        var courseId = await db.TestAttempts.Where(a => a.Id == attemptId).Select(a => a.Test.CourseId).FirstOrDefaultAsync();
        return r.Error == null ? Json(new { ok = r.Ok, correct = r.Correct, explanation = content.XN(r.Explanation, courseLang.For(courseId)) })
                               : Json(new { error = r.Error });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FinishTest(int attemptId)
    {
        var a = await db.TestAttempts.Include(x => x.Test).FirstOrDefaultAsync(x => x.Id == attemptId && x.UserId == MyId);
        if (a == null) return NotFound();
        await tests.FinishAsync(a, a.Test);
        return RedirectToAction(nameof(TestResult), new { id = a.Id });
    }

    /// <summary>Result + per-question review of one of the student's own attempts.</summary>
    public IActionResult TestResult(int id)
    {
        var a = data.GetAttempt(id);
        if (a == null) return NotFound();
        if (!a.Finished) return RedirectToAction(nameof(TakeTest), new { id = a.Test.Id });
        ViewData["Test"] = a.Test;
        ViewData["Answers"] = a.Answers;
        ViewData["Seconds"] = a.Seconds;
        ViewData["AttemptId"] = a.Id;
        return View(a.Questions);
    }

    public IActionResult Assignments() => View(data.GetAssignments());

    public IActionResult Assignment(int id)
    {
        var a = data.GetAssignment(id);
        return a is null ? NotFound() : View(a);
    }

    /// <summary>Upload of the work (files + comment). Up to 10 files of the assignment's size limit.</summary>
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(300_000_000), RequestFormLimits(MultipartBodyLengthLimit = 300_000_000)]
    public async Task<IActionResult> SubmitAssignment(int id, string? comment, List<IFormFile> files)
    {
        var a = await db.Assignments.FindAsync(id);
        var enrolledAt = await db.Enrollments.Where(e => e.UserId == MyId && e.CourseId == (a == null ? 0 : a.CourseId)).Select(e => (DateTime?)e.EnrolledAt).FirstOrDefaultAsync();
        if (a == null || enrolledAt == null) return NotFound();

        var r = await assignments.SubmitAsync(MyId, a, comment, files, SqlEduDataService.AssignmentDue(a, enrolledAt));
        if (r.Ok)
            TempData["Success"] = L.T("Работа отправлена на проверку", "Жұмыс тексеруге жіберілді", "Work submitted for review");
        else
            TempData["Error"] = r.Error switch
            {
                "no-files" => L.T("Прикрепите хотя бы один файл.", "Кемінде бір файл тіркеңіз.", "Attach at least one file."),
                "too-many" => L.T($"Не больше {AssignmentStore.MaxFiles} файлов.", $"{AssignmentStore.MaxFiles} файлдан аспауы керек.", $"At most {AssignmentStore.MaxFiles} files."),
                "bad-type" => L.T("Неподдерживаемый формат файла.", "Файл пішіміне қолдау көрсетілмейді.", "Unsupported file format."),
                "too-big" => L.T($"Файл больше {a.MaxMb} MB.", $"Файл {a.MaxMb} MB-тан үлкен.", $"A file is larger than {a.MaxMb} MB."),
                "empty" => L.T("Пустой файл.", "Бос файл.", "Empty file."),
                _ => L.T("Работа уже отправлена — изменить её можно, только если преподаватель вернёт её на доработку.", "Жұмыс жіберілген — оқытушы қайтарса ғана өзгертуге болады.", "Already submitted — you can change it only if the teacher returns it."),
            };
        return RedirectToAction(nameof(Assignment), new { id });
    }

    /// <summary>Download of a file from the student's own submission.</summary>
    public async Task<IActionResult> SubmissionFile(int id)
    {
        var f = await db.SubmissionFiles.Include(x => x.Submission).FirstOrDefaultAsync(x => x.Id == id && x.Submission.UserId == MyId);
        if (f == null || !System.IO.File.Exists(assignments.PathOf(f))) return NotFound();
        return PhysicalFile(assignments.PathOf(f), "application/octet-stream", f.FileName);
    }

    /// <summary>Tutor chat: the last 40 messages of the student's conversation.</summary>
    public async Task<IActionResult> Ai()
    {
        ViewData["History"] = (await db.AiMessages.Where(m => m.UserId == MyId).OrderByDescending(m => m.CreatedAt).Take(40).ToListAsync())
            .OrderBy(m => m.CreatedAt).ToList();
        ViewData["AiOn"] = ai.IsConfigured;
        return View(data);
    }

    /// <summary>Mistakes of one finished attempt (the latest by default) and a personal AI analysis on request.</summary>
    public async Task<IActionResult> AiAnalysis(int? id)
    {
        var recent = await db.TestAttempts.Where(a => a.UserId == MyId && a.FinishedAt != null)
            .OrderByDescending(a => a.FinishedAt).Take(8)
            .Select(a => new { a.Id, a.Test.Title, a.Test.CourseId, a.Score, a.FinishedAt }).ToListAsync();
        ViewData["Recent"] = recent.Select(a => (a.Id, courseLang.X(a.CourseId, a.Title), a.Score, a.FinishedAt!.Value)).ToList();
        ViewData["AiOn"] = ai.IsConfigured;
        var attemptId = id ?? recent.FirstOrDefault()?.Id;
        var attempt = attemptId is int aid ? data.GetAttempt(aid) : null;
        if (attempt is { Finished: false }) attempt = null;
        return View(attempt);
    }

    public IActionResult Xp() => View(data);

    /// <summary>Printable certificate for a course whose every lesson is done.</summary>
    public IActionResult Certificate(int id)
    {
        var total = db.Lessons.Count(l => l.Module.CourseId == id);
        var done = db.LessonCompletions.Where(c => c.UserId == MyId && c.Lesson.Module.CourseId == id);
        var course = db.Courses.FirstOrDefault(c => c.Id == id);
        if (course == null || total == 0 || done.Count() < total) return NotFound();
        var me = db.Users.First(u => u.Id == MyId);
        ViewData["Name"] = $"{me.FirstName} {me.LastName}".Trim();
        ViewData["Date"] = done.Max(c => c.CompletedAt).ToLocalTime();
        ViewData["Number"] = $"EDU-{id:D3}-{MyId:D5}";
        ViewData["Lessons"] = total;
        ViewData["CourseTitle"] = courseLang.X(id, course.Title);
        ViewData["Level"] = courseLang.X(id, course.Level);
        return View(course);
    }

    public async Task<IActionResult> League()
    {
        if (!PlatformSettings.Current.ShowLeague) return RedirectToAction(nameof(Dashboard));   // hidden in Admin → Settings
        await progression.SettleLeagueAsync();
        ViewData["Tier"] = (await progression.TiersAsync()).GetValueOrDefault(MyId);
        return View(data);
    }

    public IActionResult Achievements() => View(data.GetAchievements());

    public IActionResult Progress()
    {
        ViewData["FocusMinutes"] = db.FocusSessions.Where(f => f.UserId == MyId).Sum(f => (int?)f.Minutes) ?? 0;
        return View(data);
    }

    public IActionResult Flashcards(int deck = 0)
    {
        var decks = data.GetDecks();
        var current = decks.FirstOrDefault(d => d.Id == deck) ?? decks.OrderByDescending(d => d.Due).FirstOrDefault();
        ViewData["Decks"] = decks;
        ViewData["Cards"] = current == null ? new List<Game1.Models.Flashcard>() : data.GetFlashcards(current.Id);
        return View(current);
    }

    /// <summary>One rating from the review screen (fetch). Moves the card between Leitner boxes and pays XP once a day per card.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewCard(int id, string grade) =>
        await study.ReviewAsync(MyId, id, grade) is int xp ? Json(new { ok = true, xp }) : Json(new { ok = false, xp = 0 });

    private string MyDeckTitle => L.T("Мои карточки", "Менің карточкаларым", "My cards");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCard(string? front, string? back, string? topic)
    {
        if (string.IsNullOrWhiteSpace(front) || string.IsNullOrWhiteSpace(back))
        {
            TempData["Error"] = L.T("Заполните вопрос и ответ.", "Сұрақ пен жауапты толтырыңыз.", "Fill in both the question and the answer.");
            return RedirectToAction(nameof(Flashcards));
        }
        await study.AddCardAsync(MyId, MyDeckTitle, front, back, topic ?? "");
        var deck = await study.PersonalDeckAsync(MyId, MyDeckTitle);
        TempData["Success"] = L.T("Карточка добавлена в «Мои карточки»", "Карточка «Менің карточкаларыма» қосылды", "Card added to “My cards”");
        return RedirectToAction(nameof(Flashcards), new { deck = deck.Id });
    }

    /// <summary>A missed test question becomes a card of the student's own deck.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCardFromQuestion(int attemptId, int index)
    {
        var a = data.GetAttempt(attemptId);
        if (a == null || index < 0 || index >= a.Questions.Count) return NotFound();
        var q = a.Questions[index];
        await study.AddCardAsync(MyId, MyDeckTitle, q.Text, $"{q.Options[q.Correct]}" + (q.Explanation != null ? $"\n\n{q.Explanation}" : ""), q.Topic, q.Code);
        TempData["Success"] = L.T("Вопрос добавлен в «Мои карточки»", "Сұрақ «Менің карточкаларыма» қосылды", "Question added to “My cards”");
        return RedirectToAction(nameof(TestResult), new { id = attemptId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCard(int id, int deck)
    {
        await study.DeleteCardAsync(MyId, id);
        return RedirectToAction(nameof(Flashcards), new { deck });
    }

    public IActionResult Focus()
    {
        var from = Progression.DayStartUtc(Progression.WeekStart);
        ViewData["Sessions"] = db.FocusSessions.Where(f => f.UserId == MyId && f.CreatedAt >= from).OrderByDescending(f => f.CreatedAt).ToList();
        return View(data);
    }

    /// <summary>The Pomodoro timer finished a focus block (fetch from fun.js).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FocusDone(int minutes, string? task)
    {
        var xp = await study.LogFocusAsync(MyId, minutes, task);
        return Json(new { ok = xp != null, xp = xp ?? 0 });
    }

    /// <summary>Month view; m = month offset from the current one.</summary>
    public IActionResult Calendar(int m = 0)
    {
        var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(Math.Clamp(m, -12, 12));
        ViewData["Month"] = month;
        ViewData["Offset"] = m;
        var me = db.Users.Find(MyId)!;
        ViewData["FeedUrl"] = Url.Action(nameof(Feed), "Student", new { t = feeds.Create(me) }, Request.Scheme);
        return View(data.GetCalendar(month.Year, month.Month));
    }

    /// <summary>All upcoming deadlines as an .ics file — imports into Google / Outlook / Apple calendars.</summary>
    public IActionResult CalendarIcs() => File(System.Text.Encoding.UTF8.GetBytes(BuildIcs(MyId)), "text/calendar", "eduai-deadlines.ics");

    /// <summary>
    /// Subscription feed: calendar apps fetch it by themselves every few hours, without a sign-in, so the link
    /// carries a secret token instead (Services/CalendarFeedTokens). New deadlines appear in the calendar on their own.
    /// </summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Feed(string? t)
    {
        if (feeds.Read(t) is not { } tok) return NotFound();
        var user = await db.Users.FindAsync(tok.UserId);
        if (user is not { Status: "active", Role: "student" or "admin" } || user.SessionVersion != tok.Version) return NotFound();
        // The data service reads the current user from the request — act as the link's owner for this one response.
        HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role)], "feed"));
        return Content(BuildIcs(user.Id), "text/calendar; charset=utf-8");
    }

    private string BuildIcs(int userId)
    {
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");
        var sb = new System.Text.StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//EDU AI//Deadlines//RU\r\nCALSCALE:GREGORIAN\r\n");
        sb.Append($"X-WR-CALNAME:{Esc(PlatformSettings.Current.PlatformName)}\r\nREFRESH-INTERVAL;VALUE=DURATION:PT6H\r\nX-PUBLISHED-TTL:PT6H\r\n");
        var today = DateTime.Today;
        for (var i = 0; i < 6; i++)
        {
            var month = new DateTime(today.Year, today.Month, 1).AddMonths(i);
            foreach (var e in data.GetCalendar(month.Year, month.Month))
            {
                var at = new DateTime(month.Year, month.Month, e.Day).Add(TimeSpan.Parse(e.Time)).ToUniversalTime();
                sb.Append($"BEGIN:VEVENT\r\nUID:edu-{e.Href?.Split('/').Last()}-{userId}@eduai\r\nDTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}\r\n");
                sb.Append($"DTSTART:{at:yyyyMMddTHHmmssZ}\r\nDTEND:{at:yyyyMMddTHHmmssZ}\r\nSUMMARY:{Esc(e.Title)}\r\nDESCRIPTION:{Esc(e.Course)}\r\n");
                if (e.Href != null) sb.Append($"URL:{Request.Scheme}://{Request.Host}{e.Href}\r\n");
                sb.Append("BEGIN:VALARM\r\nTRIGGER:-P1D\r\nACTION:DISPLAY\r\nDESCRIPTION:Deadline\r\nEND:VALARM\r\nEND:VEVENT\r\n");
            }
        }
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }

    public async Task<IActionResult> Quests()
    {
        await progression.CheckQuestsAsync(MyId);
        ViewData["Balance"] = (await progression.SnapshotAsync(MyId)).Balance;
        return View(data);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Buy(string key)
    {
        var error = await progression.BuyAsync(MyId, key);
        if (error == null) TempData["Success"] = L.T("Покупка совершена!", "Сатып алынды!", "Purchased!");
        else TempData["Error"] = error switch
        {
            "balance" => L.T("Не хватает XP.", "XP жетпейді.", "Not enough XP."),
            "owned" => L.T("Уже куплено.", "Сатып алынған.", "Already owned."),
            "active" => L.T("Бустер уже действует.", "Бустер әлі жұмыс істеп тұр.", "The booster is already active."),
            _ => L.T("Такого товара нет.", "Мұндай тауар жоқ.", "No such item."),
        };
        return RedirectToAction(nameof(Quests), null, "shop");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Equip(string key)
    {
        await progression.EquipAsync(MyId, key);
        return RedirectToAction(nameof(Quests), null, "shop");
    }
}
