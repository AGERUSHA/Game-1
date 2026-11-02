using Game1.Data.Courses;
using Game1.Models;
using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Data;

/// <summary>
/// Writes the demo catalog (Data/Courses) into the database on every start.
/// Courses, modules, lessons and materials are matched by title and updated in place, so
/// ids stay the same and student progress, tests and submissions survive a content update.
/// The Kazakh and English versions go to each entity's I18n column (see Services/ContentText).
/// Only demo courses (no author account) are touched; teachers' own courses are never changed.
/// </summary>
public static class CourseSeed
{
    public static void Run(AppDbContext db)
    {
        foreach (var (ru, kk, en) in Catalog.All)
        {
            Check(ru, kk, "kk");
            Check(ru, en, "en");
            Sync(db, ru, new() { ["kk"] = kk, ["en"] = en });
        }
        db.SaveChanges();
    }

    /// <summary>A translation must mirror the course exactly — otherwise texts would land on the wrong lessons.</summary>
    private static void Check(CourseDef d, CourseText t, string lang)
    {
        var shape = string.Join(",", d.Modules.Select(m => m.Lessons.Length)) + "|" + d.Materials.Length;
        var other = string.Join(",", t.Modules.Select(m => m.Lessons.Length)) + "|" + t.Materials.Length;
        if (shape != other)
            throw new InvalidOperationException($"Course «{d.Title}»: the {lang} version has lessons {other}, expected {shape}.");
    }

    private static void Sync(AppDbContext db, CourseDef d, Dictionary<string, CourseText> texts)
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
        c.I18n = I18n(texts, t => new()
        {
            ["Title"] = t.Title, ["Subtitle"] = t.Subtitle, ["Description"] = t.Description, ["Outcomes"] = string.Join('\n', t.Outcomes),
        });

        var lessons = c.Modules.SelectMany(m => m.Lessons).ToList();
        for (var mi = 0; mi < d.Modules.Length; mi++)
        {
            var md = d.Modules[mi];
            var module = c.Modules.FirstOrDefault(m => m.Title == md.Title);
            if (module == null) c.Modules.Add(module = new ModuleEntity { Title = md.Title });
            module.Order = mi;
            module.I18n = I18n(texts, t => new() { ["Title"] = t.Modules[mi].Title });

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
                lesson.I18n = I18n(texts, t => t.Modules[mi].Lessons[li] is var lt ? new()
                {
                    ["Title"] = lt.Title, ["Body"] = lt.Body,
                    ["VideoUrl"] = lt.VideoId is { } v ? Def.YouTube(v) : "", ["Duration"] = lt.Duration ?? "",
                } : []);
            }
        }

        // Modules dropped from the programme go after the current ones (kept: they may hold progress).
        var extra = d.Modules.Length;
        foreach (var m in c.Modules.Where(m => d.Modules.All(md => md.Title != m.Title)).OrderBy(m => m.Order))
            m.Order = extra++;

        for (var i = 0; i < d.Materials.Length; i++)
        {
            var md = d.Materials[i];
            var mat = c.Materials.FirstOrDefault(m => m.Title == md.Title);
            if (mat == null) c.Materials.Add(mat = new MaterialEntity { Title = md.Title });
            mat.Type = md.Type; mat.Meta = md.Meta; mat.Body = md.Body;
            mat.VideoUrl = md.VideoId is { } id ? Def.YouTube(id) : null;
            mat.I18n = I18n(texts, t => t.Materials[i] is var mt ? new()
            {
                ["Title"] = mt.Title, ["Body"] = mt.Body,
                ["VideoUrl"] = mt.VideoId is { } v ? Def.YouTube(v) : "", ["Meta"] = mt.Meta ?? "",
            } : []);
        }
    }

    private static string? I18n(Dictionary<string, CourseText> texts, Func<CourseText, Dictionary<string, string>> fields) =>
        ContentText.Write(texts.ToDictionary(t => t.Key, t => fields(t.Value)));
}
