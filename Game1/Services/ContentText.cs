using System.Text.Json;
using System.Text.RegularExpressions;
using Game1.Data;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Course content in three languages. Russian (the author's text) is stored in the entity fields;
/// Kazakh and English live in each entity's I18n JSON: {"kk":{"Title":"…","Body":"…"},"en":{…}}.
/// For display, every base text is looked up in one in-memory map built from all I18n columns,
/// so any place that shows a course, lesson, test or question title just calls <see cref="X"/>.
/// The map is rebuilt lazily after <see cref="Invalidate"/> (the course studio calls it on every save).
/// </summary>
public partial class ContentText(IServiceScopeFactory scopes)
{
    public static readonly string[] Translated = ["kk", "en"];

    private Dictionary<string, Dictionary<string, string>>? map;
    private readonly Lock gate = new();

    public void Invalidate() { lock (gate) map = null; }

    /// <summary>The text in <paramref name="lang"/>, or the original when there is no translation.</summary>
    public string X(string? text, string lang)
    {
        if (string.IsNullOrEmpty(text) || lang == "ru") return text ?? "";
        return Map().TryGetValue(text, out var t) && t.TryGetValue(lang, out var v) && v.Length > 0 ? v : text;
    }

    public string? XN(string? text, string lang) => text == null ? null : X(text, lang);

    // ------------------------------------------------------------------ I18n JSON

    public static Dictionary<string, Dictionary<string, string>> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    public static string? Field(string? json, string lang, string field) =>
        lang == "ru" ? null : Parse(json).GetValueOrDefault(lang)?.GetValueOrDefault(field) is { Length: > 0 } v ? v : null;

    /// <summary>Serialises translations, dropping empty values (null when nothing is left).</summary>
    public static string? Write(Dictionary<string, Dictionary<string, string>> t)
    {
        var clean = t.Where(l => Translated.Contains(l.Key))
            .Select(l => (l.Key, Fields: l.Value.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToDictionary(f => f.Key, f => f.Value.Replace("\r", "").Trim())))
            .Where(l => l.Fields.Count > 0).ToDictionary(l => l.Key, l => l.Fields);
        return clean.Count == 0 ? null : JsonSerializer.Serialize(clean, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    // ------------------------------------------------------------------ the map

    private Dictionary<string, Dictionary<string, string>> Map()
    {
        var m = map;
        if (m != null) return m;
        lock (gate)
        {
            if (map != null) return map;
            using var scope = scopes.CreateScope();
            return map = Build(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }
    }

    private static Dictionary<string, Dictionary<string, string>> Build(AppDbContext db)
    {
        var result = new Dictionary<string, Dictionary<string, string>>();
        void Add(string? baseText, string lang, string? text)
        {
            if (string.IsNullOrEmpty(baseText) || string.IsNullOrEmpty(text) || baseText == text) return;
            if (!result.TryGetValue(baseText, out var langs)) result[baseText] = langs = [];
            langs.TryAdd(lang, text);
        }
        void AddAll(string? json, params (string Field, string? Base)[] fields)
        {
            foreach (var (lang, values) in Parse(json))
                foreach (var (field, baseText) in fields)
                    Add(baseText, lang, values.GetValueOrDefault(field));
        }

        foreach (var (term, kk, en) in Terms) { Add(term, "kk", kk); Add(term, "en", en); }

        foreach (var c in db.Courses.AsNoTracking().Where(c => c.I18n != null).Select(c => new { c.I18n, c.Title, c.Subtitle, c.Description, c.Outcomes }))
            AddAll(c.I18n, ("Title", c.Title), ("Subtitle", c.Subtitle), ("Description", c.Description), ("Outcomes", c.Outcomes));
        foreach (var m in db.Modules.AsNoTracking().Where(m => m.I18n != null).Select(m => new { m.I18n, m.Title }))
            AddAll(m.I18n, ("Title", m.Title));
        foreach (var l in db.Lessons.AsNoTracking().Where(l => l.I18n != null).Select(l => new { l.I18n, l.Title, l.Body }))
        {
            AddAll(l.I18n, ("Title", l.Title), ("Body", l.Body));
            // Quizzes and assignments are titled after their lesson without the "Тест: " / "Практика: " prefix.
            foreach (var (lang, values) in Parse(l.I18n))
                if (values.GetValueOrDefault("Title") is { } t)
                    Add(StripPrefix(l.Title), lang, StripPrefix(t));
        }
        foreach (var m in db.Materials.AsNoTracking().Where(m => m.I18n != null).Select(m => new { m.I18n, m.Title, m.Body, m.Meta }))
            AddAll(m.I18n, ("Title", m.Title), ("Body", m.Body), ("Meta", m.Meta));
        foreach (var q in db.Questions.AsNoTracking().Where(q => q.I18n != null).Select(q => new { q.I18n, q.Text, q.Options, q.Explanation, q.Topic }))
            AddAll(q.I18n, ("Text", q.Text), ("Options", q.Options), ("Explanation", q.Explanation), ("Topic", q.Topic));
        foreach (var (front, back, kk, en) in DeckSeed.Translations())
        {
            Add(front, "kk", kk.Front); Add(back, "kk", kk.Back);
            Add(front, "en", en.Front); Add(back, "en", en.Back);
        }
        return result;
    }

    public static string StripPrefix(string title) => PrefixRe().Replace(title, "");

    [GeneratedRegex(@"^(Тест|Quiz|Практика|Practice|Тапсырма)\s*:\s*")]
    private static partial Regex PrefixRe();

    // ------------------------------------------------------------------ fixed terms

    /// <summary>Levels and categories of the catalog, and other short words stored in Russian.</summary>
    private static readonly (string Ru, string Kk, string En)[] Terms =
    [
        ("Начальный", "Бастапқы", "Beginner"), ("Средний", "Орташа", "Intermediate"), ("Продвинутый", "Жоғары", "Advanced"),
        ("Программирование", "Бағдарламалау", "Programming"), ("Базы данных", "Деректер базасы", "Databases"),
        ("Дизайн", "Дизайн", "Design"), ("Искусственный интеллект", "Жасанды интеллект", "Artificial intelligence"),
        ("Языки", "Тілдер", "Languages"), ("Кибербезопасность", "Киберқауіпсіздік", "Cybersecurity"),
        ("Модуль 1", "1-модуль", "Module 1"),
    ];

    /// <summary>"10 мин", "8 вопр.", "1.5 ч", "5 мин чтения", "24 слайда" in the UI language.</summary>
    public static string Duration(string? d, string lang)
    {
        if (string.IsNullOrEmpty(d) || lang == "ru") return d ?? "";
        var kk = lang == "kk";
        d = ReadRe().Replace(d, kk ? "$1 мин оқу" : "$1 min read");
        d = QuestionsRe().Replace(d, kk ? "$1 сұрақ" : "$1 questions");
        d = SlidesRe().Replace(d, kk ? "$1 слайд" : "$1 slides");
        d = HoursRe().Replace(d, kk ? "$1 сағ" : "$1 h");
        d = MinutesRe().Replace(d, kk ? "$1 мин" : "$1 min");
        return d;
    }

    [GeneratedRegex(@"(\d+) мин чтения")] private static partial Regex ReadRe();
    [GeneratedRegex(@"(\d+) вопр\.")] private static partial Regex QuestionsRe();
    [GeneratedRegex(@"(\d+) слайд(ов|а)?")] private static partial Regex SlidesRe();
    [GeneratedRegex(@"(\d+(?:[.,]\d+)?) ч\b")] private static partial Regex HoursRe();
    [GeneratedRegex(@"(\d+) мин\b")] private static partial Regex MinutesRe();
}
