namespace Game1.Data.Courses;

// ------------------------------------------------------------------
// Demo course programmes, written as code so they live in git and are
// synced into the database on start (see CourseSeed). Lesson bodies use
// the small markup of Helpers/RichText: ## heading, - list, > tip, ```code```.
// Russian is the base text; each course also has a Kazakh and an English
// version with the same modules and lessons in the same order, and its
// own videos where a good one exists (otherwise the base video is shown).
// ------------------------------------------------------------------

public record CourseDef(string Title, string Subtitle, string Category, string Teacher, string Cover, string Icon,
    string Level, int Hours, string Description, string[] Outcomes, ModuleDef[] Modules, MaterialDef[] Materials);

public record ModuleDef(string Title, params LessonDef[] Lessons);

/// <summary>Type: video | article | test | assignment. VideoId is a YouTube id (checked to exist and allow embedding).</summary>
public record LessonDef(string Type, string Title, string Duration, string Body, string? VideoId = null);

/// <summary>Type: video | article.</summary>
public record MaterialDef(string Type, string Title, string Meta, string Body, string? VideoId = null);

/// <summary>A translation of a <see cref="CourseDef"/>: same modules, lessons and materials, same order.</summary>
public record CourseText(string Title, string Subtitle, string Description, string[] Outcomes, ModuleText[] Modules, MaterialText[] Materials);

public record ModuleText(string Title, params LessonText[] Lessons);

/// <summary>VideoId / Duration: this language's own video and its length; null keeps the base video.</summary>
public record LessonText(string Title, string Body, string? VideoId = null, string? Duration = null);

public record MaterialText(string Title, string Body, string? VideoId = null, string? Meta = null);

public static class Def
{
    public static string YouTube(string id) => $"https://www.youtube.com/watch?v={id}";

    public static LessonDef Video(string title, string videoId, string duration, string body) => new("video", title, duration, body, videoId);
    public static LessonDef Article(string title, string duration, string body) => new("article", title, duration, body);
    /// <summary>Questions live in TestSeed under the same title.</summary>
    public static LessonDef Test(string title) => new("test", title, "", TestBody);
    public static LessonDef Assignment(string title, string duration, string body) => new("assignment", title, duration, body);

    public static MaterialDef VideoMaterial(string title, string videoId, string duration, string body) => new("video", title, duration, body, videoId);
    public static MaterialDef Note(string title, string readTime, string body) => new("article", title, readTime, body);

    public const string TestBody = "Проверьте себя: ответьте на вопросы по урокам модуля. Тест засчитывается при результате от 70% — тогда урок отмечается пройденным.";
    public const string TestBodyKk = "Өзіңізді тексеріңіз: модуль сабақтары бойынша сұрақтарға жауап беріңіз. Тест 70%-дан жоғары нәтижемен есептеледі — сонда сабақ өтілді деп белгіленеді.";
    public const string TestBodyEn = "Check yourself: answer questions on the module's lessons. The quiz counts at 70% or more — then the lesson is marked as completed.";

    // Translation helpers: L(title, body[, videoId, duration]) for lessons, Q(title) for a quiz lesson.
    public static LessonText L(string title, string body, string? videoId = null, string? duration = null) => new(title, body, videoId, duration);
    public static LessonText QuizKk(string title) => new(title, TestBodyKk);
    public static LessonText QuizEn(string title) => new(title, TestBodyEn);
    public static MaterialText M(string title, string body, string? videoId = null, string? meta = null) => new(title, body, videoId, meta);
}

/// <summary>All demo courses, in catalog order, with their Kazakh and English versions.</summary>
public static class Catalog
{
    public static (CourseDef Ru, CourseText Kk, CourseText En)[] All =>
    [
        (PhpLaravel.Course, PhpLaravel.Kk, PhpLaravel.En),
        (Sql.Course, Sql.Kk, Sql.En),
        (JavaScript.Course, JavaScript.Kk, JavaScript.En),
        (PythonData.Course, PythonData.Kk, PythonData.En),
        (UxDesign.Course, UxDesign.Kk, UxDesign.En),
        (Algorithms.Course, Algorithms.Kk, Algorithms.En),
        (MachineLearning.Course, MachineLearning.Kk, MachineLearning.En),
        (EnglishForIt.Course, EnglishForIt.Kk, EnglishForIt.En),
    ];
}
