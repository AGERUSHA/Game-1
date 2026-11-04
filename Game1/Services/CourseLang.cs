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
/// cookie ({"3":"kk"}) for a visitor who is not. With no choice the course opens in the
/// interface language, which is how the site behaved before.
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
    private readonly Dictionary<int, string[]> available = [];

    /// <summary>Every choice of the current user (or visitor), by course id.</summary>
    private Dictionary<int, string> Chosen()
    {
        if (chosen != null) return chosen;
        if (UserId is int uid)
            return chosen = db.CourseLanguages.AsNoTracking().Where(x => x.UserId == uid)
                .Select(x => new { x.CourseId, x.Locale }).ToList()
                .Where(x => IsLocale(x.Locale)).ToDictionary(x => x.CourseId, x => x.Locale);
        return chosen = ReadCookie();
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

    /// <summary>The language this course is read in: the saved choice, else the interface language.</summary>
    public string For(int courseId) => Chosen().GetValueOrDefault(courseId, l.Current);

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
        if (available.TryGetValue(courseId, out var cached)) return cached;
        var json = db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => c.I18n).FirstOrDefault();
        var t = ContentText.Parse(json);
        return available[courseId] =
            [.. Locales.Where(x => x == "ru" || t.GetValueOrDefault(x)?.GetValueOrDefault("Title") is { Length: > 0 })];
    }

    public bool Has(int courseId, string locale) => Available(courseId).Contains(locale);

    /// <summary>Lessons translated into this language, out of all the course's lessons (for the studio).</summary>
    public (int Done, int Total) Coverage(int courseId, string locale)
    {
        var lessons = db.Lessons.AsNoTracking().Where(x => x.Module.CourseId == courseId).Select(x => x.I18n).ToList();
        if (locale == "ru") return (lessons.Count, lessons.Count);
        var done = lessons.Count(j => ContentText.Field(j, locale, "Body") is { Length: > 0 });
        return (done, lessons.Count);
    }

    /// <summary>Name of a language in its own words, for the switcher.</summary>
    public static string Name(string locale) => locale switch { "kk" => "Қазақша", "en" => "English", _ => "Русский" };

    /// <summary>Course text in the language of that course (not of the interface).</summary>
    public string X(int courseId, string? text) => content.X(text, For(courseId));
}
