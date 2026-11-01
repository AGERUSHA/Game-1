using Game1.Data.Courses;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Data;

/// <summary>
/// Writes the demo catalog (Data/Courses) into the database on every start.
/// Courses, modules, lessons and materials are matched by title and updated in place, so
/// ids stay the same and student progress, tests and submissions survive a content update.
/// Only demo courses (no author account) are touched; teachers' own courses are never changed.
/// </summary>
public static class CourseSeed
{
    public static void Run(AppDbContext db)
    {
        foreach (var def in Catalog.All) Sync(db, def);
        db.SaveChanges();
    }

    private static void Sync(AppDbContext db, CourseDef d)
    {
        var c = db.Courses
            .Include(x => x.Modules).ThenInclude(m => m.Lessons)
            .Include(x => x.Materials)
            .FirstOrDefault(x => x.Title == d.Title && x.TeacherId == null);
        if (c == null)
        {
            // Not found: either a fresh database, or an admin took the course over (gave it an author) — then leave it be.
            if (db.Courses.Any(x => x.Title == d.Title)) return;
            c = new CourseEntity { Title = d.Title };
            db.Courses.Add(c);
        }
        else if (c.EditedAt != null) return;   // changed in the course studio: the admin's version wins

        c.Subtitle = d.Subtitle; c.Category = d.Category; c.TeacherName = d.Teacher;
        c.Cover = d.Cover; c.Icon = d.Icon; c.Level = d.Level; c.Hours = d.Hours;
        c.Description = d.Description; c.Outcomes = string.Join('\n', d.Outcomes);
        c.Status = "published";

        var lessons = c.Modules.SelectMany(m => m.Lessons).ToList();
        for (var mi = 0; mi < d.Modules.Length; mi++)
        {
            var md = d.Modules[mi];
            var module = c.Modules.FirstOrDefault(m => m.Title == md.Title);
            if (module == null) c.Modules.Add(module = new ModuleEntity { Title = md.Title });
            module.Order = mi;

            for (var li = 0; li < md.Lessons.Length; li++)
            {
                var ld = md.Lessons[li];
                var lesson = lessons.FirstOrDefault(l => l.Title == ld.Title);
                if (lesson == null) lessons.Add(lesson = new LessonEntity { Title = ld.Title, Duration = ld.Duration });
                if (lesson.Module != module)
                {
                    lesson.Module?.Lessons.Remove(lesson);
                    module.Lessons.Add(lesson);
                    lesson.Module = module;
                }
                lesson.Order = li;
                lesson.Type = ld.Type;
                lesson.Body = ld.Body;
                lesson.VideoUrl = ld.VideoId is { } id ? Def.YouTube(id) : null;
                // A test's duration is its question count, written by TestSeed.
                if (ld.Type != "test") lesson.Duration = ld.Duration;
            }
        }

        // Modules dropped from the programme go after the current ones (kept: they may hold progress).
        var extra = d.Modules.Length;
        foreach (var m in c.Modules.Where(m => d.Modules.All(md => md.Title != m.Title)).OrderBy(m => m.Order))
            m.Order = extra++;

        foreach (var md in d.Materials)
        {
            var mat = c.Materials.FirstOrDefault(m => m.Title == md.Title);
            if (mat == null) c.Materials.Add(mat = new MaterialEntity { Title = md.Title });
            mat.Type = md.Type; mat.Meta = md.Meta; mat.Body = md.Body;
            mat.VideoUrl = md.VideoId is { } id ? Def.YouTube(id) : null;
        }
    }
}
