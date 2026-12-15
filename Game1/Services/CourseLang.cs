using System.Security.Claims;
using System.Text.Json;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// The content language of a course (kk | ru | en), chosen per user and per course and kept
/// apart from the UI language of <see cref="LangService"/>: switching the interface to Russian
/// does not move a course a student reads in Kazakh.
///
/// Where the choice lives: in CourseLanguages for a signed-in user, in the "edu_course_lang"
/// cookie ({"3":"kk"}) for a visitor who is not. A course is pinned to a language the first
/// time it is enrolled in or opened (<see cref="EnsureAsync"/>); after that the interface
/// language never moves it. Only a never-opened course in the catalog follows the interface.
/// </summary>
public class CourseLang(IHttpContextAccessor http, AppDbContext db, LangService l, ContentText content)
{
    public const string CookieName = "edu_course_lang";

    public static readonly string[] Locales = ["kk", "ru", "en"];

    public static bool IsLocale(string? locale) => locale != null && Locales.Contains(locale);

    private ClaimsPrincipal? Principal => http.HttpContext?.User;
    private int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    // One read per request: a page shows a course, its curriculum, its tests…
    private Dictionary<int, string>? chosen;
    private Dictionary<int, string[]>? available;

    /// <summary>Every choice of the current user (or visitor), by course id.</summary>
    private Dictionary<int, string> Chosen()
    {
        if (chosen != null) return chosen;
        if (UserId is not int uid) return chosen = ReadCookie();

        chosen = db.CourseLanguages.AsNoTracking().Where(x => x.UserId == uid)
            .Select(x => new { x.CourseId, x.Locale }).ToList()
            .Where(x => IsLocale(x.Locale)).ToDictionary(x => x.CourseId, x => x.Locale);

        // Enrollments made before languages were pinned: pin them once, in the language they were read in.
        var unpinned = db.Enrollments.Where(e => e.UserId == uid && !db.CourseLanguages.Any(x => x.UserId == uid && x.CourseId == e.CourseId))
            .Select(e => e.CourseId).ToList();
        foreach (var id in unpinned)
        {
            var locale = chosen[id] = Default(id);
            // Raw insert: leaves the request's change tracker alone and skips a row a parallel request just wrote.
            db.Database.ExecuteSql($"""
                INSERT INTO CourseLanguages (UserId, CourseId, Locale, ChosenAt)
                SELECT {uid}, {id}, {locale}, {DateTime.UtcNow}
                WHERE NOT EXISTS (SELECT 1 FROM CourseLanguages WHERE UserId = {uid} AND CourseId = {id})
                """);
        }
        return chosen;
    }

    private Dictionary<int, string> ReadCookie()
    {
        var raw = http.HttpContext?.Request.Cookies[CookieName];
        if (string.IsNullOrWhiteSpace(raw)) return [];
        try
        {
            return (JsonSerializer.Deserialize<Dictionary<string, string>>(raw) ?? [])
                .Where(kv => int.TryParse(kv.Key, out _) && IsLocale(kv.Value))
                .ToDictionary(kv => int.Parse(kv.Key), kv => kv.Value);
        }
        catch (JsonException) { return []; }
    }

    /// <summary>The language this course is read in: the saved choice, else <see cref="Default"/> (catalog preview).</summary>
    public string For(int courseId) => Chosen().TryGetValue(courseId, out var v) ? v : Default(courseId);

    /// <summary>First language of a course: the interface language when the course has it, else the original Russian.</summary>
    public string Default(int courseId) => Has(courseId, l.Current) ? l.Current : "ru";

    /// <summary>Pins the course to its current language unless a choice is already saved (enroll, first open).</summary>
    public async Task EnsureAsync(int courseId)
    {
        if (!IsChosen(courseId)) await SetAsync(courseId, Default(courseId));
    }

    /// <summary>True when the user picked this course's language themselves.</summary>
    public bool IsChosen(int courseId) => Chosen().ContainsKey(courseId);

    /// <summary>Saves the choice: in the database when signed in, in the cookie otherwise.</summary>
    public async Task SetAsync(int courseId, string locale)
    {
        if (!IsLocale(locale)) return;
        Chosen()[courseId] = locale;

        if (UserId is int uid)
        {
            var row = await db.CourseLanguages.FirstOrDefaultAsync(x => x.UserId == uid && x.CourseId == courseId);
            if (row == null) db.CourseLanguages.Add(new CourseLanguage { UserId = uid, CourseId = courseId, Locale = locale });
            else { row.Locale = locale; row.ChosenAt = DateTime.UtcNow; }
            await db.SaveChangesAsync();
            return;
        }

        var all = ReadCookie();
        all[courseId] = locale;
        http.HttpContext?.Response.Cookies.Append(CookieName,
            JsonSerializer.Serialize(all.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, Path = "/" });
    }

    // ------------------------------------------------------------------ what is translated

    /// <summary>
    /// The languages this course is actually written in: Russian (the author's text) plus every
    /// language whose translation of the course exists. Lessons are counted in <see cref="Coverage"/>.
    /// </summary>
    public string[] Available(int courseId)
    {
        // All courses in one query: a catalog page asks for every card.
        available ??= db.Courses.AsNoTracking().Select(c => new { c.Id, c.I18n }).ToList().ToDictionary(c => c.Id, c =>
        {
            var t = ContentText.Parse(c.I18n);
            return Locales.Where(x => x == "ru" || t.GetValueOrDefault(x)?.GetValueOrDefault("Title") is { Length: > 0 }).ToArray();
        });
        return available.GetValueOrDefault(courseId, ["ru"]);
    }

    /// <summary>True when this lesson has its own text in the language (Russian always does).</summary>
    public static bool LessonHas(string? lessonI18n, string locale) =>
        locale == "ru" || ContentText.Field(lessonI18n, locale, "Body") is { Length: > 0 };

    /// <summary>"KZ" / "RU" / "EN" for badges.</summary>
    public static string Code(string locale) => locale switch { "kk" => "KZ", "en" => "EN", _ => "RU" };

    public bool Has(int courseId, string locale) => Available(courseId).Contains(locale);

    private readonly Dictionary<int, List<string?>> lessonI18n = [];

    /// <summary>Lessons translated into this language, out of all the course's lessons.</summary>
    public (int Done, int Total) Coverage(int courseId, string locale)
    {
        if (!lessonI18n.TryGetValue(courseId, out var lessons))
            lessonI18n[courseId] = lessons = db.Lessons.AsNoTracking().Where(x => x.Module.CourseId == courseId).Select(x => x.I18n).ToList();
        if (locale == "ru") return (lessons.Count, lessons.Count);
        var done = lessons.Count(j => LessonHas(j, locale));
        return (done, lessons.Count);
    }

    /// <summary>Name of a language in its own words, for the switcher.</summary>
    public static string Name(string locale) => locale switch { "kk" => "Қазақша", "en" => "English", _ => "Русский" };

    /// <summary>Course text in the language of that course (not of the interface).</summary>
    public string X(int courseId, string? text) => content.X(text, For(courseId));
}
