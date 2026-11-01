namespace Game1.Data.Courses;

// ------------------------------------------------------------------
// Demo course programmes, written as code so they live in git and are
// synced into the database on start (see CourseSeed). Lesson bodies use
// the small markup of Helpers/RichText: ## heading, - list, > tip, ```code```.
// ------------------------------------------------------------------

public record CourseDef(string Title, string Subtitle, string Category, string Teacher, string Cover, string Icon,
    string Level, int Hours, string Description, string[] Outcomes, ModuleDef[] Modules, MaterialDef[] Materials);

public record ModuleDef(string Title, params LessonDef[] Lessons);

/// <summary>Type: video | article | test | assignment. VideoId is a YouTube id (checked to exist and allow embedding).</summary>
public record LessonDef(string Type, string Title, string Duration, string Body, string? VideoId = null);

/// <summary>Type: video | article.</summary>
public record MaterialDef(string Type, string Title, string Meta, string Body, string? VideoId = null);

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
}

/// <summary>All demo courses, in catalog order.</summary>
public static class Catalog
{
    public static CourseDef[] All =>
    [
        PhpLaravel.Course,
        Sql.Course,
        JavaScript.Course,
        PythonData.Course,
        UxDesign.Course,
        Algorithms.Course,
        MachineLearning.Course,
        EnglishForIt.Course,
    ];
}
