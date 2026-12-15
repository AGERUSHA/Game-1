using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Hand-in of assignments. Files go to App_Data/submissions (outside wwwroot, so they are
/// never public) and are served by controllers that check who is asking.
/// </summary>
public class AssignmentStore(AppDbContext db, CourseStore courses, IWebHostEnvironment env, Progression progression, Notifier notifier)
{
    public const int MaxFiles = 10;

    /// <summary>Text files small enough to preview in the grading window.</summary>
    private const long MaxPreviewBytes = 256 * 1024;

    private string Root => Path.Combine(env.ContentRootPath, "App_Data", "submissions");

    public string PathOf(SubmissionFile f) => Path.Combine(Root, f.SubmissionId.ToString(), f.StoredName);

    /// <summary>Removes a user's uploaded files from disk (their rows go with the user by cascade).</summary>
    public async Task DeleteUserFilesAsync(int userId)
    {
        DeleteFolders(await db.Submissions.Where(s => s.UserId == userId).Select(s => s.Id).ToListAsync());
    }

    /// <summary>Removes the upload folders of these submissions (before their rows are deleted).</summary>
    public void DeleteFolders(IEnumerable<int> submissionIds)
    {
        foreach (var dir in submissionIds.Select(id => Path.Combine(Root, id.ToString())).Where(Directory.Exists))
            Directory.Delete(dir, recursive: true);
    }

    public record SubmitResult(bool Ok, string? Error = null);

    /// <summary>
    /// First hand-in, or a new version after the teacher returned the work (old files are replaced).
    /// A submission waiting for review or already graded can't be changed.
    /// </summary>
    public async Task<SubmitResult> SubmitAsync(int userId, AssignmentEntity a, string? comment, IReadOnlyList<IFormFile> files, DateTime? due)
    {
        var sub = await db.Submissions.Include(s => s.Files).FirstOrDefaultAsync(s => s.AssignmentId == a.Id && s.UserId == userId);
        if (sub is { Status: "submitted" or "graded" }) return new(false, "locked");
        if (files.Count == 0) return new(false, "no-files");
        if (files.Count > MaxFiles) return new(false, "too-many");

        var allowed = a.Formats.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(f => f.ToLowerInvariant()).ToHashSet();
        foreach (var f in files)
        {
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (allowed.Count > 0 && !allowed.Contains(ext)) return new(false, "bad-type");
            if (f.Length > a.MaxMb * 1024L * 1024) return new(false, "too-big");
            if (f.Length == 0) return new(false, "empty");
        }

        if (sub == null)
        {
            db.Submissions.Add(sub = new SubmissionEntity { AssignmentId = a.Id, UserId = userId });
            await db.SaveChangesAsync();   // need the id for the folder
        }
        else
        {
            foreach (var old in sub.Files) File.Delete(PathOf(old));
            db.SubmissionFiles.RemoveRange(sub.Files);
            sub.Files.Clear();
        }

        var dir = Path.Combine(Root, sub.Id.ToString());
        Directory.CreateDirectory(dir);
        foreach (var f in files)
        {
            var stored = $"{Guid.NewGuid():N}{Path.GetExtension(f.FileName).ToLowerInvariant()}";
            await using (var s = File.Create(Path.Combine(dir, stored))) await f.CopyToAsync(s);
            sub.Files.Add(new SubmissionFile { FileName = Path.GetFileName(f.FileName), StoredName = stored, Size = f.Length });
        }

        sub.Comment = (comment ?? "").Trim() is { Length: > 1000 } c ? c[..1000] : (comment ?? "").Trim();
        sub.Status = "submitted";
        sub.SubmittedAt = DateTime.UtcNow;
        sub.Late = due < DateTime.UtcNow;
        sub.Score = null;
        sub.GradedAt = null;
        await db.SaveChangesAsync();

        // Handing the work in is what the assignment lesson asks for.
        if (a.LessonId is int lessonId) await courses.CompleteLessonAsync(userId, lessonId, a.CourseId);

        // The course author gets the work in their grading queue.
        var course = await db.Courses.Where(c => c.Id == a.CourseId).Select(c => new { c.TeacherId, c.Title }).FirstOrDefaultAsync();
        if (course?.TeacherId is int teacherId && teacherId != userId)
        {
            var student = await db.Users.Where(u => u.Id == userId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstAsync();
            await notifier.NotifyAsync(teacherId, "submission", new { student, title = a.Title, course = course.Title },
                $"/Teacher/Review/{sub.Id}", $"submission:{sub.Id}:{sub.SubmittedAt:O}");
        }
        return new(true);
    }

    // ------------------------------------------------------------------ grading

    /// <summary>
    /// Submissions a teacher may open: handed in on the courses they own, or by students of the sections they teach.
    /// An admin sees every queue.
    /// </summary>
    public IQueryable<SubmissionEntity> Reviewable(int teacherId, bool admin) =>
        admin ? db.Submissions
        : db.Submissions.Where(s => s.Assignment.Course.TeacherId == teacherId
            || db.Enrollments.Any(e => e.UserId == s.UserId && e.CourseId == s.Assignment.CourseId && e.SectionId != null
                && db.SectionTeachers.Any(t => t.SectionId == e.SectionId && t.UserId == teacherId)));

    /// <summary>
    /// Approves a grade: the work becomes "graded" and the student is paid XP in proportion to the score.
    /// Re-grading tops the award up to the new score but never takes XP back, so changing a grade can't be farmed.
    /// </summary>
    public async Task GradeAsync(SubmissionEntity sub, int score, string? feedback, int graderId, string graderName)
    {
        var a = sub.Assignment;
        sub.Score = Math.Clamp(score, 0, a.MaxScore);
        sub.Feedback = Clip(feedback, 4000);
        sub.Status = "graded";
        sub.GradedAt = DateTime.UtcNow;
        sub.GraderId = graderId;
        sub.GraderName = Clip(graderName, 200);
        await db.SaveChangesAsync();

        var prefix = $"assignment:{a.Id}:";
        var paid = await db.XpEvents.Where(x => x.UserId == sub.UserId && x.RefKey.StartsWith(prefix)).SumAsync(x => (int?)x.Amount) ?? 0;
        var earned = a.MaxScore == 0 ? a.Xp : (int)Math.Round(a.Xp * (double)sub.Score.Value / a.MaxScore);
        if (earned > paid)
            await progression.AwardAsync(sub.UserId, earned - paid, "assignment",
                $"{a.Title} — {sub.Score}/{a.MaxScore}", $"{prefix}{sub.Id}:{paid}");

        await notifier.NotifyAsync(sub.UserId, "graded",
            new { title = a.Title, score = sub.Score, max = a.MaxScore, teacher = sub.GraderName },
            $"/Student/Assignment/{a.Id}", $"graded:{sub.Id}:{sub.GradedAt:O}");
    }

    /// <summary>Sends the work back for rework: the student may upload a new version, the grade is cleared.</summary>
    public async Task ReturnAsync(SubmissionEntity sub, string? reason, int graderId, string graderName)
    {
        var a = sub.Assignment;
        sub.Status = "returned";
        sub.Feedback = Clip(reason, 4000);
        sub.Score = null;
        sub.GradedAt = DateTime.UtcNow;
        sub.GraderId = graderId;
        sub.GraderName = Clip(graderName, 200);
        await db.SaveChangesAsync();

        await notifier.NotifyAsync(sub.UserId, "returned", new { title = a.Title, feedback = sub.Feedback },
            $"/Student/Assignment/{a.Id}", $"returned:{sub.Id}:{sub.GradedAt:O}");
    }

    /// <summary>
    /// First readable text file of a submission, for the code window. Binary uploads (archives,
    /// PDFs, images) have nothing to show, so the window stays hidden.
    /// </summary>
    public (string Name, string Language, string Code)? Preview(IEnumerable<SubmissionFile> files)
    {
        foreach (var f in files)
        {
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (!TextLanguages.TryGetValue(ext, out var language) || f.Size is 0 or > MaxPreviewBytes) continue;
            var path = PathOf(f);
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            if (text.Contains('\0')) continue;   // mislabeled binary
            return (f.FileName, language, text.ReplaceLineEndings("\n").TrimEnd());
        }
        return null;
    }

    /// <summary>All readable text files of a submission (for the AI draft review), up to <paramref name="maxChars"/> in total.</summary>
    public List<(string Name, string Language, string Code)> TextFiles(IEnumerable<SubmissionFile> files, int maxChars = 60_000)
    {
        var list = new List<(string, string, string)>();
        var total = 0;
        foreach (var f in files)
        {
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (!TextLanguages.TryGetValue(ext, out var language) || f.Size is 0 or > MaxPreviewBytes || !File.Exists(PathOf(f))) continue;
            var text = File.ReadAllText(PathOf(f));
            if (text.Contains('\0') || total + text.Length > maxChars) continue;
            total += text.Length;
            list.Add((f.FileName, language, text.ReplaceLineEndings("\n").TrimEnd()));
        }
        return list;
    }

    private static readonly Dictionary<string, string> TextLanguages = new()
    {
        [".cs"] = "C#", [".sql"] = "SQL", [".py"] = "Python", [".js"] = "JavaScript", [".ts"] = "TypeScript",
        [".php"] = "PHP", [".java"] = "Java", [".go"] = "Go", [".rb"] = "Ruby", [".cpp"] = "C++", [".c"] = "C",
        [".html"] = "HTML", [".css"] = "CSS", [".json"] = "JSON", [".xml"] = "XML", [".yml"] = "YAML",
        [".yaml"] = "YAML", [".md"] = "Markdown", [".txt"] = "Text",
    };

    private static string? Clip(string? s, int max) =>
        (s ?? "").Trim() is { Length: > 0 } t ? (t.Length > max ? t[..max] : t) : null;
}
