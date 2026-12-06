using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Course studio: authoring of courses, modules, lessons, quizzes, assignments and materials.
/// A teacher may change only courses they own; an admin may change any course.
/// Every change stamps the course's EditedAt, so a demo course edited here is no longer reset by CourseSeed.
/// </summary>
public class CourseStudio(AppDbContext db, AssignmentStore assignments, Notifier notifier, IWebHostEnvironment env, ContentText content)
{
    public static readonly string[] Covers = ["violet", "indigo", "fuchsia", "blue", "plum", "deep"];
    public static readonly string[] Icons = ["book-open", "server", "database", "braces", "bar-chart-3", "pen-tool", "git-branch", "brain-circuit", "languages", "shield", "globe", "cpu", "code-2", "smartphone", "calculator", "flask-conical"];
    public static readonly string[] Levels = ["Начальный", "Средний", "Продвинутый"];
    public static readonly string[] LessonTypes = ["video", "article", "test", "assignment"];
    public const int MaxMaterialMb = 25;
    private static readonly string[] MaterialExtensions = [".pdf", ".pptx", ".docx", ".xlsx", ".zip", ".png", ".jpg", ".ipynb", ".sql", ".txt"];

    // ------------------------------------------------------------------ access

    public IQueryable<CourseEntity> Editable(int userId, bool admin) =>
        db.Courses.Where(c => admin || c.TeacherId == userId);

    public Task<CourseEntity?> FindAsync(int courseId, int userId, bool admin) =>
        Editable(userId, admin)
            .Include(c => c.Modules.OrderBy(m => m.Order)).ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
            .Include(c => c.Materials)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == courseId);

    public Task<LessonEntity?> FindLessonAsync(int lessonId, int userId, bool admin) =>
        db.Lessons.Include(l => l.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.Id == lessonId && (admin || l.Module.Course.TeacherId == userId));

    public Task<ModuleEntity?> FindModuleAsync(int moduleId, int userId, bool admin) =>
        db.Modules.Include(m => m.Course).Include(m => m.Lessons)
            .FirstOrDefaultAsync(m => m.Id == moduleId && (admin || m.Course.TeacherId == userId));

    public Task<MaterialEntity?> FindMaterialAsync(int materialId, int userId, bool admin) =>
        db.Materials.Include(m => m.Course)
            .FirstOrDefaultAsync(m => m.Id == materialId && (admin || m.Course.TeacherId == userId));

    public Task<TestEntity?> TestOfAsync(int lessonId) =>
        db.Tests.Include(t => t.Questions.OrderBy(q => q.Order)).FirstOrDefaultAsync(t => t.LessonId == lessonId);

    public Task<AssignmentEntity?> AssignmentOfAsync(int lessonId) =>
        db.Assignments.FirstOrDefaultAsync(a => a.LessonId == lessonId);

    private async Task SaveAsync(CourseEntity c)
    {
        c.EditedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        content.Invalidate();   // translations are looked up by text, which may just have changed
    }

    /// <summary>Course cards for the teacher / admin lists: lessons, students, rating and average completion.</summary>
    public async Task<List<Course>> CardsAsync(IQueryable<CourseEntity> courses)
    {
        var rows = await courses.OrderByDescending(c => c.EditedAt ?? c.CreatedAt).Select(c => new
        {
            c,
            Lessons = c.Modules.SelectMany(m => m.Lessons).Count(),
            Students = db.Enrollments.Count(e => e.CourseId == c.Id),
            Rating = db.Enrollments.Where(e => e.CourseId == c.Id && e.Rating != null).Average(e => (double?)e.Rating),
            Done = db.LessonCompletions.Count(x => x.Lesson.Module.CourseId == c.Id),
        }).ToListAsync();
        return rows.Select(r => new Course(
            r.c.Id, r.c.Title, r.c.Subtitle, r.c.Category, r.c.Description, r.c.TeacherName,
            r.Lessons, 0, Math.Round(r.Rating ?? 0, 1), r.Students, r.c.Cover, r.c.Icon, $"{r.c.Hours} ч", r.c.Level, r.c.Status,
            Completion: r.Students == 0 || r.Lessons == 0 ? 0 : Math.Min(100, r.Done * 100 / (r.Students * r.Lessons)))).ToList();
    }

    // ------------------------------------------------------------------ course

    public record CourseInfo(string Title, string Subtitle, string Category, string Description, string Outcomes,
        string Cover, string Icon, string Level, int Hours);

    /// <param name="i18n">Kazakh / English texts of the course (see ContentText.Write).</param>
    public async Task<CourseEntity> CreateAsync(CourseInfo info, int authorId, string authorName, string? i18n = null)
    {
        var c = new CourseEntity { TeacherId = authorId, TeacherName = authorName, Status = "draft", I18n = i18n };
        Apply(c, info);
        c.Modules.Add(new ModuleEntity { Title = "Модуль 1", Order = 0 });
        db.Courses.Add(c);
        await SaveAsync(c);
        return c;
    }

    public Task UpdateInfoAsync(CourseEntity c, CourseInfo info)
    {
        Apply(c, info);
        return SaveAsync(c);
    }

    private static void Apply(CourseEntity c, CourseInfo i)
    {
        c.Title = Clip(i.Title, 200); c.Subtitle = Clip(i.Subtitle, 200); c.Category = Clip(i.Category, 100);
        c.Description = Clip(i.Description, 2000); c.Outcomes = Clip(i.Outcomes.Replace("\r", ""), 2000);
        c.Cover = Covers.Contains(i.Cover) ? i.Cover : "violet";
        c.Icon = Icons.Contains(i.Icon) ? i.Icon : "book-open";
        c.Level = Clip(i.Level, 50); c.Hours = Math.Clamp(i.Hours, 0, 500);
    }

    /// <summary>
    /// Status change. Author: draft → review (submit), review → draft (withdraw), published → draft (unpublish).
    /// Admin: any status, and publishing / rejecting notifies the author.
    /// </summary>
    public async Task<bool> SetStatusAsync(CourseEntity c, string status, bool admin, string? reason = null)
    {
        var allowed = admin
            ? status is "draft" or "review" or "published" or "archived"
            : (c.Status, status) is ("draft", "review") or ("review", "draft") or ("published", "draft");
        if (!allowed) return false;

        var wasReview = c.Status == "review";
        c.Status = status;
        if (status == "review") c.ReviewNote = null;
        if (admin && status == "draft" && !string.IsNullOrWhiteSpace(reason)) c.ReviewNote = Clip(reason, 1000);
        await SaveAsync(c);

        if (admin && c.TeacherId is int author && (status == "published" || (wasReview && status == "draft")))
            await notifier.NotifyAsync(author, "course_review",
                new { title = c.Title, ok = status == "published", reason = status == "published" ? "" : c.ReviewNote ?? "" },
                $"/Studio/Edit/{c.Id}");
        return true;
    }

    public async Task SetAuthorAsync(CourseEntity c, int? teacherId)
    {
        var name = teacherId == null ? null
            : await db.Users.Where(u => u.Id == teacherId && (u.Role == "teacher" || u.Role == "admin"))
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync();
        if (teacherId != null && name == null) return;
        c.TeacherId = teacherId;
        if (name != null) c.TeacherName = name;
        await SaveAsync(c);
    }

    /// <summary>Deletes the course with everything in it, including students' attempts, submissions and their files.</summary>
    public async Task DeleteCourseAsync(int courseId)
    {
        await DeleteTestsAsync(db.Tests.Where(t => t.CourseId == courseId));
        await DeleteAssignmentsAsync(db.Assignments.Where(a => a.CourseId == courseId));
        await db.LessonCompletions.Where(x => x.Lesson.Module.CourseId == courseId).ExecuteDeleteAsync();
        await db.MaterialMarks.Where(m => m.Material.CourseId == courseId).ExecuteDeleteAsync();
        await db.Enrollments.Where(e => e.CourseId == courseId).ExecuteDeleteAsync();
        await db.CourseInvites.Where(i => i.CourseId == courseId).ExecuteDeleteAsync();
        await db.KittenKnowledges.Where(k => k.CourseId == courseId).ExecuteDeleteAsync();
        await db.Tournaments.Where(t => t.CourseId == courseId).ExecuteDeleteAsync();   // entries and matches cascade
        await db.TeachSessions.Where(t => t.CourseId == courseId).ExecuteDeleteAsync();   // turns cascade
        await db.CourseInviteLinks.Where(l => l.CourseId == courseId).ExecuteDeleteAsync();
        await db.CourseSections.Where(x => x.CourseId == courseId).ExecuteDeleteAsync();   // teachers, groups, deadlines cascade
        await db.CourseLanguages.Where(x => x.CourseId == courseId).ExecuteDeleteAsync();
        await db.Courses.Where(c => c.Id == courseId).ExecuteDeleteAsync();   // modules, lessons, materials, decks cascade
    }

    private async Task DeleteTestsAsync(IQueryable<TestEntity> tests)
    {
        await db.TestAttempts.Where(a => tests.Any(t => t.Id == a.TestId)).ExecuteDeleteAsync();
        await tests.ExecuteDeleteAsync();   // questions cascade
    }

    private async Task DeleteAssignmentsAsync(IQueryable<AssignmentEntity> list)
    {
        var subs = db.Submissions.Where(s => list.Any(a => a.Id == s.AssignmentId));
        assignments.DeleteFolders(await subs.Select(s => s.Id).ToListAsync());
        await subs.ExecuteDeleteAsync();   // files cascade
        await db.SectionDeadlines.Where(d => list.Any(a => a.Id == d.AssignmentId)).ExecuteDeleteAsync();
        await db.DeadlineExtensions.Where(d => list.Any(a => a.Id == d.AssignmentId)).ExecuteDeleteAsync();
        await list.ExecuteDeleteAsync();
    }

    // ------------------------------------------------------------------ modules

    public async Task AddModuleAsync(CourseEntity c, string title)
    {
        var order = await db.Modules.Where(m => m.CourseId == c.Id).Select(m => (int?)m.Order).MaxAsync() ?? -1;
        db.Modules.Add(new ModuleEntity { CourseId = c.Id, Title = Clip(title, 200), Order = order + 1 });
        await SaveAsync(c);
    }

    public Task RenameModuleAsync(ModuleEntity m, string title)
    {
        m.Title = Clip(title, 200);
        return SaveAsync(m.Course);
    }

    public async Task MoveModuleAsync(ModuleEntity m, int dir)
    {
        var list = await db.Modules.Where(x => x.CourseId == m.CourseId).OrderBy(x => x.Order).ToListAsync();
        Swap(list, list.FindIndex(x => x.Id == m.Id), dir, (x, i) => x.Order = i);
        await SaveAsync(m.Course);
    }

    public async Task DeleteModuleAsync(ModuleEntity m)
    {
        foreach (var l in m.Lessons.ToList()) await DeleteLessonContentAsync(l.Id);
        db.Modules.Remove(m);   // lessons cascade
        await SaveAsync(m.Course);
    }

    // ------------------------------------------------------------------ lessons

    public async Task<LessonEntity> AddLessonAsync(ModuleEntity m, string type, string title)
    {
        type = LessonTypes.Contains(type) ? type : "article";
        var order = m.Lessons.Count == 0 ? 0 : m.Lessons.Max(l => l.Order) + 1;
        var lesson = new LessonEntity
        {
            ModuleId = m.Id, Type = type, Order = order,
            Title = Clip(string.IsNullOrWhiteSpace(title) ? DefaultTitle(type) : title, 200),
            Duration = type switch { "video" => "10:00", "test" => "0 вопр.", "assignment" => "1 ч", _ => "5 мин" },
            Body = type == "test" ? "Проверьте себя: ответьте на вопросы по урокам модуля. Тест засчитывается при результате от 70% — тогда урок отмечается пройденным." : "",
        };
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();

        if (type == "test")
            db.Tests.Add(new TestEntity { CourseId = m.CourseId, LessonId = lesson.Id, Title = lesson.Title });
        else if (type == "assignment")
            db.Assignments.Add(new AssignmentEntity { CourseId = m.CourseId, LessonId = lesson.Id, Title = lesson.Title, DueDays = 7,
                Formats = ".zip,.pdf,.docx,.sql,.php,.js,.py,.ipynb,.fig,.png" });
        await SaveAsync(m.Course);
        return lesson;
    }

    private static string DefaultTitle(string type) => type switch
    {
        "video" => "Новый видеоурок", "test" => "Тест по модулю", "assignment" => "Практическое задание", _ => "Новая статья",
    };

    public record LessonForm(string Title, string Duration, string Body, string? VideoUrl, int? ModuleId);

    public async Task UpdateLessonAsync(LessonEntity l, LessonForm f)
    {
        l.Title = Clip(f.Title, 200);
        l.Body = f.Body.Replace("\r", "");
        if (l.Type != "test") l.Duration = Clip(f.Duration, 30);
        l.VideoUrl = l.Type == "video" && !string.IsNullOrWhiteSpace(f.VideoUrl) ? Clip(f.VideoUrl.Trim(), 500) : null;

        // Moving to another module of the same course goes to its end.
        if (f.ModuleId is int mid && mid != l.ModuleId
            && await db.Modules.AnyAsync(m => m.Id == mid && m.CourseId == l.Module.CourseId))
        {
            l.Order = (await db.Lessons.Where(x => x.ModuleId == mid).Select(x => (int?)x.Order).MaxAsync() ?? -1) + 1;
            l.ModuleId = mid;
        }

        if (await db.Tests.FirstOrDefaultAsync(t => t.LessonId == l.Id) is { } test) test.Title = l.Title;
        if (await db.Assignments.FirstOrDefaultAsync(a => a.LessonId == l.Id) is { } asg) { asg.Title = l.Title; asg.Description = Clip(l.Body, 4000); }
        await SaveAsync(l.Module.Course);
    }

    public async Task MoveLessonAsync(LessonEntity l, int dir)
    {
        var list = await db.Lessons.Where(x => x.ModuleId == l.ModuleId).OrderBy(x => x.Order).ToListAsync();
        Swap(list, list.FindIndex(x => x.Id == l.Id), dir, (x, i) => x.Order = i);
        await SaveAsync(l.Module.Course);
    }

    public async Task DeleteLessonAsync(LessonEntity l)
    {
        await DeleteLessonContentAsync(l.Id);
        db.Lessons.Remove(l);
        await SaveAsync(l.Module.Course);
    }

    /// <summary>Progress, quiz with attempts and assignment with submissions of a lesson.</summary>
    private async Task DeleteLessonContentAsync(int lessonId)
    {
        await db.LessonCompletions.Where(c => c.LessonId == lessonId).ExecuteDeleteAsync();
        await DeleteTestsAsync(db.Tests.Where(t => t.LessonId == lessonId));
        await DeleteAssignmentsAsync(db.Assignments.Where(a => a.LessonId == lessonId));
    }

    // ------------------------------------------------------------------ quiz

    public record TestSettings(int Minutes, int PassScore, string Difficulty);

    public async Task UpdateTestAsync(LessonEntity l, TestEntity t, TestSettings s)
    {
        t.Minutes = Math.Clamp(s.Minutes, 1, 180);
        t.PassScore = Math.Clamp(s.PassScore, 1, 100);
        t.Difficulty = s.Difficulty is "easy" or "medium" or "hard" ? s.Difficulty : "medium";
        await SaveAsync(l.Module.Course);
    }

    public record QuestionForm(string Text, string Options, int Correct, string? Topic, string? Code, string? Explanation);

    /// <summary>Validates a question; returns an error key or null. Options: one per line, 2–6, the right one by 1-based number.</summary>
    public static string? Check(QuestionForm f, out string[] options)
    {
        options = f.Options.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (string.IsNullOrWhiteSpace(f.Text)) return "text";
        if (options.Length is < 2 or > 6) return "options";
        if (f.Correct < 1 || f.Correct > options.Length) return "correct";
        return null;
    }

    public async Task SaveQuestionAsync(LessonEntity l, TestEntity t, int? questionId, QuestionForm f, string[] options, string? i18n = null)
    {
        var q = questionId is int id ? t.Questions.FirstOrDefault(x => x.Id == id) : null;
        if (q == null)
        {
            q = new QuestionEntity { Order = t.Questions.Count == 0 ? 0 : t.Questions.Max(x => x.Order) + 1 };
            t.Questions.Add(q);
        }
        q.Text = Clip(f.Text.Trim(), 1000);
        q.I18n = i18n;
        q.Options = Clip(string.Join('\n', options), 2000);
        q.Correct = f.Correct - 1;
        q.Topic = Clip(f.Topic ?? "", 100);
        q.Code = string.IsNullOrWhiteSpace(f.Code) ? null : Clip(f.Code.Replace("\r", ""), 2000);
        q.Explanation = string.IsNullOrWhiteSpace(f.Explanation) ? null : Clip(f.Explanation.Trim(), 2000);
        l.Duration = $"{t.Questions.Count} вопр.";
        await SaveAsync(l.Module.Course);
    }

    public async Task DeleteQuestionAsync(LessonEntity l, TestEntity t, int questionId)
    {
        if (t.Questions.FirstOrDefault(q => q.Id == questionId) is not { } q) return;
        // Answers are stored by position, so old attempts would point at the wrong questions.
        await db.TestAttempts.Where(a => a.TestId == t.Id && a.FinishedAt == null).ExecuteDeleteAsync();
        t.Questions.Remove(q);
        db.Questions.Remove(q);
        var i = 0;
        foreach (var x in t.Questions.OrderBy(x => x.Order)) x.Order = i++;
        l.Duration = $"{t.Questions.Count} вопр.";
        await SaveAsync(l.Module.Course);
    }

    public async Task MoveQuestionAsync(LessonEntity l, TestEntity t, int questionId, int dir)
    {
        var list = t.Questions.OrderBy(q => q.Order).ToList();
        Swap(list, list.FindIndex(q => q.Id == questionId), dir, (q, i) => q.Order = i);
        await SaveAsync(l.Module.Course);
    }

    // ------------------------------------------------------------------ assignment

    public record AssignmentSettings(int MaxScore, int Xp, int? DueDays, string Formats, int MaxMb);

    public async Task UpdateAssignmentAsync(LessonEntity l, AssignmentEntity a, AssignmentSettings s)
    {
        a.MaxScore = Math.Clamp(s.MaxScore, 1, 1000);
        a.Xp = Math.Clamp(s.Xp, 0, 1000);
        a.DueDays = s.DueDays is int d ? Math.Clamp(d, 1, 365) : null;
        var formats = s.Formats.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => "." + x.Trim().TrimStart('.').ToLowerInvariant()).Where(x => x.Length is > 1 and <= 10).Distinct();
        a.Formats = Clip(string.Join(',', formats), 200);
        if (a.Formats.Length == 0) a.Formats = ".zip,.pdf";
        a.MaxMb = Math.Clamp(s.MaxMb, 1, 100);
        await SaveAsync(l.Module.Course);
    }

    // ------------------------------------------------------------------ materials

    public record MaterialForm(string Title, string Type, string Meta, string Body, string? VideoUrl);

    /// <summary>Creates or updates a material; an uploaded file replaces the old one. Returns an error key or null.</summary>
    public async Task<string?> SaveMaterialAsync(CourseEntity c, MaterialEntity? m, MaterialForm f, IFormFile? file, string? i18n = null)
    {
        if (string.IsNullOrWhiteSpace(f.Title)) return "title";
        string? url = null;
        if (file is { Length: > 0 })
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!MaterialExtensions.Contains(ext)) return "type";
            if (file.Length > MaxMaterialMb * 1024L * 1024) return "size";
            var dir = Path.Combine(env.WebRootPath, "uploads", "materials");
            Directory.CreateDirectory(dir);
            var name = $"{Guid.NewGuid():N}{ext}";
            await using (var s = File.Create(Path.Combine(dir, name))) await file.CopyToAsync(s);
            url = $"/uploads/materials/{name}";
        }

        var isNew = m == null;
        m ??= new MaterialEntity { CourseId = c.Id };
        m.Title = Clip(f.Title, 200);
        m.I18n = i18n;
        m.Type = f.Type is "video" or "article" or "pdf" or "presentation" ? f.Type : "article";
        m.Body = f.Body.Replace("\r", "");
        m.VideoUrl = string.IsNullOrWhiteSpace(f.VideoUrl) ? null : Clip(f.VideoUrl.Trim(), 500);
        if (url != null)
        {
            DeleteFile(m.FileUrl);
            m.FileUrl = url;
            m.Meta = $"{Math.Max(0.1, file!.Length / 1024.0 / 1024.0):0.0} MB";
        }
        else m.Meta = Clip(f.Meta, 50);
        if (isNew) db.Materials.Add(m);
        await SaveAsync(c);

        if (isNew && c.Status == "published")
        {
            var students = await db.Enrollments.Where(e => e.CourseId == c.Id).Select(e => e.UserId).ToListAsync();
            foreach (var uid in students)
                await notifier.NotifyAsync(uid, "material", new { course = c.Title, title = m.Title }, $"/Student/Material/{m.Id}", $"material:{m.Id}");
        }
        return null;
    }

    public async Task DeleteMaterialAsync(MaterialEntity m)
    {
        await db.MaterialMarks.Where(x => x.MaterialId == m.Id).ExecuteDeleteAsync();
        DeleteFile(m.FileUrl);
        db.Materials.Remove(m);
        await SaveAsync(m.Course);
    }

    private void DeleteFile(string? url)
    {
        if (url == null || !url.StartsWith("/uploads/materials/")) return;
        var path = Path.Combine(env.WebRootPath, "uploads", "materials", Path.GetFileName(url));
        if (File.Exists(path)) File.Delete(path);
    }

    // ------------------------------------------------------------------ helpers

    private static string Clip(string? s, int max) => (s ?? "").Trim() is var t && t.Length > max ? t[..max] : (s ?? "").Trim();

    private static void Swap<T>(List<T> list, int i, int dir, Action<T, int> setOrder)
    {
        var j = i + Math.Sign(dir);
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        for (var k = 0; k < list.Count; k++) setOrder(list[k], k);
    }
}
