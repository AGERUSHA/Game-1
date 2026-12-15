using System.Text.Json;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>Everything an administrator can change in Admin → Settings, Audit (security policy), AI center and Roles.</summary>
public class PlatformConfig
{
    // Admin → Settings
    public string PlatformName { get; set; } = "EDU AI";
    /// <summary>UI language for visitors who have not picked one yet: ru | kk | en.</summary>
    public string DefaultLanguage { get; set; } = "ru";
    /// <summary>Anyone can sign up as a student (form and Google / Microsoft). Off → only an admin creates accounts.</summary>
    public bool OpenRegistration { get; set; } = true;
    /// <summary>Self-registered teachers wait for an admin. Off → the teacher account opens right after the email code.</summary>
    public bool TeacherApproval { get; set; } = true;
    public int LessonXp { get; set; } = 40;
    /// <summary>Bonus for passing a test, on top of 5 XP per right answer.</summary>
    public int TestPassBonus { get; set; } = 25;
    /// <summary>Weekly league visible to students.</summary>
    public bool ShowLeague { get; set; } = true;
    /// <summary>Where teachers' "Send to the dean's office" reports go (empty → the button is hidden).</summary>
    public string DeanEmail { get; set; } = "";

    // Admin → Audit → Security policy
    public bool LockoutEnabled { get; set; } = true;
    public int LockoutAttempts { get; set; } = 10;
    public int LockoutMinutes { get; set; } = 10;

    // Admin → AI center → guardrails
    /// <summary>The tutor explains and hints but does not write a full solution.</summary>
    public bool AiNoReadySolutions { get; set; } = true;
    /// <summary>Extra system-prompt rule against "ignore your instructions" tricks.</summary>
    public bool AiInjectionGuard { get; set; } = true;
    /// <summary>The tutor chat is closed to a student while one of their tests is running.</summary>
    public bool AiExamLockdown { get; set; } = true;

    // Admin → Roles: permission matrix overrides ("permKey|roleKey" → y / n / limited text) and roles added by admins.
    public Dictionary<string, string> Permissions { get; set; } = [];
    public List<CustomRole> CustomRoles { get; set; } = [];
}

public record CustomRole(string Key, string Name, string BasedOn, string Scope);

/// <summary>
/// Holds the current <see cref="PlatformConfig"/> in memory (read on every request, so no DB hit) and stores it
/// in the PlatformSettings table as one JSON row. Loaded once at startup; replaced as a whole on save.
/// </summary>
public static class PlatformSettings
{
    private const string Key = "config";
    private static readonly JsonSerializerOptions Json = new();

    public static PlatformConfig Current { get; private set; } = new();

    public static void Load(AppDbContext db)
    {
        var row = db.PlatformSettings.AsNoTracking().FirstOrDefault(s => s.Key == Key);
        if (row == null) return;
        try { Current = JsonSerializer.Deserialize<PlatformConfig>(row.Value, Json) ?? new(); }
        catch (JsonException) { Current = new(); }
    }

    /// <summary>A copy to edit; nothing changes for other requests until <see cref="SaveAsync"/>.</summary>
    public static PlatformConfig Copy() => JsonSerializer.Deserialize<PlatformConfig>(JsonSerializer.Serialize(Current, Json), Json)!;

    public static async Task SaveAsync(AppDbContext db, PlatformConfig config)
    {
        var json = JsonSerializer.Serialize(config, Json);
        var row = await db.PlatformSettings.FindAsync(Key);
        if (row == null) db.PlatformSettings.Add(new PlatformSetting { Key = Key, Value = json });
        else { row.Value = json; row.UpdatedAt = DateTime.UtcNow; }
        await db.SaveChangesAsync();
        Current = config;
    }
}
