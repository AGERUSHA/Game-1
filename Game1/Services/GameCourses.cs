using Game1.Data;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Which solo games train which course. A game is tied to courses by keywords of the course title, so a teacher's new
/// "SQL for analysts" course gets the SQL games too. Party games use the question bank of the course chosen for the
/// room, so every course has them. Games not listed here (quick quizzes on terms) belong to every course.
/// </summary>
public static class GameCourses
{
    public static readonly Dictionary<string, string[]> Keywords = new()
    {
        ["sqldet"] = ["SQL", "баз", "data"],
        ["bughunt"] = ["PHP", "JavaScript", "Python", "SQL", "Laravel"],
        ["output"] = ["JavaScript", "Python", "PHP"],
        ["puzzle"] = ["PHP", "JavaScript", "Python"],
        ["regex"] = ["JavaScript", "PHP", "Python"],
        ["garden"] = ["UI", "UX", "CSS", "HTML", "дизайн", "web", "веб"],
        ["sort"] = ["Алгоритм", "Algorithm", "структур"],
        ["robot"] = ["Алгоритм", "Algorithm", "Python"],
        ["algorace"] = ["Алгоритм", "Algorithm", "структур"],
        ["cyberlock"] = ["Алгоритм", "Algorithm", "JavaScript", "Python", "PHP"],
        ["match3"] = ["Алгоритм", "Algorithm"],
        ["kodl"] = ["English", "англ"],
        ["scramble"] = ["English", "англ"],
    };

    public static bool Fits(string gameId, string courseTitle) =>
        !Keywords.TryGetValue(gameId, out var keys) || keys.Any(k => courseTitle.Contains(k, StringComparison.OrdinalIgnoreCase));

    /// <summary>Only the games made for this course (without the "every course" quizzes).</summary>
    public static bool Special(string gameId, string courseTitle) =>
        Keywords.TryGetValue(gameId, out var keys) && keys.Any(k => courseTitle.Contains(k, StringComparison.OrdinalIgnoreCase));

    public record Course(int Id, string Title);

    public static Task<List<Course>> PublishedAsync(AppDbContext db) =>
        db.Courses.AsNoTracking().Where(c => c.Status == "published").OrderBy(c => c.Id).Select(c => new Course(c.Id, c.Title)).ToListAsync();
}
