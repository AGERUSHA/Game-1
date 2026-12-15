using System.Security.Claims;
using System.Text;
using Game1.Data;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Teacher reports built from the database: one row per student of the teacher's courses (all courses for an admin),
/// filtered by course, groups and period. Every report is a set of columns over the same per-student metrics,
/// so the "custom report" is simply the columns the teacher ticks.
/// </summary>
public class ReportBuilder(AppDbContext db, IHttpContextAccessor http, LangService L, ContentText content, AccessService access)
{
    public record Filter(string Kind = "progress", int Days = 30, int Course = 0, string[]? Groups = null, string[]? Cols = null);
    public record Column(string Key, string[] Name, bool Number, Func<StudentMetrics, object?> Value);
    public record Report(string Kind, string Title, string Description, string Icon, List<string> Headers, List<string[]> Rows, List<(string Label, string Value)> Stats, bool[] Numeric);
    public record Kind(string Key, string Icon, string[] Title, string[] Description, string[] Cols);

    public class StudentMetrics
    {
        public int Id; public string Name = "", Email = "", Group = "";
        public int Courses, LessonsDone, LessonsTotal, TestsTaken, TestsPassed, TestAvg, Submitted, Graded, GradeAvg, Xp, ActiveDays, Achievements;
        public DateTime? LastLogin;
        public int Progress => LessonsTotal == 0 ? 0 : (int)Math.Round(100.0 * LessonsDone / LessonsTotal);
    }

    public static readonly Column[] Columns =
    [
        new("name", ["Студент", "Студент", "Student"], false, m => m.Name),
        new("email", ["Email", "Email", "Email"], false, m => m.Email),
        new("group", ["Группа", "Топ", "Group"], false, m => m.Group),
        new("courses", ["Курсы", "Курстар", "Courses"], true, m => m.Courses),
        new("lessons", ["Уроков пройдено", "Өтілген сабақтар", "Lessons done"], true, m => m.LessonsDone),
        new("progress", ["Прогресс, %", "Прогресс, %", "Progress, %"], true, m => m.Progress),
        new("tests", ["Тестов сдавал", "Тапсырған тесттер", "Tests taken"], true, m => m.TestsTaken),
        new("passed", ["Тестов сдано", "Өткен тесттер", "Tests passed"], true, m => m.TestsPassed),
        new("testavg", ["Ср. балл тестов, %", "Тесттердің орт. балы, %", "Avg test score, %"], true, m => m.TestsTaken == 0 ? null : m.TestAvg),
        new("submitted", ["Работ сдано", "Тапсырылған жұмыстар", "Work handed in"], true, m => m.Submitted),
        new("gradeavg", ["Ср. оценка, %", "Орт. баға, %", "Avg grade, %"], true, m => m.Graded == 0 ? null : m.GradeAvg),
        new("xp", ["XP за период", "Кезеңдегі XP", "XP in period"], true, m => m.Xp),
        new("active", ["Активных дней", "Белсенді күндер", "Active days"], true, m => m.ActiveDays),
        new("achievements", ["Достижений", "Жетістіктер", "Achievements"], true, m => m.Achievements),
        new("lastlogin", ["Последний вход", "Соңғы кіру", "Last sign-in"], false, m => m.LastLogin?.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
    ];

    public static readonly Kind[] Kinds =
    [
        new("summary", "file-bar-chart", ["Сводный отчёт по курсам", "Курстар бойынша жиынтық есеп", "Course summary"],
            ["Студенты, прогресс, тесты и работы по каждому курсу за период.", "Әр курс бойынша студенттер, прогресс, тесттер және жұмыстар.", "Students, progress, tests and work per course for the period."], []),
        new("progress", "trending-up", ["Прогресс студентов", "Студенттер прогресі", "Student progress"],
            ["Сколько уроков пройдено и процент прохождения курсов.", "Қанша сабақ өтілді және курстарды өту пайызы.", "Lessons completed and course completion per student."],
            ["name", "group", "courses", "lessons", "progress", "lastlogin"]),
        new("tests", "clipboard-check", ["Результаты тестов", "Тест нәтижелері", "Test results"],
            ["Сданные тесты и средний балл за период.", "Кезеңдегі тапсырылған тесттер және орташа балл.", "Tests taken, passed and the average score for the period."],
            ["name", "group", "tests", "passed", "testavg"]),
        new("grades", "star", ["Оценки за задания", "Тапсырма бағалары", "Assignment grades"],
            ["Сданные работы и средняя оценка преподавателя.", "Тапсырылған жұмыстар және оқытушының орташа бағасы.", "Work handed in and the teacher's average grade."],
            ["name", "group", "submitted", "gradeavg", "testavg"]),
        new("activity", "activity", ["Активность студентов", "Студенттер белсенділігі", "Student activity"],
            ["Активные дни, XP и последний вход.", "Белсенді күндер, XP және соңғы кіру.", "Active days, XP and the last sign-in."],
            ["name", "group", "active", "xp", "achievements", "lastlogin"]),
        new("custom", "sliders-horizontal", ["Свой отчёт", "Жеке есеп", "Custom report"],
            ["Выберите колонки — отчёт соберётся из тех же данных.", "Бағандарды таңдаңыз — есеп сол деректерден жиналады.", "Pick the columns — the report is built from the same data."],
            ["name", "group", "progress", "testavg", "xp"]),
    ];

    private int Me => int.Parse(http.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => http.HttpContext!.User.IsInRole("admin");
    private string N(string[] t) => L.T(t[0], t[1], t[2]);

    /// <summary>Courses the report may cover: the teacher's own, every course for an admin.</summary>
    public IQueryable<Models.CourseEntity> MyCourses() => IsAdmin ? db.Courses : access.TaughtCourses(Me);

    /// <summary>Enrollments the report may include (a section teacher sees only their sections).</summary>
    private IQueryable<Models.Enrollment> MyEnrollments() => IsAdmin ? db.Enrollments : access.TaughtEnrollments(Me);

    /// <summary>For the filters: my courses and the groups of my students with their sizes.</summary>
    public async Task<(List<(int Id, string Title)> Courses, List<(string Group, int Count)> Groups)> ScopeAsync()
    {
        var courses = await MyCourses().OrderBy(c => c.Title).Select(c => new { c.Id, c.Title }).ToListAsync();
        var ids = courses.Select(c => c.Id).ToList();
        var groups = await MyEnrollments().Where(e => ids.Contains(e.CourseId) && e.User.Role == "student")
            .Select(e => new { e.UserId, e.User.Group }).Distinct().ToListAsync();
        return (courses.Select(c => (c.Id, content.X(c.Title, L.Current))).ToList(),
            groups.GroupBy(g => string.IsNullOrWhiteSpace(g.Group) ? "—" : g.Group!).Select(g => (g.Key, g.Count())).OrderBy(g => g.Key).ToList());
    }

    public static Filter Normalize(Filter f) => f with
    {
        Kind = Kinds.Any(k => k.Key == f.Kind) ? f.Kind : "progress",
        Days = f.Days is 7 or 30 or 90 or 365 or 0 ? f.Days : 30,
        Groups = f.Groups?.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().Take(50).ToArray() ?? [],
        Cols = f.Cols?.Where(c => Columns.Any(x => x.Key == c)).Distinct().ToArray() ?? [],
    };

    public string PeriodName(int days) => days == 0 ? L.T("всё время", "барлық уақыт", "all time")
        : L.T($"последние {days} дн.", $"соңғы {days} күн", $"last {days} days");

    public async Task<Report> BuildAsync(Filter f)
    {
        f = Normalize(f);
        var kind = Kinds.First(k => k.Key == f.Kind);
        var since = f.Days == 0 ? DateTime.MinValue : DateTime.UtcNow.AddDays(-f.Days);
        var courseIds = await MyCourses().Where(c => f.Course == 0 || c.Id == f.Course).Select(c => c.Id).ToListAsync();
        var metrics = await MetricsAsync(courseIds, since, f.Groups!);

        var stats = new List<(string, string)>
        {
            (L.T("Студентов", "Студенттер", "Students"), metrics.Count.ToString()),
            (L.T("Ср. прогресс", "Орт. прогресс", "Avg progress"), metrics.Count == 0 ? "—" : $"{(int)Math.Round(metrics.Average(m => m.Progress))}%"),
            (L.T("Ср. балл тестов", "Тесттердің орт. балы", "Avg test score"), metrics.Any(m => m.TestsTaken > 0) ? $"{(int)Math.Round(metrics.Where(m => m.TestsTaken > 0).Average(m => m.TestAvg))}%" : "—"),
            (L.T("Работ сдано", "Тапсырылған жұмыстар", "Work handed in"), metrics.Sum(m => m.Submitted).ToString()),
        };

        if (f.Kind == "summary") return await SummaryAsync(kind, courseIds, since, f.Groups!, stats);

        var cols = (f.Kind == "custom" && f.Cols!.Length > 0 ? f.Cols : kind.Cols).Select(k => Columns.First(c => c.Key == k)).ToList();
        var rows = metrics.OrderBy(m => m.Group).ThenBy(m => m.Name)
            .Select(m => cols.Select(c => c.Value(m) switch { null => "—", var v => v.ToString() ?? "" }).ToArray()).ToList();
        return new(kind.Key, N(kind.Title), N(kind.Description), kind.Icon, cols.Select(c => N(c.Name)).ToList(), rows, stats, cols.Select(c => c.Number).ToArray());
    }

    private async Task<Report> SummaryAsync(Kind kind, List<int> courseIds, DateTime since, string[] groups, List<(string, string)> stats)
    {
        var rows = new List<string[]>();
        foreach (var c in await db.Courses.Where(c => courseIds.Contains(c.Id)).OrderBy(c => c.Title).ToListAsync())
        {
            var m = await MetricsAsync([c.Id], since, groups);
            var waiting = await db.Submissions.CountAsync(s => s.Assignment.CourseId == c.Id && s.Status == "submitted" && m.Select(x => x.Id).Contains(s.UserId));
            rows.Add([
                content.X(c.Title, L.Current), m.Count.ToString(),
                m.Count == 0 ? "—" : $"{(int)Math.Round(m.Average(x => x.Progress))}",
                m.Count(x => x.Progress >= 100).ToString(),
                m.Any(x => x.TestsTaken > 0) ? $"{(int)Math.Round(m.Where(x => x.TestsTaken > 0).Average(x => x.TestAvg))}" : "—",
                m.Sum(x => x.Submitted).ToString(), waiting.ToString(),
            ]);
        }
        var headers = new List<string>
        {
            L.T("Курс", "Курс", "Course"), L.T("Студентов", "Студенттер", "Students"), L.T("Ср. прогресс, %", "Орт. прогресс, %", "Avg progress, %"),
            L.T("Завершили", "Аяқтағандар", "Completed"), L.T("Ср. балл тестов, %", "Тесттердің орт. балы, %", "Avg test score, %"),
            L.T("Работ сдано", "Тапсырылған жұмыстар", "Work handed in"), L.T("Ждут проверки", "Тексеруді күтуде", "Awaiting review"),
        };
        return new(kind.Key, N(kind.Title), N(kind.Description), kind.Icon, headers, rows, stats, [false, true, true, true, true, true, true]);
    }

    private async Task<List<StudentMetrics>> MetricsAsync(List<int> courseIds, DateTime since, string[] groups)
    {
        var enrol = await MyEnrollments().Where(e => courseIds.Contains(e.CourseId) && e.User.Role == "student")
            .Select(e => new { e.UserId, e.CourseId, e.User.FirstName, e.User.LastName, e.User.Email, e.User.Group, e.User.LastLoginAt }).ToListAsync();
        if (groups.Length > 0) enrol = enrol.Where(e => groups.Contains(string.IsNullOrWhiteSpace(e.Group) ? "—" : e.Group)).ToList();
        var ids = enrol.Select(e => e.UserId).Distinct().ToList();
        if (ids.Count == 0) return [];

        var lessonsPerCourse = await db.Lessons.Where(l => courseIds.Contains(l.Module.CourseId))
            .GroupBy(l => l.Module.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var done = await db.LessonCompletions.Where(c => ids.Contains(c.UserId) && courseIds.Contains(c.Lesson.Module.CourseId))
            .Select(c => new { c.UserId, c.Lesson.Module.CourseId }).ToListAsync();
        var attempts = await db.TestAttempts.Where(a => ids.Contains(a.UserId) && a.FinishedAt != null && a.FinishedAt > since && courseIds.Contains(a.Test.CourseId))
            .Select(a => new { a.UserId, a.TestId, a.Score, a.Test.PassScore }).ToListAsync();
        var subs = await db.Submissions.Where(s => ids.Contains(s.UserId) && s.SubmittedAt > since && courseIds.Contains(s.Assignment.CourseId))
            .Select(s => new { s.UserId, s.Score, s.Assignment.MaxScore }).ToListAsync();
        var xp = await db.XpEvents.Where(x => ids.Contains(x.UserId) && x.CreatedAt > since).Select(x => new { x.UserId, x.Amount, x.CreatedAt }).ToListAsync();
        var ach = await db.UserAchievements.Where(a => ids.Contains(a.UserId)).GroupBy(a => a.UserId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        return enrol.GroupBy(e => e.UserId).Select(g =>
        {
            var f = g.First();
            var best = attempts.Where(a => a.UserId == g.Key).GroupBy(a => a.TestId).Select(t => new { Score = t.Max(a => a.Score), Pass = t.First().PassScore }).ToList();
            var graded = subs.Where(s => s.UserId == g.Key && s.Score != null && s.MaxScore > 0).ToList();
            var mine = xp.Where(x => x.UserId == g.Key).ToList();
            return new StudentMetrics
            {
                Id = g.Key, Name = $"{f.FirstName} {f.LastName}".Trim(), Email = f.Email, Group = string.IsNullOrWhiteSpace(f.Group) ? "—" : f.Group!,
                Courses = g.Count(),
                LessonsTotal = g.Sum(e => lessonsPerCourse.GetValueOrDefault(e.CourseId)),
                LessonsDone = done.Count(d => d.UserId == g.Key),
                TestsTaken = best.Count, TestsPassed = best.Count(b => b.Score >= b.Pass),
                TestAvg = best.Count == 0 ? 0 : (int)Math.Round(best.Average(b => b.Score)),
                Submitted = subs.Count(s => s.UserId == g.Key), Graded = graded.Count,
                GradeAvg = graded.Count == 0 ? 0 : (int)Math.Round(graded.Average(s => 100.0 * s.Score!.Value / s.MaxScore)),
                Xp = mine.Sum(x => x.Amount), ActiveDays = mine.Select(x => x.CreatedAt.ToLocalTime().Date).Distinct().Count(),
                Achievements = ach.GetValueOrDefault(g.Key), LastLogin = f.LastLoginAt,
            };
        }).ToList();
    }

    /// <summary>CSV for Excel: UTF-8 with BOM, ";" separator, formula-looking cells neutralised.</summary>
    public static byte[] ToCsv(Report r)
    {
        static string Cell(string? v)
        {
            v ??= "";
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0]) && !double.TryParse(v, out _)) v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", r.Headers.Select(Cell)));
        foreach (var row in r.Rows) sb.AppendLine(string.Join(";", row.Select(Cell)));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    /// <summary>Query string that reproduces a report (export history, "send to dean's office").</summary>
    public static string Query(Filter f)
    {
        var q = new List<string> { $"kind={f.Kind}", $"days={f.Days}" };
        if (f.Course > 0) q.Add($"course={f.Course}");
        q.AddRange((f.Groups ?? []).Select(g => $"groups={Uri.EscapeDataString(g)}"));
        q.AddRange((f.Cols ?? []).Select(c => $"cols={c}"));
        return string.Join("&", q);
    }
}
