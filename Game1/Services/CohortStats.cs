using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Learning figures for a set of students (a faculty, a curated group, a class leader's group):
/// progress in enrolled courses, average best test score, activity, overdue work and a risk flag with its reasons.
/// Used by the dean's dashboard, curators and class leaders; every number comes from the database.
/// </summary>
public class CohortStats(AppDbContext db)
{
    public record Row(int Id, string Name, string Email, int? GroupId, string Group, int Courses, int Progress, int? AvgScore,
        int Xp30, int ActiveDays14, DateTime? LastLogin, int Overdue, bool Risk, List<string> Reasons);

    public record GroupRow(int Id, string Name, int Year, string Faculty, int Students, int Progress, int? AvgScore, int ActivePct, int AtRisk);

    /// <summary>Risk reasons are keys (the view translates them): inactive | low_score | low_progress | overdue.</summary>
    public async Task<List<Row>> StudentsAsync(IQueryable<User> students)
    {
        var users = await students.Where(u => u.Role == "student")
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Email, u.GroupId, u.Group, u.LastLoginAt }).ToListAsync();
        if (users.Count == 0) return [];
        var ids = users.Select(u => u.Id).ToList();

        var enrol = await db.Enrollments.Where(e => ids.Contains(e.UserId)).Select(e => new { e.UserId, e.CourseId, e.EnrolledAt }).ToListAsync();
        var courseIds = enrol.Select(e => e.CourseId).Distinct().ToList();
        var lessonsPerCourse = await db.Lessons.Where(l => courseIds.Contains(l.Module.CourseId)).GroupBy(l => l.Module.CourseId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var done = await db.LessonCompletions.Where(c => ids.Contains(c.UserId))
            .GroupBy(c => new { c.UserId, c.Lesson.Module.CourseId }).Select(g => new { g.Key.UserId, g.Key.CourseId, N = g.Count() }).ToListAsync();
        var best = await db.TestAttempts.Where(a => ids.Contains(a.UserId) && a.FinishedAt != null)
            .GroupBy(a => new { a.UserId, a.TestId }).Select(g => new { g.Key.UserId, Best = g.Max(a => a.Score) }).ToListAsync();
        var since30 = DateTime.UtcNow.AddDays(-30);
        var since14 = DateTime.UtcNow.AddDays(-14);
        var xp = await db.XpEvents.Where(x => ids.Contains(x.UserId) && x.CreatedAt >= since30).GroupBy(x => x.UserId)
            .Select(g => new { g.Key, Xp = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Xp);
        var activeDays = (await db.XpEvents.Where(x => ids.Contains(x.UserId) && x.CreatedAt >= since14).Select(x => new { x.UserId, x.CreatedAt }).ToListAsync())
            .GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.CreatedAt.Date).Distinct().Count());

        // overdue: a fixed or relative deadline passed, nothing handed in (extensions respected)
        var assignments = await db.Assignments.Where(a => courseIds.Contains(a.CourseId)).Select(a => new { a.Id, a.CourseId, a.DueAt, a.DueDays }).ToListAsync();
        var submitted = (await db.Submissions.Where(s => ids.Contains(s.UserId)).Select(s => new { s.UserId, s.AssignmentId }).ToListAsync())
            .Select(s => (s.UserId, s.AssignmentId)).ToHashSet();
        var extensions = (await db.DeadlineExtensions.Where(d => ids.Contains(d.UserId)).Select(d => new { d.UserId, d.AssignmentId, d.DueAt }).ToListAsync())
            .ToDictionary(d => (d.UserId, d.AssignmentId), d => d.DueAt);
        var now = DateTime.UtcNow;

        return users.Select(u =>
        {
            var mine = enrol.Where(e => e.UserId == u.Id).ToList();
            var total = mine.Sum(e => lessonsPerCourse.GetValueOrDefault(e.CourseId));
            var completed = done.Where(d => d.UserId == u.Id).Sum(d => d.N);
            var progress = total == 0 ? 0 : (int)Math.Round(Math.Min(completed, total) * 100.0 / total);
            var scores = best.Where(b => b.UserId == u.Id).Select(b => b.Best).ToList();
            int? avg = scores.Count == 0 ? null : (int)Math.Round(scores.Average());
            var overdue = 0;
            foreach (var e in mine)
                foreach (var a in assignments.Where(a => a.CourseId == e.CourseId))
                {
                    var due = extensions.TryGetValue((u.Id, a.Id), out var ext) ? ext : a.DueAt ?? (a.DueDays is int d ? e.EnrolledAt.AddDays(d) : (DateTime?)null);
                    if (due is { } dd && dd < now && !submitted.Contains((u.Id, a.Id))) overdue++;
                }
            var reasons = new List<string>();
            if (mine.Count > 0 && (u.LastLoginAt == null || u.LastLoginAt < since14) && activeDays.GetValueOrDefault(u.Id) == 0) reasons.Add("inactive");
            if (avg is < 50) reasons.Add("low_score");
            if (mine.Count > 0 && total > 0 && progress < 20 && mine.Min(e => e.EnrolledAt) < now.AddDays(-21)) reasons.Add("low_progress");
            if (overdue >= 2) reasons.Add("overdue");
            var name = $"{u.FirstName} {u.LastName}".Trim();
            return new Row(u.Id, name.Length > 0 ? name : u.Email, u.Email, u.GroupId, u.Group ?? "—", mine.Count, progress, avg,
                xp.GetValueOrDefault(u.Id), activeDays.GetValueOrDefault(u.Id), u.LastLoginAt, overdue, reasons.Count > 0, reasons);
        }).OrderBy(r => r.Group).ThenBy(r => r.Name).ToList();
    }

    public static List<GroupRow> Groups(IEnumerable<StudyGroup> groups, List<Row> rows) =>
        groups.Select(g =>
        {
            var mine = rows.Where(r => r.GroupId == g.Id).ToList();
            var scored = mine.Where(r => r.AvgScore != null).ToList();
            return new GroupRow(g.Id, g.Name, g.Year, g.Faculty?.Name ?? "", mine.Count,
                mine.Count == 0 ? 0 : (int)Math.Round(mine.Average(r => r.Progress)),
                scored.Count == 0 ? null : (int)Math.Round(scored.Average(r => r.AvgScore!.Value)),
                mine.Count == 0 ? 0 : mine.Count(r => r.ActiveDays14 > 0) * 100 / mine.Count,
                mine.Count(r => r.Risk));
        }).OrderBy(g => g.Name).ToList();

    public static string ReasonText(string key, LangService L) => key switch
    {
        "inactive" => L.T("не заходил 2 недели", "2 апта кірмеген", "inactive for 2 weeks"),
        "low_score" => L.T("средний балл ниже 50%", "орташа балл 50%-дан төмен", "average score below 50%"),
        "low_progress" => L.T("прогресс ниже 20% за 3 недели", "3 аптада прогресс 20%-дан төмен", "progress under 20% after 3 weeks"),
        "overdue" => L.T("просрочены задания", "тапсырмалар мерзімі өткен", "overdue assignments"),
        _ => key,
    };

    /// <summary>CSV (Excel-friendly: UTF-8 with BOM, ";" is avoided by quoting) of student rows.</summary>
    public static byte[] ToCsv(List<Row> rows, LangService L)
    {
        // names and emails are typed by users: a leading = + - @ would run as an Excel formula, so it gets a ' prefix
        static string Q(string s)
        {
            if (s.Length > 0 && "=+-@\t\r".Contains(s[0]) && !double.TryParse(s, out _)) s = "'" + s;
            return s.IndexOfAny([',', '"', '\n', ';', '\'']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(",", new[] { L.T("Студент", "Студент", "Student"), "Email", L.T("Группа", "Топ", "Group"), L.T("Курсов", "Курс", "Courses"),
            L.T("Прогресс %", "Прогресс %", "Progress %"), L.T("Средний балл %", "Орташа балл %", "Avg score %"), "XP 30", L.T("Активных дней из 14", "14 күннен белсенді", "Active days of 14"),
            L.T("Просрочено", "Мерзімі өткен", "Overdue"), L.T("Последний вход", "Соңғы кіру", "Last sign-in"), L.T("Риск", "Қауіп", "Risk") }.Select(Q)));
        foreach (var r in rows)
            sb.AppendLine(string.Join(",", new[] { r.Name, r.Email, r.Group, r.Courses.ToString(), r.Progress.ToString(), r.AvgScore?.ToString() ?? "", r.Xp30.ToString(),
                r.ActiveDays14.ToString(), r.Overdue.ToString(), r.LastLogin?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "", string.Join("; ", r.Reasons.Select(x => ReasonText(x, L))) }.Select(Q)));
        return [.. System.Text.Encoding.UTF8.GetPreamble(), .. System.Text.Encoding.UTF8.GetBytes(sb.ToString())];
    }
}
