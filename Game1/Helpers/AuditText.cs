using Game1.Models;
using Game1.Services;

namespace Game1.Helpers;

/// <summary>Turns an <see cref="AuditEvent"/> into an icon, a colour and a sentence in the current UI language.</summary>
public static class AuditText
{
    public record Line(string Icon, string Tone, string Text);

    public static Line Describe(AuditEvent e, LangService L)
    {
        var d = e.Detail ?? "";
        string With(string text) => d.Length > 0 ? $"{text}: {d}" : text;
        return e.Action switch
        {
            "login" => new("log-in", "success", d switch
            {
                "password" => L.T("Вход по паролю", "Құпиясөзбен кіру", "Signed in with password"),
                "dev" => L.T("Быстрый вход (режим разработки)", "Жылдам кіру (әзірлеу режимі)", "Quick sign-in (development)"),
                _ => L.T($"Вход через {d}", $"{d} арқылы кіру", $"Signed in with {d}"),
            }),
            "login_failed" => new("user-x", "warning", d == "unknown"
                ? L.T("Попытка входа в несуществующий аккаунт", "Жоқ аккаунтқа кіру әрекеті", "Sign-in attempt for an account that doesn't exist")
                : L.T("Неверный пароль при входе", "Кіру кезінде құпиясөз қате", "Wrong password at sign-in")),
            "lockout" => new("lock", "error", L.T($"Аккаунт заблокирован на {d} мин. — слишком много неверных паролей",
                $"Аккаунт {d} мин. бұғатталды — қате құпиясөздер тым көп", $"Account locked for {d} min — too many wrong passwords")),
            "registered" => new("user-plus", "info", L.T($"Регистрация ({d})", $"Тіркелу ({d})", $"Signed up ({d})")),
            "password_reset" => new("key", "warning", L.T("Пароль сброшен по коду из письма", "Құпиясөз хаттағы код арқылы қалпына келтірілді", "Password reset with the emailed code")),

            "user_created" => new("user-plus", "primary", With(L.T("Админ создал пользователя", "Әкімші пайдаланушы жасады", "Admin created a user"))),
            "role_changed" => new("key-round", "primary", With(L.T("Роль изменена", "Рөл өзгертілді", "Role changed"))),
            "user_blocked" => new("user-cog", "error", With(L.T("Пользователь заблокирован", "Пайдаланушы бұғатталды", "User blocked"))),
            "user_unblocked" => new("user-check", "success", With(L.T("Пользователь разблокирован", "Пайдаланушы бұғаттан шығарылды", "User unblocked"))),
            "user_deleted" => new("user-minus", "error", With(L.T("Пользователь удалён", "Пайдаланушы жойылды", "User deleted"))),
            "teacher_approved" => new("badge-check", "success", With(L.T("Преподаватель одобрен", "Оқытушы мақұлданды", "Teacher approved"))),
            "email_confirmed" => new("mail-check", "info", With(L.T("Админ подтвердил email", "Әкімші email-ді растады", "Admin confirmed the email"))),
            "sessions_ended" => new("log-out", "warning", With(L.T("Сессии пользователя завершены", "Пайдаланушы сессиялары аяқталды", "User sessions ended"))),
            "rbac_saved" => new("shield-check", "primary", L.T($"Матрица прав сохранена, изменено ячеек: {d}", $"Құқықтар матрицасы сақталды, өзгерген ұяшықтар: {d}", $"Permission matrix saved, cells changed: {d}")),
            "role_created" => new("key-round", "primary", With(L.T("Создана роль", "Рөл жасалды", "Role created"))),
            "role_deleted" => new("trash-2", "warning", With(L.T("Удалена роль", "Рөл жойылды", "Role deleted"))),

            "graded" => new("star", "success", With(L.T("Оценка утверждена", "Баға бекітілді", "Grade approved"))),
            "returned" => new("undo-2", "warning", With(L.T("Работа возвращена на доработку", "Жұмыс пысықтауға қайтарылды", "Work returned for rework"))),

            "users_imported" => new("file-spreadsheet", "primary", With(L.T("Импорт пользователей из CSV", "CSV-ден пайдаланушыларды импорттау", "Users imported from CSV"))),
            "teacher_message" => new("send", "info", With(L.T("Преподаватель написал студенту", "Оқытушы студентке жазды", "Teacher messaged a student"))),
            "course_invite" => new("mail-plus", "info", With(L.T("Приглашения на курс", "Курсқа шақырулар", "Course invitations"))),
            "report_exported" => new("file-down", "info", L.T($"Выгружен отчёт ({Q(d, "kind")}, {Q(d, "format").ToUpperInvariant()})", $"Есеп жүктелді ({Q(d, "kind")}, {Q(d, "format").ToUpperInvariant()})", $"Report exported ({Q(d, "kind")}, {Q(d, "format").ToUpperInvariant()})")),
            "report_sent" => new("send", "info", L.T($"Отчёт отправлен в деканат ({Q(d, "kind")}) → {Q(d, "to")}", $"Есеп деканатқа жіберілді ({Q(d, "kind")}) → {Q(d, "to")}", $"Report sent to the dean's office ({Q(d, "kind")}) → {Q(d, "to")}")),
            "audit_exported" => new("file-down", "info", L.T($"Журнал выгружен в CSV за {d} дн.", $"Журнал CSV-ге {d} күнге жүктелді", $"Audit log exported to CSV, {d} days")),

            "settings_saved" => new("settings", "primary", L.T("Изменены настройки системы", "Жүйе баптаулары өзгертілді", "System settings changed")),
            "policy_saved" => new("shield-check", "primary", With(L.T("Изменена политика безопасности", "Қауіпсіздік саясаты өзгертілді", "Security policy changed"))),
            "ai_rules_saved" => new("shield-half", "primary", With(L.T("Изменены правила AI", "AI ережелері өзгертілді", "AI guardrails changed"))),
            _ => new("activity", "info", With(e.Action)),
        };
    }

    /// <summary>One value of a stored query string ("kind=progress&amp;days=30…").</summary>
    private static string Q(string detail, string key) =>
        Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(detail).TryGetValue(key, out var v) ? v.ToString() : "";

    public static string Ago(DateTime utc, LangService L)
    {
        var s = DateTime.UtcNow - utc;
        if (s.TotalMinutes < 1) return L.T("только что", "жаңа ғана", "just now");
        if (s.TotalHours < 1) return L.T($"{(int)s.TotalMinutes} мин назад", $"{(int)s.TotalMinutes} мин бұрын", $"{(int)s.TotalMinutes} min ago");
        if (s.TotalDays < 1) return L.T($"{(int)s.TotalHours} ч назад", $"{(int)s.TotalHours} сағ бұрын", $"{(int)s.TotalHours} h ago");
        return utc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    }
}
