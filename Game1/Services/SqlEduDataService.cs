using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// SQL Server–backed data for the signed-in user: courses and progress, tests, assignments,
/// XP / level / streak / league, achievements, notifications, flashcards, calendar, quests, shop.
/// The teacher and admin screens (students, activity, completion, test results, users) read the same database.
/// </summary>
public class SqlEduDataService(LangService l, AppDbContext db, AccessService access, IHttpContextAccessor http, Progression progression,
    AssignmentStore assignments, ContentText content, CourseLang courseLang, GameCatalog games) : IEduDataService
{
    private string T(string ru, string kk, string en) => l.T(ru, kk, en);

    private string[] WeekDays => l.Current switch
    {
        "kk" => ["Дс", "Сс", "Ср", "Бс", "Жм", "Сб", "Жс"],
        "en" => ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"],
        _ => ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"]
    };

    private string[] Weeks(int n) => Enumerable.Range(1, n).Select(i => T($"Нед {i}", $"{i}-апта", $"Wk {i}")).ToArray();

    /// <summary>Course content in the UI language — for lists that span courses (feeds, teacher charts).</summary>
    private string X(string? text) => content.X(text, l.Current);
    private string? XN(string? text) => content.XN(text, l.Current);
    private string D(string? duration) => ContentText.Duration(duration, l.Current);

    // ---- content of one course: its own language, chosen by the student (Services/CourseLang) ----

    /// <summary>The language this course is read in; unrelated to the interface language.</summary>
    private string Loc(int courseId) => courseLang.For(courseId);

    /// <summary>Text of a course in that course's language.</summary>
    private string XC(int courseId, string? text) => content.X(text, Loc(courseId));
    private string? XNC(int courseId, string? text) => content.XN(text, Loc(courseId));
    private string DC(int courseId, string? duration) => ContentText.Duration(duration, Loc(courseId));

    private ClaimsPrincipal? Principal => http.HttpContext?.User;

    private int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Signed-in account, or null for anonymous visitors.</summary>
    private User? CurrentUser => UserId is int id ? db.Users.Find(id) : null;

    // The signed-in account with its real stats; an empty guest profile for anonymous visitors.
    public UserProfile GetStudent() => WithAccount(Guest("student", T("Студент", "Студент", "Student")));
    public UserProfile GetTeacher() => WithAccount(Guest("teacher", T("Преподаватель", "Оқытушы", "Teacher")));

    private static UserProfile Guest(string role, string roleTitle) => new("", "", "", role, roleTitle,
        Xp: 0, Level: 0, LevelStartXp: 0, NextLevelXp: 1, Courses: 0, AverageScore: 0, Streak: 0, CompletedCourses: 0, Certificates: 0);

    private UserProfile WithAccount(UserProfile p)
    {
        if (CurrentUser is not { } u) return p;
        var mine = GetCourses().Where(c => c.Enrolled).ToList();
        var snap = Snap!;
        var best = db.TestAttempts.Where(a => a.UserId == u.Id && a.FinishedAt != null).GroupBy(a => a.TestId).Select(g => g.Max(a => a.Score)).ToList();
        return p with
        {
            Xp = snap.Earned, Level = snap.Level, LevelStartXp = snap.LevelStart, NextLevelXp = snap.NextLevel, Streak = snap.Streak,
            AverageScore = best.Count == 0 ? 0 : (int)best.Average(),
            Certificates = mine.Count(c => c.Progress == 100),
            FirstName = u.FirstName, LastName = u.LastName, Email = u.Email, AvatarUrl = u.AvatarUrl,
            Role = u.Role,
            RoleTitle = u.Role switch
            {
                "teacher" => T("Преподаватель", "Оқытушы", "Teacher"),
                "admin" => T("Администратор", "Әкімші", "Administrator"),
                _ => T("Студент", "Студент", "Student"),
            },
            Courses = mine.Count,
            CompletedCourses = mine.Count(c => c.Progress == 100),
        };
    }

    // ------------------------------------------------------------------ courses

    public List<string> GetCategories() =>
        [T("Все", "Барлығы", "All"), .. db.Courses.Where(c => c.Status == "published").Select(c => c.Category).Distinct().ToList().Select(X).Distinct().OrderBy(c => c)];

    /// <summary>Asked several times per page (sidebar, profile stats…) — read once per request.</summary>
    private List<Course>? catalog;

    public List<Course> GetCourses() => catalog ??= Query(db.Courses.Where(c => c.Status == "published").OrderBy(c => c.Id));

    /// <summary>Published courses for everyone; drafts only for their author and admins.</summary>
    public Course? GetCourse(int id)
    {
        var uid = UserId;
        var admin = Principal?.IsInRole("admin") == true;
        return Query(db.Courses.Where(c => c.Id == id && (c.Status == "published" || admin || (uid != null && c.TeacherId == uid)))).FirstOrDefault();
    }

    public Course? GetContinueCourse()
    {
        var uid = UserId;
        var id = db.Enrollments.Where(e => e.UserId == uid && e.Course.Status == "published")
            .OrderByDescending(e => e.LastActivityAt).Select(e => (int?)e.CourseId).FirstOrDefault();
        return id is int cid ? GetCourse(cid) : null;
    }

    private List<Course> Query(IQueryable<CourseEntity> courses)
    {
        var uid = UserId;
        var rows = courses.Select(c => new
        {
            c,
            Lessons = c.Modules.SelectMany(m => m.Lessons).Count(),
            Students = db.Enrollments.Count(e => e.CourseId == c.Id),
            Rating = db.Enrollments.Where(e => e.CourseId == c.Id && e.Rating != null).Average(e => (double?)e.Rating),
            Done = db.LessonCompletions.Count(lc => lc.UserId == uid && lc.Lesson.Module.CourseId == c.Id),
            Mine = db.Enrollments.Where(e => e.UserId == uid && e.CourseId == c.Id).Select(e => new { e.Rating }).FirstOrDefault(),
        }).ToList();

        // Every card speaks its own course's language; only "N ч" follows the interface.
        return rows.Select(r => new Course(
            r.c.Id, XC(r.c.Id, r.c.Title), XC(r.c.Id, r.c.Subtitle), XC(r.c.Id, r.c.Category), XC(r.c.Id, r.c.Description), r.c.TeacherName,
            r.Lessons, r.Lessons == 0 ? 0 : Math.Min(100, r.Done * 100 / r.Lessons), Math.Round(r.Rating ?? 0, 1), r.Students,
            r.c.Cover, r.c.Icon, T($"{r.c.Hours} ч", $"{r.c.Hours} сағ", $"{r.c.Hours} h"), XC(r.c.Id, r.c.Level), r.c.Status,
            Enrolled: r.Mine != null)
        {
            Outcomes = XC(r.c.Id, r.c.Outcomes).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            MyRating = r.Mine?.Rating,
        }).ToList();
    }

    /// <summary>
    /// Modules and lessons with the student's status: completed, the first unfinished one is "current",
    /// the rest are locked. Not enrolled → everything locked.
    /// </summary>
    public List<CourseModule> GetCurriculum(int courseId)
    {
        var uid = UserId;
        var modules = db.Modules.Where(m => m.CourseId == courseId).OrderBy(m => m.Order)
            .Select(m => new { m.Title, Lessons = m.Lessons.OrderBy(x => x.Order).Select(x => new { x.Id, x.Title, x.Type, x.Duration, x.I18n }).ToList() })
            .ToList();
        var enrolled = db.Enrollments.Any(e => e.UserId == uid && e.CourseId == courseId);
        var done = db.LessonCompletions.Where(lc => lc.UserId == uid && lc.Lesson.Module.CourseId == courseId)
            .Select(lc => lc.LessonId).ToHashSet();

        var currentGiven = false;
        string Status(int id)
        {
            if (done.Contains(id)) return "completed";
            if (enrolled && !currentGiven) { currentGiven = true; return "current"; }
            return "locked";
        }
        var loc = Loc(courseId);
        return modules.Select(m => new CourseModule(XC(courseId, m.Title),
            m.Lessons.Select(x => new Lesson(XC(courseId, x.Title), x.Type,
                ContentText.Field(x.I18n, loc, "Duration") ?? DC(courseId, x.Duration), Status(x.Id), x.Id)).ToList())).ToList();
    }

    public LessonPage? GetLesson(int lessonId)
    {
        var row = db.Lessons.Where(x => x.Id == lessonId)
            .Select(x => new { x.Body, x.VideoUrl, x.I18n, CourseId = x.Module.CourseId, Module = x.Module.Title }).FirstOrDefault();
        if (row == null || GetCourse(row.CourseId) is not { } course) return null;

        var flat = GetCurriculum(row.CourseId).SelectMany(m => m.Lessons).ToList();
        var i = flat.FindIndex(x => x.Id == lessonId);
        var loc = Loc(row.CourseId);
        var own = ContentText.Field(row.I18n, loc, "VideoUrl");
        var foreign = own == null && loc != "ru" && row.VideoUrl != null;
        return new LessonPage(course, XC(row.CourseId, row.Module), flat[i], XC(row.CourseId, row.Body),
            VideoLinks.Embed(own ?? row.VideoUrl, loc, foreign),
            i > 0 ? flat[i - 1].Id : null, i < flat.Count - 1 ? flat[i + 1].Id : null, i + 1, flat.Count,
            db.Tests.Where(t => t.LessonId == lessonId).Select(t => (int?)t.Id).FirstOrDefault(),
            db.Assignments.Where(a => a.LessonId == lessonId).Select(a => (int?)a.Id).FirstOrDefault(), foreign,
            loc, !CourseLang.LessonHas(row.I18n, loc));
    }

    // ------------------------------------------------------------------ materials

    public List<Material> GetMaterials()
    {
        var uid = UserId;
        return db.Materials.Where(m => m.Course.Status == "published" && db.Enrollments.Any(e => e.UserId == uid && e.CourseId == m.CourseId))
            .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .Select(m => new { m, Course = m.Course.Title, Mark = db.MaterialMarks.FirstOrDefault(k => k.UserId == uid && k.MaterialId == m.Id) })
            .ToList()
            .Select(r => ToMaterial(r.m, r.Course, r.Mark))
            .ToList();
    }

    /// <summary>A material of a course the student is enrolled in (any material for admins / the author).</summary>
    public MaterialPage? GetMaterial(int materialId)
    {
        var uid = UserId;
        var r = db.Materials.Where(m => m.Id == materialId)
            .Select(m => new { m, Course = m.Course.Title, Mark = db.MaterialMarks.FirstOrDefault(k => k.UserId == uid && k.MaterialId == m.Id) })
            .FirstOrDefault();
        if (r == null || GetCourse(r.m.CourseId) is not { } course) return null;
        var privileged = Principal?.IsInRole("admin") == true || db.Courses.Any(c => c.Id == course.Id && c.TeacherId == uid);
        if (!course.Enrolled && !privileged) return null;
        var loc = Loc(r.m.CourseId);
        var own = ContentText.Field(r.m.I18n, loc, "VideoUrl");
        var foreign = own == null && loc != "ru" && r.m.VideoUrl != null;
        return new MaterialPage(ToMaterial(r.m, r.Course, r.Mark), course.Id, XC(r.m.CourseId, r.m.Body),
            VideoLinks.Embed(own ?? r.m.VideoUrl, loc, foreign), r.m.FileUrl, foreign);
    }

    private Material ToMaterial(MaterialEntity m, string course, MaterialMark? mark) =>
        new(XC(m.CourseId, m.Title), m.Type, XC(m.CourseId, course), DC(m.CourseId, XC(m.CourseId, m.Meta)),
            Ago(m.CreatedAt), m.Id, mark?.Saved == true, mark?.ViewedAt != null);

    /// <summary>"2 дня назад" / "2 күн бұрын" / "2 days ago".</summary>
    private string Ago(DateTime utc)
    {
        var d = (int)(DateTime.UtcNow - utc).TotalDays;
        return d switch
        {
            < 1 => T("Сегодня", "Бүгін", "Today"),
            1 => T("Вчера", "Кеше", "Yesterday"),
            < 7 => T($"{d} дн. назад", $"{d} күн бұрын", $"{d} days ago"),
            < 30 => T($"{d / 7} нед. назад", $"{d / 7} апта бұрын", $"{d / 7} wk ago"),
            _ => utc.ToLocalTime().ToString("dd.MM.yyyy"),
        };
    }

    // ------------------------------------------------------------------ tests

    private string Difficulty(string d) => d switch
    {
        "easy" => T("Лёгкий", "Жеңіл", "Easy"),
        "hard" => T("Сложный", "Күрделі", "Hard"),
        _ => T("Средний", "Орташа", "Medium"),
    };

    /// <summary>lessonId → completed | current | locked for one course (cached per request).</summary>
    private readonly Dictionary<int, Dictionary<int, string>> lessonStatus = [];
    private Dictionary<int, string> LessonStatuses(int courseId)
    {
        if (!lessonStatus.TryGetValue(courseId, out var map))
            lessonStatus[courseId] = map = GetCurriculum(courseId).SelectMany(m => m.Lessons).ToDictionary(x => x.Id, x => x.Status);
        return map;
    }

    public List<TestItem> GetTests() => QueryTests(db.Tests.Where(t =>
        t.Course.Status == "published" && db.Enrollments.Any(e => e.UserId == UserId && e.CourseId == t.CourseId)));

    public TestItem? GetTest(int testId) => QueryTests(db.Tests.Where(t => t.Id == testId)).FirstOrDefault();

    private List<TestItem> QueryTests(IQueryable<TestEntity> tests)
    {
        var uid = UserId;
        var rows = tests.OrderBy(t => t.CourseId).ThenBy(t => t.Id).Select(t => new
        {
            t.Id, t.Title, Course = t.Course.Title, t.CourseId, t.LessonId, t.Minutes, t.Difficulty, t.PassScore,
            Questions = t.Questions.Count,
            Best = db.TestAttempts.Where(a => a.TestId == t.Id && a.UserId == uid && a.FinishedAt != null).Max(a => (int?)a.Score),
            Attempts = db.TestAttempts.Count(a => a.TestId == t.Id && a.UserId == uid && a.FinishedAt != null),
            Last = db.TestAttempts.Where(a => a.TestId == t.Id && a.UserId == uid && a.FinishedAt != null).OrderByDescending(a => a.FinishedAt).Select(a => (int?)a.Id).FirstOrDefault(),
        }).ToList();

        return rows.Select(r =>
        {
            var locked = r.LessonId is int lid && LessonStatuses(r.CourseId).GetValueOrDefault(lid, "locked") == "locked";
            var status = r.Best >= r.PassScore ? "passed" : r.Attempts > 0 ? "retake" : locked ? "locked" : "available";
            return new TestItem(r.Id, XC(r.CourseId, r.Title), XC(r.CourseId, r.Course), r.Questions, r.Minutes, r.Best, status, r.Attempts, Difficulty(r.Difficulty),
                r.PassScore, r.Last, r.CourseId);
        }).ToList();
    }

    /// <summary>Questions, answer options and hints in the language of the test's course.</summary>
    public List<Question> GetQuestions(int testId)
    {
        var courseId = db.Tests.Where(t => t.Id == testId).Select(t => t.CourseId).FirstOrDefault();
        return db.Questions.Where(q => q.TestId == testId).OrderBy(q => q.Order)
            .Select(q => new { q.Text, q.Options, q.Correct, q.Topic, q.Code, q.Explanation }).ToList()
            .Select(q => new Question(XC(courseId, q.Text), XC(courseId, q.Options).Split('\n'), q.Correct,
                XC(courseId, q.Topic), q.Code, XNC(courseId, q.Explanation))).ToList();
    }

    public AttemptView? GetAttempt(int attemptId)
    {
        var a = db.TestAttempts.FirstOrDefault(x => x.Id == attemptId && x.UserId == UserId);
        if (a == null || GetTest(a.TestId) is not { } test) return null;
        var questions = GetQuestions(a.TestId);
        var answers = TestStore.ParseAnswers(a.Answers, questions.Count);
        var seconds = (int)((a.FinishedAt ?? DateTime.UtcNow) - a.StartedAt).TotalSeconds;
        return new AttemptView(a.Id, test, questions, answers, Math.Min(seconds, test.Minutes * 60), a.FinishedAt != null, a.Score, test.PassScore);
    }

    // ------------------------------------------------------------------ assignments

    public List<Assignment> GetAssignments()
    {
        var uid = UserId;
        return QueryAssignments(db.Assignments.Where(x => x.Course.Status == "published" && db.Enrollments.Any(e => e.UserId == uid && e.CourseId == x.CourseId)))
            .Select(r => r.Info).OrderBy(a => a.Status is "graded" ? 2 : a.Status is "submitted" ? 1 : 0).ThenBy(a => a.DaysLeft).ToList();
    }

    public AssignmentDetail? GetAssignment(int id)
    {
        var uid = UserId;
        var r = QueryAssignments(db.Assignments.Where(x => x.Id == id && db.Enrollments.Any(e => e.UserId == uid && e.CourseId == x.CourseId))).FirstOrDefault();
        if (r == null) return null;
        var files = r.Submission?.Files.Select(f => new SubmittedFile(f.FileName, Size(f.Size), FileIcon(f.FileName), f.Id)).ToList() ?? [];
        return new AssignmentDetail(r.Info, XC(r.Entity.CourseId, r.Module), XC(r.Entity.CourseId, r.Entity.Description), r.Entity.Xp,
            r.Entity.Formats.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), r.Entity.MaxMb,
            r.Submission?.GraderName ?? r.Teacher, r.Submission?.GraderName != null ? T("Проверил работу", "Жұмысты тексерді", "Reviewer") : T("Преподаватель курса", "Курс оқытушысы", "Course teacher"),
            r.Submission?.Feedback, null, r.Submission?.Comment, files,
            r.Submission?.GradedAt is { } g ? Ago(g) : null);
    }

    private record AssignmentRow(Assignment Info, AssignmentEntity Entity, SubmissionEntity? Submission, string Teacher, string? Module);

    private List<AssignmentRow> QueryAssignments(IQueryable<AssignmentEntity> q)
    {
        var uid = UserId;
        var rows = q.Select(x => new
        {
            x, Course = x.Course.Title, Teacher = x.Course.TeacherName,
            Module = db.Lessons.Where(l => l.Id == x.LessonId).Select(l => l.Module.Title).FirstOrDefault(),
            Enrolled = db.Enrollments.Where(e => e.UserId == uid && e.CourseId == x.CourseId).Select(e => (DateTime?)e.EnrolledAt).FirstOrDefault(),
            Sub = db.Submissions.Include(s => s.Files).FirstOrDefault(s => s.AssignmentId == x.Id && s.UserId == uid),
        }).ToList();

        return rows.Select(r =>
        {
            var due = AssignmentDue(r.x, r.Enrolled);
            var daysLeft = due is { } d ? (int)Math.Floor((d.ToLocalTime().Date - DateTime.Now.Date).TotalDays) : 999;
            var status = r.Sub?.Status switch
            {
                "graded" => "graded",
                "returned" => "returned",
                "submitted" => "submitted",
                _ => due < DateTime.UtcNow ? "overdue" : "todo",
            };
            var info = new Assignment(XC(r.x.CourseId, r.x.Title), XC(r.x.CourseId, r.Course), due is { } dd ? DueText(dd) : T("Без срока", "Мерзімсіз", "No deadline"),
                status, r.Sub?.Status == "graded" ? r.Sub.Score : null, r.x.MaxScore, daysLeft, r.x.Id);
            return new AssignmentRow(info, r.x, r.Sub, r.Teacher, r.Module);
        }).ToList();
    }

    /// <summary>Fixed date, or N days (end of day) after the student enrolled.</summary>
    public static DateTime? AssignmentDue(AssignmentEntity a, DateTime? enrolledAt) =>
        a.DueAt ?? (a.DueDays is int days && enrolledAt is { } e ? e.ToLocalTime().Date.AddDays(days + 1).AddMinutes(-1).ToUniversalTime() : null);

    /// <summary>"8 окт, 23:59" in the UI language.</summary>
    private string DueText(DateTime utc)
    {
        var d = utc.ToLocalTime();
        string[] months = l.Current switch
        {
            "kk" => ["қаң", "ақп", "нау", "сәу", "мам", "мау", "шіл", "там", "қыр", "қаз", "қар", "жел"],
            "en" => ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
            _ => ["янв", "фев", "мар", "апр", "мая", "июн", "июл", "авг", "сен", "окт", "ноя", "дек"],
        };
        return l.Current == "en" ? $"{months[d.Month - 1]} {d.Day}, {d:HH:mm}" : $"{d.Day} {months[d.Month - 1]}, {d:HH:mm}";
    }

    private static string Size(long b) => b > 1048576 ? $"{b / 1048576.0:0.0} MB" : $"{Math.Max(1, b / 1024)} KB";

    private static string FileIcon(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".zip" or ".rar" or ".7z" => "file-archive",
        ".sql" => "database",
        ".pdf" or ".doc" or ".docx" or ".txt" => "file-text",
        ".png" or ".jpg" or ".jpeg" or ".fig" => "image",
        _ => "file-code-2",
    };

    // ------------------------------------------------------------------ grading queue (teacher)

    /// <summary>Works handed in on the teacher's own courses; an admin sees every course.</summary>
    private IQueryable<SubmissionEntity> ReviewQueue() => UserId is int uid
        ? assignments.Reviewable(uid, Principal?.IsInRole("admin") == true)
        : db.Submissions.Where(_ => false);

    /// <summary>Stored status to the one the grading page shows: a work waiting for review is "new".</summary>
    private static string QueueStatus(string status) => status switch
    {
        "graded" => "graded",
        "returned" => "returned",
        _ => "new",
    };

    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    private Submission QueueRow(SubmissionEntity s, string student, string? group, string title, string course, int maxScore) =>
        new(s.Id, student, Initials(student), group ?? T("Без группы", "Топсыз", "No group"), title, course,
            "assignment", Ago(s.SubmittedAt), 0, QueueStatus(s.Status), s.Late, maxScore);

    public List<Submission> GetSubmissions()
    {
        var rows = ReviewQueue().Select(s => new
        {
            Sub = s,
            Student = (s.User.FirstName + " " + s.User.LastName).Trim(),
            s.User.Group,
            s.Assignment.Title,
            Course = s.Assignment.Course.Title,
            s.Assignment.MaxScore,
        }).ToList();

        // Waiting for review first, then reworks, graded last; oldest hand-in on top.
        return rows
            .OrderBy(r => r.Sub.Status == "graded" ? 2 : r.Sub.Status == "returned" ? 1 : 0)
            .ThenBy(r => r.Sub.SubmittedAt)
            .ToList().Select(r => QueueRow(r.Sub, r.Student, r.Group, X(r.Title), X(r.Course), r.MaxScore))
            .ToList();
    }

    public SubmissionDetail? GetSubmission(int id)
    {
        var s = ReviewQueue()
            .Include(x => x.Files)
            .Include(x => x.User)
            .Include(x => x.Assignment).ThenInclude(a => a.Course)
            .FirstOrDefault(x => x.Id == id);
        if (s == null) return null;

        var student = (s.User.FirstName + " " + s.User.LastName).Trim();
        var info = QueueRow(s, student, s.User.Group, X(s.Assignment.Title), X(s.Assignment.Course.Title), s.Assignment.MaxScore);
        var files = s.Files.Select(f => new SubmittedFile(f.FileName, Size(f.Size), FileIcon(f.FileName), f.Id)).ToList();
        var preview = assignments.Preview(s.Files);
        return new SubmissionDetail(info, files, s.Comment is { Length: > 0 } c ? c : null,
            preview?.Name, preview?.Language, preview?.Code, Score: s.Score, Feedback: s.Feedback, Xp: s.Assignment.Xp);
    }

    public ReviewStats GetReviewStats()
    {
        var rows = ReviewQueue().Select(s => new { s.Status, s.Score, s.SubmittedAt, s.GradedAt, s.Assignment.MaxScore }).ToList();
        var graded = rows.Where(r => r.Status == "graded" && r.Score != null && r.GradedAt != null && r.MaxScore > 0).ToList();
        return new ReviewStats(
            rows.Count(r => r.Status == "submitted"),
            graded.Count == 0 ? null : Math.Round(graded.Average(r => (r.GradedAt!.Value - r.SubmittedAt).TotalHours), 1),
            graded.Count == 0 ? null : (int)Math.Round(graded.Average(r => r.Score!.Value * 100.0 / r.MaxScore)));
    }

    // ------------------------------------------------------------------ progress, XP, notifications

    private static T Sync<T>(Task<T> t) => t.GetAwaiter().GetResult();
    private Progression.Snapshot? Snap => UserId is int id ? Sync(progression.SnapshotAsync(id)) : null;

    private string KindIcon(string kind) => kind switch
    {
        "lesson" => "book-open", "test" => "clipboard-check", "assignment" => "file-check-2", "flashcards" => "layers",
        "focus" => "timer", "quest" => "target", "achievement" => "trophy", "league" => "medal", "game" => "gamepad-2", "teach" => "graduation-cap", "party" => "users", _ => "zap",
    };
    private string KindTone(string kind) => kind switch
    {
        "lesson" => "success", "test" => "primary", "assignment" => "info", "achievement" => "warning", "game" => "warning", "teach" => "success", "party" => "warning", _ => "primary",
    };
    private string KindLabel(string kind) => kind switch
    {
        "lesson" => T("Урок", "Сабақ", "Lesson"), "test" => T("Тест", "Тест", "Quiz"), "assignment" => T("Задание", "Тапсырма", "Assignment"),
        "flashcards" => T("Карточки", "Карточкалар", "Flashcards"), "focus" => T("Фокус", "Фокус", "Focus"),
        "quest" => T("Задание дня", "Күн тапсырмасы", "Daily quest"), "achievement" => T("Достижение", "Жетістік", "Achievement"),
        "league" => T("Лига", "Лига", "League"), "game" => T("Игра", "Ойын", "Game"),
        "teach" => T("Научи Мысықай", "Мысықайды үйрет", "Teach Mysykai"), "party" => T("Командная игра", "Командалық ойын", "Team game"), _ => T("Бонус", "Бонус", "Bonus"),
    };
    private string QuestTitle(string key) => key switch
    {
        "test" => T("Пройди 1 тест", "1 тест тапсыр", "Pass 1 test"),
        "cards" => T("Повтори 10 карточек", "10 карточканы қайтала", "Review 10 flashcards"),
        "focus" => T("Учись 25 минут в фокусе", "Фокуста 25 минут оқы", "Study 25 minutes in focus"),
        _ => T("Все задания дня", "Күннің барлық тапсырмасы", "All daily quests"),
    };
    /// <summary>"Урок «Миграции»", "Тест «SQL» — 80%", … in the reader's language.</summary>
    private string EventText(string kind, string title) => kind switch
    {
        "lesson" => T($"Урок «{title}»", $"«{title}» сабағы", $"Lesson “{title}”"),
        "test" => T($"Тест «{title}»", $"«{title}» тесті", $"Quiz “{title}”"),
        "assignment" => T($"Задание «{title}»", $"«{title}» тапсырмасы", $"Assignment “{title}”"),
        "flashcards" => T("Повторение карточек", "Карточкаларды қайталау", "Flashcard review"),
        "teach" => T($"Мысықай сдала экзамен: «{title}»", $"Мысықай емтихан тапсырды: «{title}»", $"Mysykai passed the exam: “{title}”"),
        "party" => T($"Командная игра «{title}»", $"«{title}» командалық ойыны", $"Team game “{title}”"),
        "game" => games.Find(title)?.Title is { } g ? T($"Игра «{g}»", $"«{g}» ойыны", $"Game “{g}”") : title,
        "focus" => title.Length > 0 ? T($"Фокус-сессия: {title}", $"Фокус-сессия: {title}", $"Focus session: {title}") : T("Фокус-сессия", "Фокус-сессия", "Focus session"),
        "quest" => T($"Задание дня: {QuestTitle(title)}", $"Күн тапсырмасы: {QuestTitle(title)}", $"Daily quest: {QuestTitle(title)}"),
        "achievement" => T($"Достижение «{Achievements.Title(title, l)}»", $"«{Achievements.Title(title, l)}» жетістігі", $"Achievement “{Achievements.Title(title, l)}”"),
        "league" => T($"1 место в лиге «{NotificationTexts.TierName(int.TryParse(title, out var t) ? t : 0, l)}»", $"«{NotificationTexts.TierName(int.TryParse(title, out var t2) ? t2 : 0, l)}» лигасында 1-орын", $"1st place in the {NotificationTexts.TierName(int.TryParse(title, out var t3) ? t3 : 0, l)} league"),
        _ => title,
    };

    /// <summary>Course of each XP event ("lesson:12", "test:4:31", "assignment:7:…"), in three queries at most.</summary>
    private Dictionary<string, int> CourseOfRefs(IEnumerable<string> refKeys) =>
        CourseOf(refKeys.Distinct(), key => key.Split(':') is [var kind, var id, ..] && int.TryParse(id, out var n) ? (kind, n) : null);

    /// <summary>Course of each notification link ("/Student/Assignment/7", "/Student/Material/3", "/Student/Certificate/2").</summary>
    private Dictionary<string, int> CourseOfLinks(IEnumerable<string?> hrefs) =>
        CourseOf(hrefs.OfType<string>().Distinct(), href => href.Split('/', StringSplitOptions.RemoveEmptyEntries) is ["Student", var page, var id] && int.TryParse(id, out var n)
            ? (page switch { "Assignment" => "assignment", "Material" => "material", "Certificate" or "CourseDetails" => "course", "Lesson" => "lesson", _ => "" }, n) : null);

    private Dictionary<string, int> CourseOf(IEnumerable<string> keys, Func<string, (string Kind, int Id)?> parse)
    {
        var parsed = keys.Select(k => (Key: k, P: parse(k))).Where(x => x.P != null).Select(x => (x.Key, x.P!.Value.Kind, x.P.Value.Id)).ToList();
        List<int> Ids(string kind) => parsed.Where(x => x.Kind == kind).Select(x => x.Id).Distinct().ToList();
        var lessons = Ids("lesson") is { Count: > 0 } li ? db.Lessons.Where(x => li.Contains(x.Id)).Select(x => new { x.Id, x.Module.CourseId }).ToDictionary(x => x.Id, x => x.CourseId) : [];
        var tests = Ids("test") is { Count: > 0 } ti ? db.Tests.Where(x => ti.Contains(x.Id)).Select(x => new { x.Id, x.CourseId }).ToDictionary(x => x.Id, x => x.CourseId) : [];
        var works = Ids("assignment") is { Count: > 0 } ai ? db.Assignments.Where(x => ai.Contains(x.Id)).Select(x => new { x.Id, x.CourseId }).ToDictionary(x => x.Id, x => x.CourseId) : [];
        var materials = Ids("material") is { Count: > 0 } mi ? db.Materials.Where(x => mi.Contains(x.Id)).Select(x => new { x.Id, x.CourseId }).ToDictionary(x => x.Id, x => x.CourseId) : [];
        var result = new Dictionary<string, int>();
        foreach (var (key, kind, id) in parsed)
        {
            int? cid = kind switch
            {
                "lesson" => lessons.TryGetValue(id, out var c) ? c : null,
                "test" => tests.TryGetValue(id, out var c) ? c : null,
                "assignment" => works.TryGetValue(id, out var c) ? c : null,
                "material" => materials.TryGetValue(id, out var c) ? c : null,
                "course" => id,
                _ => null,
            };
            if (cid is int v) result[key] = v;
        }
        return result;
    }

    /// <summary>XP log with flashcard reviews folded into one row per day.</summary>
    private List<(string Kind, string Title, int Amount, DateTime At)> Events(int take)
    {
        var uid = UserId;
        var raw = db.XpEvents.Where(x => x.UserId == uid).OrderByDescending(x => x.CreatedAt).Take(500)
            .Select(x => new { x.Kind, x.Title, x.Amount, x.CreatedAt, x.RefKey }).ToList();
        var courseOf = CourseOfRefs(raw.Select(x => x.RefKey));
        var cards = raw.Where(x => x.Kind == "flashcards").GroupBy(x => Progression.LocalDay(x.CreatedAt))
            .Select(g => (Kind: "flashcards", Title: g.Count().ToString(), Amount: g.Sum(x => x.Amount), At: g.Max(x => x.CreatedAt)));
        // Lesson / test / assignment titles in the language of their course.
        return raw.Where(x => x.Kind != "flashcards")
            .Select(x => (x.Kind, Title: courseOf.TryGetValue(x.RefKey, out var cid) ? XC(cid, x.Title) : X(x.Title), x.Amount, At: x.CreatedAt))
            .Concat(cards).OrderByDescending(x => x.At).Take(take).ToList();
    }

    public List<Activity> GetRecentActivity() =>
        Events(5).Select(e => new Activity(KindIcon(e.Kind), EventText(e.Kind, e.Title), Ago(e.At), e.Amount, KindTone(e.Kind))).ToList();

    public List<XpEvent> GetXpHistory() =>
        Events(30).Select(e => new XpEvent(EventText(e.Kind, e.Title), KindLabel(e.Kind), e.Amount, Ago(e.At), KindIcon(e.Kind))).ToList();

    /// <summary>Unread first; deadlines within 2 days are turned into notifications when the list is built.</summary>
    private List<(NotificationEntity N, NotificationTexts.Text Txt)> NotificationRows(int take)
    {
        if (UserId is not int uid) return [];
        foreach (var a in CurrentUser?.Role == "student" ? GetAssignments().Where(a => a.Status is "todo" or "returned" && a.DaysLeft is >= 0 and <= 2) : [])
            if (!db.Notifications.Any(n => n.UserId == uid && n.RefKey == $"due:{a.Id}"))
            {
                db.Notifications.Add(new NotificationEntity { UserId = uid, Kind = "due", RefKey = $"due:{a.Id}", Href = $"/Student/Assignment/{a.Id}",
                    Args = System.Text.Json.JsonSerializer.Serialize(new { title = a.Title, due = a.Deadline }) });
                db.SaveChanges();
            }
        var list = db.Notifications.Where(n => n.UserId == uid).OrderByDescending(n => n.CreatedAt).Take(take).ToList();
        var courseOf = CourseOfLinks(list.Select(n => n.Href));
        // Course, lesson and assignment names inside a notification follow that course's language; the wording follows the interface.
        return list.Select(n => (n, NotificationTexts.Render(n, l,
            n.Href != null && courseOf.TryGetValue(n.Href, out var cid) ? t => XC(cid, t) : X))).ToList();
    }

    public List<Notification> GetNotifications() =>
        NotificationRows(6).Select(r => new Notification(r.Txt.Icon, r.Txt.Title, Ago(r.N.CreatedAt), r.N.ReadAt == null, r.Txt.Tone, r.N.Id)).ToList();

    public List<FeedItem> GetNotificationFeed() =>
        NotificationRows(200).Select(r =>
        {
            var day = Progression.LocalDay(r.N.CreatedAt);
            var dayKey = day == Progression.Today ? "today" : day == Progression.Today.AddDays(-1) ? "yesterday" : "earlier";
            return new FeedItem(r.Txt.Category, r.Txt.Icon, r.Txt.Label, r.Txt.Title, r.Txt.Body, Ago(r.N.CreatedAt), r.N.ReadAt == null, dayKey,
                r.N.Href != null ? r.Txt.Action : null, r.N.Href != null ? $"/Notifications/Open/{r.N.Id}" : null, r.N.Xp, r.N.Id);
        }).ToList();

    // ------------------------------------------------------------------ achievements, topics, recommendations

    public List<Achievement> GetAchievements()
    {
        if (UserId is not int uid) return [];
        var metrics = Sync(progression.MetricsAsync(uid));
        var unlocked = db.UserAchievements.Where(a => a.UserId == uid).ToDictionary(a => a.Key, a => a.UnlockedAt);
        return Achievements.All.Select(d => new Achievement(d.Emoji, Achievements.Title(d.Key, l), Achievements.Description(d.Key, l),
            unlocked.ContainsKey(d.Key), Math.Min(metrics.GetValueOrDefault(d.Metric), d.Target), d.Target,
            unlocked.TryGetValue(d.Key, out var at) ? Ago(at) : null, d.Rarity)).ToList();
    }

    /// <summary>Share of right answers per question topic, over the latest attempt of every test.</summary>
    public List<TopicScore> GetTopicScores()
    {
        var uid = UserId;
        var latest = db.TestAttempts.Where(a => a.UserId == uid && a.FinishedAt != null)
            .GroupBy(a => a.TestId).Select(g => g.OrderByDescending(a => a.FinishedAt).First()).ToList();
        var stats = new Dictionary<string, (int Ok, int All)>();
        foreach (var a in latest)
        {
            var courseId = db.Tests.Where(t => t.Id == a.TestId).Select(t => t.CourseId).FirstOrDefault();
            var qs = db.Questions.Where(q => q.TestId == a.TestId).OrderBy(q => q.Order).Select(q => new { q.Topic, q.Correct }).ToList();
            var ans = TestStore.ParseAnswers(a.Answers, qs.Count);
            for (var i = 0; i < qs.Count; i++)
            {
                var topic = XC(courseId, qs[i].Topic);   // a topic is named in its own course's language
                var (ok, all) = stats.GetValueOrDefault(topic);
                stats[topic] = (ok + (ans[i] == qs[i].Correct ? 1 : 0), all + 1);
            }
        }
        return stats.Select(kv => new TopicScore(kv.Key, kv.Value.Ok * 100 / kv.Value.All)).OrderByDescending(t => t.Score).ToList();
    }

    public List<Recommendation> GetRecommendations()
    {
        var list = new List<Recommendation>();
        if (GetTopicScores().Where(t => t.Score < 70).OrderBy(t => t.Score).FirstOrDefault() is { } weak)
            list.Add(new("target", T($"Повторите тему «{weak.Topic}»", $"«{weak.Topic}» тақырыбын қайталаңыз", $"Review “{weak.Topic}”"),
                T($"Верных ответов по ней — {weak.Score}%. Перечитайте уроки и пересдайте тест.", $"Бұл тақырып бойынша дұрыс жауап — {weak.Score}%. Сабақтарды қайта оқып, тестті қайта тапсырыңыз.", $"Only {weak.Score}% right on it. Re-read the lessons and retake the test."),
                T("Слабая тема", "Әлсіз тақырып", "Weak topic"), T("К тестам", "Тесттерге", "Tests"), "/Student/Tests"));
        if (GetContinueCourse() is { } c && GetCurriculum(c.Id).SelectMany(m => m.Lessons).FirstOrDefault(x => x.Status == "current") is { } next)
            list.Add(new(next.Type == "test" ? "clipboard-check" : "book-open", T($"Следующий урок: «{next.Title}»", $"Келесі сабақ: «{next.Title}»", $"Next lesson: “{next.Title}”"),
                T($"Курс «{c.Title}» · {c.Progress}% пройдено.", $"«{c.Title}» курсы · {c.Progress}% өтілді.", $"“{c.Title}” · {c.Progress}% done."),
                T("Следующий шаг", "Келесі қадам", "Next step"), T("Начать", "Бастау", "Start"), $"/Student/Lesson/{next.Id}"));
        if (GetDecks().Where(d => d.Due > 0).OrderByDescending(d => d.Due).FirstOrDefault() is { } deck)
            list.Add(new("layers", T($"{deck.Due} карточек к повторению", $"Қайталауға {deck.Due} карточка", $"{deck.Due} cards due"),
                T($"Колода «{deck.Title}» — 5 минут, и материал закрепится.", $"«{deck.Title}» колодасы — 5 минут, материал бекиді.", $"Deck “{deck.Title}” — 5 minutes to make it stick."),
                T("Повторение", "Қайталау", "Review"), T("Повторить", "Қайталау", "Review"), $"/Student/Flashcards?deck={deck.Id}"));
        if (GetAssignments().Where(a => a.Status is "todo" or "returned" && a.DaysLeft is >= 0 and <= 5).OrderBy(a => a.DaysLeft).FirstOrDefault() is { } due)
            list.Add(new("alarm-clock", T($"Сдайте «{due.Title}»", $"«{due.Title}» тапсырыңыз", $"Hand in “{due.Title}”"),
                T($"Срок — {due.Deadline}.", $"Мерзімі — {due.Deadline}.", $"Due {due.Deadline}."),
                T("Дедлайн", "Мерзім", "Deadline"), T("Сдать", "Тапсыру", "Submit"), $"/Student/Assignment/{due.Id}"));
        if (list.Count == 0)
            list.Add(new("compass", T("Выберите первый курс", "Алғашқы курсты таңдаңыз", "Pick your first course"),
                T("Запишитесь на курс — здесь появятся персональные советы.", "Курсқа жазылыңыз — мұнда жеке кеңестер шығады.", "Enroll in a course and personal tips will appear here."),
                T("Старт", "Бастау", "Start"), T("Каталог", "Каталог", "Catalog"), "/Student/Courses"));
        return list.Take(3).ToList();
    }

    // ------------------------------------------------------------------ charts

    private string[] DayNames => l.Current switch
    {
        "kk" => ["Дс", "Сс", "Ср", "Бс", "Жм", "Сб", "Жс"],
        "en" => ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"],
        _ => ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"],
    };

    public ChartSpec GetWeeklyActivity()
    {
        var daily = Snap?.Daily ?? [];
        var start = Progression.WeekStart;
        return new("bar", DayNames, [new(T("XP за день", "Күндік XP", "XP per day"), Enumerable.Range(0, 7).Select(i => daily.GetValueOrDefault(start.AddDays(i))).ToArray())], Suffix: " XP");
    }

    public ChartSpec GetXpByWeek()
    {
        var daily = Snap?.Daily ?? [];
        var starts = Enumerable.Range(0, 8).Select(i => Progression.WeekStart.AddDays(-7 * (7 - i))).ToList();
        return new("line", starts.Select(s => s.ToString("dd.MM")).ToArray(),
            [new("XP", starts.Select(s => daily.Where(kv => kv.Key >= s && kv.Key < s.AddDays(7)).Sum(kv => kv.Value)).ToArray())]);
    }

    public ChartSpec GetTestPerformance()
    {
        var uid = UserId;
        var from = DateTime.UtcNow.AddMonths(-6);
        var rows = db.TestAttempts.Where(a => a.FinishedAt > from).Select(a => new { a.UserId, a.Score, a.FinishedAt }).ToList();
        var months = Enumerable.Range(0, 6).Select(i => DateTime.Today.AddMonths(i - 5)).Select(d => new DateTime(d.Year, d.Month, 1)).ToList();
        int Avg(IEnumerable<int> s) => s.Any() ? (int)s.Average() : 0;
        var culture = new System.Globalization.CultureInfo(l.Current switch { "kk" => "kk-KZ", "en" => "en-US", _ => "ru-RU" });
        return new("line", months.Select(m => culture.DateTimeFormat.GetAbbreviatedMonthName(m.Month)).ToArray(),
        [
            new(T("Мой балл", "Менің балым", "My score"), months.Select(m => Avg(rows.Where(r => r.UserId == uid && r.FinishedAt!.Value.ToLocalTime() is var t && t.Year == m.Year && t.Month == m.Month).Select(r => r.Score))).ToArray()),
            new(T("Средний по платформе", "Платформа бойынша орташа", "Platform average"), months.Select(m => Avg(rows.Where(r => r.FinishedAt!.Value.ToLocalTime() is var t && t.Year == m.Year && t.Month == m.Month).Select(r => r.Score))).ToArray(), "teal"),
        ], Suffix: "%");
    }

    /// <summary>18 weeks × 7 days ending with the current week; level 0–4 by XP that day.</summary>
    public int[] GetActivityHeatmap()
    {
        var daily = Snap?.Daily ?? [];
        var start = Progression.WeekStart.AddDays(-7 * 17);
        return Enumerable.Range(0, 18 * 7).Select(i => daily.GetValueOrDefault(start.AddDays(i)) switch
        {
            0 => 0, < 40 => 1, < 100 => 2, < 200 => 3, _ => 4,
        }).ToArray();
    }

    // ------------------------------------------------------------------ league

    /// <summary>Tier of the signed-in student (0 = Bronze); see <see cref="Progression.SettleLeagueAsync"/>.</summary>
    public int MyTier => UserId is int id ? Sync(progression.TiersAsync()).GetValueOrDefault(id) : 0;

    /// <summary>This week's XP among active students of my tier; Change = places won since yesterday.</summary>
    public List<LeagueRow> GetLeague()
    {
        var uid = UserId;
        var tiers = Sync(progression.TiersAsync());
        var tier = uid is int id ? tiers.GetValueOrDefault(id) : 0;
        var weekStart = Progression.DayStartUtc(Progression.WeekStart);
        var todayStart = Progression.DayStartUtc(Progression.Today);
        var rows = db.XpEvents.Where(x => x.CreatedAt >= weekStart && x.User.Role == "student" && x.User.Status == "active")
            .GroupBy(x => new { x.UserId, x.User.FirstName, x.User.LastName, x.User.Group })
            .Select(g => new { g.Key.UserId, Name = g.Key.FirstName + " " + g.Key.LastName, g.Key.Group, Xp = g.Sum(x => x.Amount), Before = g.Where(x => x.CreatedAt < todayStart).Sum(x => x.Amount) })
            .ToList()
            .Where(r => tiers.GetValueOrDefault(r.UserId) == tier).ToList();
        if (uid is int me && rows.All(r => r.UserId != me) && CurrentUser is { Role: "student" } u)
            rows.Add(new { UserId = me, Name = $"{u.FirstName} {u.LastName}", u.Group, Xp = 0, Before = 0 });

        var yesterday = rows.OrderByDescending(r => r.Before).ThenBy(r => r.Name).Select((r, i) => (r.UserId, Rank: i + 1)).ToDictionary(x => x.UserId, x => x.Rank);
        return rows.OrderByDescending(r => r.Xp).ThenBy(r => r.Name).Take(50)
            .Select((r, i) => new LeagueRow(i + 1, r.Name.Trim(), r.Group ?? "—", r.Xp, yesterday[r.UserId] - (i + 1), r.UserId == uid))
            .ToList();
    }

    // ------------------------------------------------------------------ flashcards

    public List<Deck> GetDecks()
    {
        var uid = UserId;
        var now = DateTime.UtcNow;
        return db.Decks.Where(d => d.OwnerId == uid || (d.CourseId != null && d.Course!.Status == "published" && db.Enrollments.Any(e => e.UserId == uid && e.CourseId == d.CourseId)))
            .OrderBy(d => d.OwnerId == null ? 0 : 1).ThenBy(d => d.Id)
            .Select(d => new
            {
                d.Id, d.Title, d.Icon, d.CourseId, Course = d.Course != null ? d.Course.Title : null, Personal = d.OwnerId != null,
                Total = d.Cards.Count,
                Learned = db.CardReviews.Count(r => r.UserId == uid && r.Card.DeckId == d.Id && r.Box >= 3),
                Due = d.Cards.Count(c => !db.CardReviews.Any(r => r.UserId == uid && r.CardId == c.Id) || db.CardReviews.Any(r => r.UserId == uid && r.CardId == c.Id && r.DueAt <= now)),
            }).ToList()
            .Select(d => d.CourseId is int cid
                ? new Deck(d.Id, XC(cid, d.Title), XC(cid, d.Course), d.Total, d.Learned, d.Due, d.Icon, d.Personal)
                : new Deck(d.Id, X(d.Title), T("Мои карточки", "Менің карточкаларым", "My cards"), d.Total, d.Learned, d.Due, d.Icon, d.Personal))
            .ToList();
    }

    /// <summary>Cards due now (new ones included), in deck order.</summary>
    public List<Flashcard> GetFlashcards(int deckId)
    {
        var uid = UserId;
        var now = DateTime.UtcNow;
        // A course deck is read in that course's language; a personal deck in the interface language.
        var courseId = db.Decks.Where(d => d.Id == deckId).Select(d => d.CourseId).FirstOrDefault();
        var loc = courseId is int cid ? Loc(cid) : l.Current;
        return db.Flashcards.Where(c => c.DeckId == deckId && (!db.CardReviews.Any(r => r.UserId == uid && r.CardId == c.Id) || db.CardReviews.Any(r => r.UserId == uid && r.CardId == c.Id && r.DueAt <= now)))
            .OrderBy(c => c.Id).ToList()
            .ToList().Select(c => new Flashcard(content.X(c.Front, loc), content.X(c.Back, loc), content.X(c.Topic, loc), c.Code, c.Id)).ToList();
    }

    // ------------------------------------------------------------------ calendar, quests, shop

    public List<CalendarEvent> GetCalendar() => GetCalendar(DateTime.Today.Year, DateTime.Today.Month);

    /// <summary>Assignment deadlines of the month (tests and lessons have no dates).</summary>
    public List<CalendarEvent> GetCalendar(int year, int month)
    {
        var uid = UserId;
        var rows = db.Assignments.Where(a => a.Course.Status == "published" && db.Enrollments.Any(e => e.UserId == uid && e.CourseId == a.CourseId))
            .Select(a => new { a, Course = a.Course.Title, Enrolled = db.Enrollments.Where(e => e.UserId == uid && e.CourseId == a.CourseId).Select(e => (DateTime?)e.EnrolledAt).FirstOrDefault() })
            .ToList();
        return rows.Select(r => (r, Due: AssignmentDue(r.a, r.Enrolled)?.ToLocalTime()))
            .Where(x => x.Due is { } d && d.Year == year && d.Month == month)
            .OrderBy(x => x.Due)
            .Select(x => new CalendarEvent(x.Due!.Value.Day, x.Due.Value.ToString("HH:mm"), "assignment", XC(x.r.a.CourseId, x.r.a.Title), XC(x.r.a.CourseId, x.r.Course), $"/Student/Assignment/{x.r.a.Id}"))
            .ToList();
    }

    public List<Quest> GetDailyQuests()
    {
        if (UserId is not int uid) return [];
        return Sync(progression.QuestsAsync(uid)).Select(q => new Quest(q.Icon, QuestTitle(q.Key), q.Key switch
        {
            "test" => T("Любой тест по вашим курсам на проходной балл", "Курстарыңыз бойынша кез келген тест өту балымен", "Any test in your courses, passed"),
            "cards" => T("Интервальное повторение", "Аралықты қайталау", "Spaced repetition"),
            _ => T("Одна сессия Pomodoro", "Бір Pomodoro сессиясы", "One Pomodoro session"),
        }, q.Done, q.Goal, q.Xp)).ToList();
    }

    public List<ShopItem> GetShop()
    {
        var uid = UserId;
        var owned = db.Purchases.Where(p => p.UserId == uid).Select(p => new { p.ItemKey, p.Equipped }).ToList();
        var freezesLeft = Snap?.FreezesLeft ?? 0;
        string Pick(string[] t) => T(t[0], t[1], t[2]);
        return Progression.Shop.Select(s =>
        {
            var mine = owned.Where(o => o.ItemKey == s.Key).ToList();
            var count = s.Key == "freeze" ? freezesLeft : mine.Count;
            var state = s.Kind == "boost" ? (s.Key == "booster" && Snap?.BoosterActive == true ? "equipped" : "buy")
                : mine.Any(o => o.Equipped) ? "equipped" : mine.Count > 0 ? "owned" : "buy";
            return new ShopItem(s.Icon, s.Kind, Pick(s.Title), Pick(s.Text), s.Price, state, s.Tone, s.Key, count);
        }).ToList();
    }

    // ------------------------------------------------------------------ teacher

    /// <summary>
    /// The courses whose data the signed-in user may see on the teacher screens:
    /// a teacher's own courses, every course for an admin, nothing for anyone else.
    /// </summary>
    private List<int> TaughtCourseIds()
    {
        if (UserId is not int uid || Principal is not { } p) return [];
        if (p.IsInRole("admin")) return db.Courses.Select(c => c.Id).ToList();
        return p.IsInRole("teacher") ? access.TaughtCourses(uid).Select(c => c.Id).ToList() : [];
    }

    /// <summary>Enrollments of those courses the user may see (a section teacher sees only their sections).</summary>
    private IQueryable<Enrollment> TaughtEnrollments() =>
        UserId is int uid ? access.TaughtEnrollments(uid) : db.Enrollments.Where(e => false);

    /// <summary>Ids of the students enrolled in those courses.</summary>
    private List<int> TaughtStudentIds(List<int> courseIds) =>
        courseIds.Count == 0 ? [] :
        TaughtEnrollments().Where(e => courseIds.Contains(e.CourseId) && e.User.Role == "student")
            .Select(e => e.UserId).Distinct().ToList();

    /// <summary>Monday of the current week, UTC.</summary>
    private static DateTime Monday() => DateTime.UtcNow.Date.AddDays(-(((int)DateTime.UtcNow.Date.DayOfWeek + 6) % 7));

    /// <summary>Best result per test, as a percentage, for the given students in the given courses.</summary>
    private List<(int UserId, int TestId, string Title, int Score)> BestScores(List<int> courseIds, List<int>? studentIds = null) =>
        courseIds.Count == 0 ? [] :
        db.TestAttempts
            .Where(a => a.FinishedAt != null && courseIds.Contains(a.Test.CourseId)
                     && a.User.Role == "student" && (studentIds == null || studentIds.Contains(a.UserId)))
            .Select(a => new { a.UserId, a.TestId, a.Test.Title, a.Score })
            .ToList()
            .GroupBy(a => (a.UserId, a.TestId, a.Title))
            .Select(g => (g.Key.UserId, g.Key.TestId, g.Key.Title, Score: g.Max(a => a.Score)))
            .ToList();

    /// <summary>The teacher's own courses with their real student count and average completion.</summary>
    public List<Course> GetTeacherCourses()
    {
        var ids = TaughtCourseIds();
        if (ids.Count == 0) return [];
        var rows = db.Courses.Where(c => ids.Contains(c.Id)).Select(c => new
        {
            c.Id, c.Title, c.Subtitle, c.Category, c.Description, c.TeacherName, c.Cover, c.Icon, c.Hours, c.Level, c.Status,
            Lessons = c.Modules.SelectMany(m => m.Lessons).Count(),
            Students = db.Enrollments.Count(e => e.CourseId == c.Id),
            Rating = db.Enrollments.Where(e => e.CourseId == c.Id && e.Rating != null).Average(e => (double?)e.Rating),
            Done = db.LessonCompletions.Count(x => x.Lesson.Module.CourseId == c.Id),
        }).ToList();
        return rows.Select(r => new Course(r.Id, X(r.Title), X(r.Subtitle), X(r.Category), X(r.Description), r.TeacherName,
            r.Lessons, 0, Math.Round(r.Rating ?? 0, 1), r.Students, r.Cover, r.Icon, D($"{r.Hours} ч"), X(r.Level), r.Status,
            Completion: r.Students == 0 || r.Lessons == 0 ? 0 : Math.Min(100, r.Done * 100 / (r.Students * r.Lessons)))).ToList();
    }

    /// <summary>
    /// Every student enrolled in the teacher's courses: progress over the lessons of those courses,
    /// average of their best test results, total XP, and how long ago they last studied.
    /// </summary>
    public List<StudentRow> GetStudents()
    {
        var ids = TaughtCourseIds();
        if (ids.Count == 0) return [];

        var enrolled = TaughtEnrollments().Where(e => ids.Contains(e.CourseId) && e.User.Role == "student")
            .Select(e => new
            {
                e.UserId, e.CourseId, e.LastActivityAt,
                e.User.FirstName, e.User.LastName, e.User.Email, e.User.Group, e.User.LastLoginAt,
            })
            .ToList();
        if (enrolled.Count == 0) return [];

        var studentIds = enrolled.Select(e => e.UserId).Distinct().ToList();

        var lessons = db.Lessons.Where(x => ids.Contains(x.Module.CourseId))
            .Select(x => x.Module.CourseId).ToList()
            .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());

        var done = db.LessonCompletions
            .Where(c => studentIds.Contains(c.UserId) && ids.Contains(c.Lesson.Module.CourseId))
            .Select(c => new { c.UserId, CourseId = c.Lesson.Module.CourseId }).ToList()
            .GroupBy(c => (c.UserId, c.CourseId)).ToDictionary(g => g.Key, g => g.Count());

        var avgScore = BestScores(ids, studentIds)
            .GroupBy(a => a.UserId)
            .ToDictionary(g => g.Key, g => (int)Math.Round(g.Average(a => (double)a.Score)));

        var xp = db.XpEvents.Where(x => studentIds.Contains(x.UserId)).Select(x => new { x.UserId, x.Amount }).ToList()
            .GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        return enrolled.GroupBy(e => e.UserId).Select(g =>
        {
            var u = g.First();
            var total = g.Sum(e => lessons.GetValueOrDefault(e.CourseId));
            var finished = g.Sum(e => Math.Min(done.GetValueOrDefault((e.UserId, e.CourseId)), lessons.GetValueOrDefault(e.CourseId)));
            var progress = total == 0 ? 0 : finished * 100 / total;
            var score = avgScore.GetValueOrDefault(u.UserId);
            var last = g.Max(e => e.LastLoginAt is DateTime login && login > e.LastActivityAt ? login : e.LastActivityAt);
            var idle = (DateTime.UtcNow - last).TotalDays;
            // A name the view can take initials from: no empty parts.
            var name = string.Join(' ', $"{u.FirstName} {u.LastName}".Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return new StudentRow(u.UserId, name.Length > 0 ? name : u.Email, u.Email, u.Group ?? "—",
                g.Select(e => e.CourseId).Distinct().Count(), progress, score, xp.GetValueOrDefault(u.UserId),
                idle > 14 ? "inactive" : progress < 30 || (score > 0 && score < 60) ? "risk" : "active",
                Ago(last), (int)idle);
        }).OrderBy(s => s.Name).ToList();
    }

    /// <summary>Unique students who finished a lesson or a test on each weekday, this week against the last.</summary>
    public ChartSpec GetStudentActivity()
    {
        var ids = TaughtCourseIds();
        var monday = Monday();
        var from = monday.AddDays(-7);
        List<(int UserId, DateTime At)> hits = [];
        if (ids.Count > 0)
        {
            hits = [.. db.LessonCompletions
                .Where(c => c.CompletedAt >= from && ids.Contains(c.Lesson.Module.CourseId) && c.User.Role == "student")
                .Select(c => new { c.UserId, At = c.CompletedAt }).ToList()
                .Select(c => (c.UserId, c.At))];
            hits.AddRange(db.TestAttempts
                .Where(a => a.FinishedAt != null && a.FinishedAt >= from && ids.Contains(a.Test.CourseId) && a.User.Role == "student")
                .Select(a => new { a.UserId, At = a.FinishedAt!.Value }).ToList()
                .Select(a => (a.UserId, a.At)));
        }

        HashSet<int>[] week = [.. Enumerable.Range(0, 7).Select(_ => new HashSet<int>())];
        HashSet<int>[] before = [.. Enumerable.Range(0, 7).Select(_ => new HashSet<int>())];
        foreach (var (user, at) in hits)
        {
            var day = (int)(at.Date - monday).TotalDays;
            if (day is >= 0 and < 7) week[day].Add(user);
            else if (day is >= -7 and < 0) before[day + 7].Add(user);
        }
        return new ChartSpec("line", WeekDays,
        [
            new(T("Эта неделя", "Осы апта", "This week"), [.. week.Select(s => s.Count)]),
            new(T("Прошлая неделя", "Өткен апта", "Last week"), [.. before.Select(s => s.Count)], "teal"),
        ]);
    }

    /// <summary>Share of the teacher's students who finished every lesson, started, or have not started yet.</summary>
    public ChartSpec GetCourseCompletion()
    {
        var students = GetStudents();
        string[] labels = [T("Завершили", "Аяқтағандар", "Completed"), T("В процессе", "Үдерісте", "In progress"), T("Не начали", "Бастамағандар", "Not started")];
        if (students.Count == 0) return new("doughnut", labels, [new(T("Студенты", "Студенттер", "Students"), [0, 0, 0])], Suffix: "%");
        var done = students.Count(s => s.Progress >= 100) * 100 / students.Count;
        var going = students.Count(s => s.Progress is > 0 and < 100) * 100 / students.Count;
        return new("doughnut", labels, [new(T("Студенты", "Студенттер", "Students"), [done, going, 100 - done - going])], Suffix: "%");
    }

    /// <summary>Average best score per test, for the eight tests the most students have taken.</summary>
    public ChartSpec GetTeacherTestPerformance()
    {
        var per = BestScores(TaughtCourseIds())
            .GroupBy(a => (a.TestId, a.Title))
            .Select(g => new { g.Key.Title, Students = g.Count(), Avg = (int)Math.Round(g.Average(a => (double)a.Score)) })
            .OrderByDescending(x => x.Students).Take(8).ToList();
        return new ChartSpec("bar", [.. per.Select(x => X(x.Title))],
            [new(T("Средний балл", "Орташа балл", "Average score"), [.. per.Select(x => x.Avg)])], Suffix: "%");
    }

    /// <summary>How the students' best test results are spread over score bands.</summary>
    public ChartSpec GetScoreDistribution()
    {
        int[] edges = [50, 60, 70, 80, 90];
        var buckets = new int[6];
        foreach (var a in BestScores(TaughtCourseIds()))
        {
            var i = 0;
            while (i < edges.Length && a.Score >= edges[i]) i++;
            buckets[i]++;
        }
        return new ChartSpec("bar", ["0–49", "50–59", "60–69", "70–79", "80–89", "90–100"],
            [new(T("Результаты", "Нәтижелер", "Results"), buckets)]);
    }

    /// <summary>XP earned by the teacher's students over the last eight weeks.</summary>
    public ChartSpec GetXpEarned()
    {
        var studentIds = TaughtStudentIds(TaughtCourseIds());
        var from = Monday().AddDays(-49);
        var buckets = new int[8];
        if (studentIds.Count > 0)
        {
            foreach (var e in db.XpEvents.Where(x => studentIds.Contains(x.UserId) && x.CreatedAt >= from)
                         .Select(x => new { x.Amount, x.CreatedAt }).ToList())
            {
                var i = (int)((e.CreatedAt.Date - from).TotalDays / 7);
                if (i is >= 0 and < 8) buckets[i] += e.Amount;
            }
        }
        return new ChartSpec("line", Weeks(8), [new("XP", buckets)]);
    }

    // ------------------------------------------------------------------ admin

    public List<AdminUser> GetUsers() =>
        db.Users.OrderByDescending(u => u.CreatedAt).ToList()
            .Select(u => new AdminUser(
                $"{u.FirstName} {u.LastName}".Trim(), u.Email, u.Role, u.Status,
                u.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy"),
                u.LastLoginAt is { } t ? t.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : T("Не входил", "Кірмеген", "Never"),
                u.Id, u.EmailConfirmed, u.TotpEnabled))
            .ToList();

    /// <summary>Admin dashboard: students and teachers registered by the end of each of the last 6 months.</summary>
    public ChartSpec GetUserGrowth()
    {
        var now = DateTime.Now;
        var months = Enumerable.Range(0, 6).Select(i => new DateTime(now.Year, now.Month, 1).AddMonths(i - 5)).ToList();
        var users = db.Users.Where(u => u.Role == "student" || u.Role == "teacher").Select(u => new { u.Role, u.CreatedAt }).ToList();
        int[] Upto(string role) => months.Select(m => users.Count(u => u.Role == role && u.CreatedAt.ToLocalTime() < m.AddMonths(1))).ToArray();
        var culture = System.Globalization.CultureInfo.GetCultureInfo(l.Current == "kk" ? "kk-KZ" : l.Current == "en" ? "en-US" : "ru-RU");
        string Label(DateTime m) => culture.TextInfo.ToTitleCase(m.ToString("MMM", culture).TrimEnd('.'));
        return new("bar", months.Select(Label).ToArray(),
        [
            new(T("Студенты", "Студенттер", "Students"), Upto("student")),
            new(T("Преподаватели", "Оқытушылар", "Teachers"), Upto("teacher"), "teal"),
        ]);
    }

    public ChartSpec GetRoleDistribution()
    {
        var counts = db.Users.GroupBy(u => u.Role).Select(g => new { g.Key, N = g.Count() }).ToDictionary(x => x.Key, x => x.N);
        int C(string r) => counts.GetValueOrDefault(r);
        return new("doughnut",
            [T("Студенты", "Студенттер", "Students"), T("Преподаватели", "Оқытушылар", "Teachers"), T("Администраторы", "Әкімшілер", "Admins")],
            [new(T("Пользователи", "Пайдаланушылар", "Users"), [C("student"), C("teacher"), C("admin")])]);
    }
}
