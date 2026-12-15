using System.Text.Json;

namespace Game1.Services;

/// <summary>Browser settings kept on the server (User.Prefs): theme, interface switches and sound.
/// Each value is the raw localStorage string; ui and audio must be small JSON objects.</summary>
public static class UserPrefs
{
    private const int MaxValue = 600;
    private static readonly string[] Themes = ["light", "dark", "system"];

    /// <summary>The JSON to store, or null when a value is not acceptable.</summary>
    public static string? Build(long t, string? theme, string? ui, string? audio)
    {
        if (t <= 0) return null;
        if (theme != null && !Themes.Contains(theme)) return null;
        if (!IsSmallObject(ui) || !IsSmallObject(audio)) return null;
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["t"] = t, ["edu_theme"] = theme, ["edu_ui"] = ui, ["edu_audio"] = audio,
        });
    }

    private static bool IsSmallObject(string? value)
    {
        if (value == null) return true;
        if (value.Length > MaxValue) return false;
        try
        {
            using var doc = JsonDocument.Parse(value);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException) { return false; }
    }
}
