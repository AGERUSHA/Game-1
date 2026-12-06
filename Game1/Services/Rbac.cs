namespace Game1.Services;

/// <summary>
/// The permission matrix on Admin → Roles: built-in roles, permissions, default cells, plus the admin's
/// saved changes and extra roles from <see cref="PlatformSettings"/>. Cell values: y = full, n = denied, l = limited.
/// The matrix is enforced: AccessService.CanAsync / [RequirePermission] check it on grading, exporting, creating courses
/// and the dean's reports, for the account role plus the curator / class leader roles taken from the university structure.
/// </summary>
public static class Rbac
{
    public record Role(string Key, string[] Name, string En, bool System, bool Custom = false, string? Scope = null);
    /// <summary><see cref="Limited"/>: what "limited" means for that cell, ru / kk / en.</summary>
    public record Perm(string Key, string Icon, string[] Name, Dictionary<string, string> Defaults, Dictionary<string, string[]> Limited);

    public static readonly Role[] BuiltIn =
    [
        new("student", ["Студент", "Студент", "Student"], "Student", true),
        new("leader", ["Староста", "Топ басшысы", "Class leader"], "Class leader", false),
        new("teacher", ["Преподаватель", "Оқытушы", "Teacher"], "Instructor", true),
        new("curator", ["Куратор курса", "Курс кураторы", "Curator"], "Curator", false),
        new("dean", ["Деканат", "Деканат", "Dean's office"], "Dean office", false),
        new("admin", ["Администратор", "Әкімші", "Administrator"], "Root admin", true),
    ];

    private static Dictionary<string, string> D(string student, string leader, string teacher, string curator, string dean) =>
        new() { ["student"] = student, ["leader"] = leader, ["teacher"] = teacher, ["curator"] = curator, ["dean"] = dean, ["admin"] = "y" };

    public static readonly Perm[] Perms =
    [
        new("materials", "book-open", ["Материалы и AI-тьютор", "Материалдар және AI-тьютор", "Materials & AI tutor"], D("y", "y", "y", "y", "y"), []),
        new("submit", "clipboard-check", ["Сдача заданий и тесты", "Тапсырмалар мен тесттер", "Submit work & take tests"], D("y", "y", "l", "n", "n"),
            new() { ["teacher"] = ["Тест", "Тест", "Test"] }),
        new("grade", "star", ["Оценивание и AI-проверка кода", "Бағалау және AI-тексеру", "Grading & AI code review"], D("n", "l", "y", "y", "l"),
            new() { ["leader"] = ["Статусы", "Мәртебелер", "Statuses"], ["dean"] = ["Аудит", "Аудит", "Audit"] }),
        new("create", "layers", ["Создание курсов и тестов", "Курстар мен тесттер жасау", "Create courses & tests"], D("n", "n", "y", "y", "l"),
            new() { ["dean"] = ["Шаблоны", "Үлгілер", "Templates"] }),
        new("export", "file-down", ["Экспорт ведомостей", "Ведомость экспорты", "Export grade sheets"], D("n", "l", "y", "y", "y"),
            new() { ["leader"] = ["Сводка", "Жиынтық", "Summary"] }),
        new("accounts", "users", ["Учётные записи, группы, 2FA", "Аккаунттар, топтар, 2FA", "Accounts, groups, 2FA"], D("n", "n", "n", "l", "y"),
            new() { ["curator"] = ["Поток", "Ағын", "Cohort"] }),
        new("security", "shield-alert", ["Журнал безопасности", "Қауіпсіздік журналы", "Security log"], D("n", "n", "l", "l", "y"),
            new() { ["teacher"] = ["Курс", "Курс", "Course"], ["curator"] = ["Кафедра", "Кафедра", "Department"] }),
    ];

    public static Role[] Roles(PlatformConfig c) =>
    [
        .. BuiltIn,
        .. c.CustomRoles.Select(r => new Role(r.Key, [r.Name, r.Name, r.Name], r.BasedOn, false, true, r.Scope)),
    ];

    /// <summary>y / n / l for a cell: the admin's saved value, else the default (a custom role starts as a copy of its base).</summary>
    public static string Cell(PlatformConfig c, Perm p, string role)
    {
        if (role == "admin") return "y";   // the root admin always keeps every right
        if (c.Permissions.TryGetValue($"{p.Key}|{role}", out var v) && v is "y" or "n" or "l") return v;
        if (p.Defaults.TryGetValue(role, out var d)) return d;
        var custom = c.CustomRoles.FirstOrDefault(r => r.Key == role);
        return custom != null && custom.BasedOn != role ? Cell(c, p, custom.BasedOn) : "n";
    }

    /// <summary>Text on a "limited" cell: the built-in explanation if there is one, else "Ltd.".</summary>
    public static string LimitedText(Perm p, string role, LangService L) =>
        p.Limited.TryGetValue(role, out var t) ? L.T(t[0], t[1], t[2]) : L.T("Огр.", "Шект.", "Ltd.");

    public static bool IsRole(PlatformConfig c, string key) => key != "admin" && Roles(c).Any(r => r.Key == key);
    public static bool IsPerm(string key) => Perms.Any(p => p.Key == key);
}
