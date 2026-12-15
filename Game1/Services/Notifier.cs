using System.Text.Json;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>Creates notifications. A RefKey makes one event notify only once.</summary>
public class Notifier(AppDbContext db)
{
    public async Task NotifyAsync(int userId, string kind, object args, string? href = null, string? refKey = null, int xp = 0)
    {
        if (refKey != null && await db.Notifications.AnyAsync(n => n.UserId == userId && n.RefKey == refKey)) return;
        if (Category(kind) is { } cat && await db.Users.Where(u => u.Id == userId).Select(u => u.NotifyOff).FirstOrDefaultAsync() is { Length: > 0 } off
            && off.Split(',').Contains(cat)) return;
        db.Notifications.Add(new NotificationEntity
        {
            UserId = userId, Kind = kind, Args = JsonSerializer.Serialize(args), Href = href, RefKey = refKey, Xp = xp,
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Categories a user can turn off in Settings; account and course messages always arrive.</summary>
    public static readonly string[] Categories = ["deadlines", "grades", "achievements", "friends"];

    public static string? Category(string kind) => kind switch
    {
        "due" or "reminder" or "material" => "deadlines",
        "graded" or "returned" or "submission" => "grades",
        "level" or "achievement" or "league" or "tournament" => "achievements",
        "friend" => "friends",
        _ => null,
    };

    public Task ReadAllAsync(int userId) =>
        db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow));

    /// <summary>Marks one notification read and returns where it points.</summary>
    public async Task<string?> OpenAsync(int userId, int id)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (n == null) return null;
        n.ReadAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return n.Href;
    }
}

/// <summary>Renders a stored notification in the current UI language.</summary>
public static class NotificationTexts
{
    public record Text(string Category, string Icon, string Tone, string Label, string Title, string Body, string? Action);

    /// <param name="course">Translates course text (course, lesson, assignment names) into the language of the
    /// notification's course; the wording around it stays in the interface language.</param>
    public static Text Render(NotificationEntity n, LangService L, Func<string, string>? course = null)
    {
        var a = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(n.Args) ?? [];
        string Raw(string k) => a.TryGetValue(k, out var v) ? v.ToString() : "";
        string S(string k) => k is "title" or "course" && course != null && n.Kind is not ("announcement" or "reminder" or "approved") ? course(Raw(k)) : Raw(k);
        return n.Kind switch
        {
            "level" => new("achievements", "zap", "primary", L.T("Уровень", "Деңгей", "Level"),
                L.T($"Вы достигли {S("level")} уровня!", $"Сіз {S("level")}-деңгейге жеттіңіз!", $"You reached level {S("level")}!"),
                L.T("Мысықай получает новые аксессуары на 3, 5, 8, 12 и 16 уровнях.", "Мысықай 3, 5, 8, 12 және 16-деңгейлерде жаңа аксессуар алады.", "Mysykai gets new accessories at levels 3, 5, 8, 12 and 16."),
                L.T("Смотреть", "Қарау", "View")),
            "achievement" => new("achievements", "trophy", "warning", L.T("Достижение", "Жетістік", "Achievement"),
                L.T($"Новое достижение «{Achievements.Title(S("key"), L)}»", $"Жаңа жетістік: «{Achievements.Title(S("key"), L)}»", $"New achievement: “{Achievements.Title(S("key"), L)}”"),
                Achievements.Description(S("key"), L), L.T("Смотреть", "Қарау", "View")),
            "due" => new("deadlines", "alarm-clock", "info", L.T("Дедлайн", "Мерзім", "Deadline"),
                L.T($"Скоро сдавать «{S("title")}»", $"«{S("title")}» тапсыру мерзімі жақын", $"“{S("title")}” is due soon"),
                L.T($"Срок: {S("due")}. Загрузите работу заранее.", $"Мерзімі: {S("due")}. Жұмысты алдын ала жүктеңіз.", $"Due: {S("due")}. Upload your work early."),
                L.T("Сдать", "Тапсыру", "Submit")),
            "graded" => new("grades", "clipboard-check", "success", L.T("Оценка работы", "Жұмыс бағасы", "Grade"),
                L.T($"Работа «{S("title")}» проверена — {S("score")}/{S("max")}", $"«{S("title")}» жұмысы тексерілді — {S("score")}/{S("max")}", $"“{S("title")}” was graded — {S("score")}/{S("max")}"),
                L.T($"{S("teacher")} оставил(а) рецензию.", $"{S("teacher")} рецензия қалдырды.", $"{S("teacher")} left a review."),
                L.T("Смотреть", "Қарау", "View")),
            "returned" => new("grades", "rotate-ccw", "warning", L.T("На доработку", "Пысықтауға", "Rework"),
                L.T($"Работу «{S("title")}» вернули на доработку", $"«{S("title")}» жұмысы пысықтауға қайтарылды", $"“{S("title")}” was returned for rework"),
                S("feedback"), L.T("Исправить", "Түзету", "Fix it")),
            "course_done" => new("achievements", "flag", "success", L.T("Курс", "Курс", "Course"),
                L.T($"Курс «{S("title")}» пройден! 🎉", $"«{S("title")}» курсы аяқталды! 🎉", $"Course “{S("title")}” completed! 🎉"),
                L.T("Все уроки завершены. Сертификат — в профиле.", "Барлық сабақ аяқталды. Сертификат — профильде.", "Every lesson is done. Your certificate is in your profile."),
                L.T("Сертификат", "Сертификат", "Certificate")),
            "approved" => new("system", "user-check", "success", L.T("Аккаунт", "Аккаунт", "Account"),
                L.T("Аккаунт преподавателя одобрен", "Оқытушы аккаунты мақұлданды", "Teacher account approved"),
                L.T("Теперь можно создавать курсы.", "Енді курс жасауға болады.", "You can create courses now."), null),
            "material" => new("deadlines", "book-open-text", "info", L.T("Новый материал", "Жаңа материал", "New material"),
                L.T($"В курсе «{S("course")}» новый материал", $"«{S("course")}» курсында жаңа материал", $"New material in “{S("course")}”"),
                S("title"), L.T("Открыть", "Ашу", "Open")),
            "submission" => new("grades", "inbox", "primary", L.T("Новая работа", "Жаңа жұмыс", "New submission"),
                L.T($"{S("student")} сдал(а) «{S("title")}»", $"{S("student")} «{S("title")}» тапсырды", $"{S("student")} handed in “{S("title")}”"),
                S("course"), L.T("Проверить", "Тексеру", "Review")),
            "reminder" => new("deadlines", "bell-ring", "primary", L.T("Напоминание", "Еске салу", "Reminder"),
                L.T($"Сообщение от преподавателя {S("from")}", $"Оқытушы {S("from")} хабарламасы", $"Message from {S("from")}"),
                S("text"), null),
            "announcement" => new("system", "megaphone", "primary", L.T("Объявление", "Хабарландыру", "Announcement"),
                S("title"), S("text"), null),
            "course_review" => new("system", "badge-check", S("ok") == "True" ? "success" : "warning", L.T("Модерация", "Модерация", "Moderation"),
                S("ok") == "True"
                    ? L.T($"Курс «{S("title")}» опубликован", $"«{S("title")}» курсы жарияланды", $"Course “{S("title")}” is published")
                    : L.T($"Курс «{S("title")}» отклонён", $"«{S("title")}» курсы қабылданбады", $"Course “{S("title")}” was rejected"),
                S("reason"), L.T("Открыть", "Ашу", "Open")),
            "course_invite" => new("system", "mail-plus", "primary", L.T("Приглашение", "Шақыру", "Invitation"),
                L.T($"{S("from")} приглашает вас на курс «{S("course")}»", $"{S("from")} сізді «{S("course")}» курсына шақырады", $"{S("from")} invites you to “{S("course")}”"),
                S("text"), L.T("Открыть курс", "Курсты ашу", "Open the course")),
            "join_request" => new("system", "user-plus", "primary", L.T("Заявка на курс", "Курсқа өтінім", "Join request"),
                L.T($"{S("student")} просит доступ к курсу «{S("course")}»", $"{S("student")} «{S("course")}» курсына қосылуды сұрайды", $"{S("student")} asks to join “{S("course")}”"),
                L.T("Примите или отклоните заявку на странице приглашений.", "Өтінімді шақырулар бетінде қабылдаңыз не қабылдамаңыз.", "Approve or reject it on the invitations page."), L.T("Открыть", "Ашу", "Open")),
            "join_approved" => new("system", "user-check", "success", L.T("Курс", "Курс", "Course"),
                L.T($"Заявка на курс «{S("course")}» одобрена", $"«{S("course")}» курсына өтінім мақұлданды", $"Your request to join “{S("course")}” was approved"),
                L.T("Курс уже в вашем списке.", "Курс тізіміңізде.", "The course is in your list now."), L.T("Открыть курс", "Курсты ашу", "Open the course")),
            "join_rejected" => new("system", "user-x", "warning", L.T("Курс", "Курс", "Course"),
                L.T($"Заявка на курс «{S("course")}» отклонена", $"«{S("course")}» курсына өтінім қабылданбады", $"Your request to join “{S("course")}” was declined"),
                L.T("Если это ошибка — напишите преподавателю.", "Қате болса — оқытушыға жазыңыз.", "If this is a mistake, contact the teacher."), null),
            "enrolled" => new("system", "graduation-cap", "success", L.T("Зачисление", "Қабылдау", "Enrolment"),
                L.T($"Вас записали на курс «{S("course")}»", $"Сізді «{S("course")}» курсына жазды", $"You were enrolled in “{S("course")}”"),
                L.T($"Записал(а): {S("from")}.", $"Жазған: {S("from")}.", $"Enrolled by {S("from")}."), L.T("Открыть курс", "Курсты ашу", "Open the course")),
            "tournament" => new("achievements", "trophy", S("text") == "won" ? "success" : "primary", L.T("Турнир", "Турнир", "Tournament"),
                S("text") switch
                {
                    "start" => L.T($"Турнир «{S("title")}» начался", $"«{S("title")}» турнирі басталды", $"Tournament “{S("title")}” has started"),
                    "match" => L.T($"Ваш матч в турнире «{S("title")}» готов", $"«{S("title")}» турниріндегі матчыңыз дайын", $"Your match in “{S("title")}” is ready"),
                    "won" => L.T($"Вы победили в турнире «{S("title")}»! 🏆", $"Сіз «{S("title")}» турнирінде жеңдіңіз! 🏆", $"You won “{S("title")}”! 🏆"),
                    _ => L.T($"Турнир «{S("title")}» завершён", $"«{S("title")}» турнирі аяқталды", $"Tournament “{S("title")}” is over"),
                },
                S("text") == "match" ? L.T("Зайдите в комнату матча, иначе через несколько минут засчитается техническое поражение.", "Матч бөлмесіне кіріңіз, әйтпесе бірнеше минуттан кейін техникалық жеңіліс есептеледі.", "Enter the match room, or a technical loss is counted in a few minutes.") : "",
                L.T("Открыть сетку", "Торды ашу", "Open the bracket")),
            "friend" => new("system", S("text") == "invite" ? "gamepad-2" : "user-plus", S("text") == "accepted" ? "success" : "primary", L.T("Друзья", "Достар", "Friends"),
                S("text") switch
                {
                    "accepted" => L.T($"{S("from")} теперь ваш друг", $"{S("from")} енді сіздің досыңыз", $"{S("from")} is now your friend"),
                    "invite" => L.T($"{S("from")} зовёт вас в комнату {S("code")}", $"{S("from")} сізді {S("code")} бөлмесіне шақырады", $"{S("from")} invites you to room {S("code")}"),
                    _ => L.T($"{S("from")} хочет добавить вас в друзья", $"{S("from")} сізді досқа қосқысы келеді", $"{S("from")} wants to be your friend"),
                },
                S("text") == "invite" ? L.T("Заходите, пока комната открыта.", "Бөлме ашық тұрғанда кіріңіз.", "Join while the room is open.") : "",
                S("text") == "invite" ? L.T("Войти в комнату", "Бөлмеге кіру", "Join the room") : L.T("Открыть друзей", "Достарды ашу", "Open friends")),
            "league" => LeagueText(S("rank"), int.TryParse(S("tier"), out var t) ? t : 0, int.TryParse(S("after"), out var t2) ? t2 : 0, L),
            _ => new("system", "bell", "primary", L.T("Уведомление", "Хабарландыру", "Notification"), S("title"), S("text"), null),
        };
    }

    public static string TierName(int tier, LangService L) =>
        Progression.Tiers[Math.Clamp(tier, 0, Progression.Tiers.Length - 1)] is var t ? $"{t.Emoji} {L.T(t.Name[0], t.Name[1], t.Name[2])}" : "";

    private static Text LeagueText(string rank, int tier, int after, LangService L) => new("achievements", "medal", after > tier ? "success" : after < tier ? "warning" : "primary",
        L.T("Лига", "Лига", "League"),
        L.T($"Итоги недели: {rank} место", $"Апта қорытындысы: {rank}-орын", $"Week results: place {rank}"),
        after > tier ? L.T($"Вы перешли в лигу «{TierName(after, L)}»!", $"Сіз «{TierName(after, L)}» лигасына өттіңіз!", $"You moved up to the {TierName(after, L)} league!")
        : after < tier ? L.T($"Лига понизилась до «{TierName(after, L)}». На этой неделе можно вернуться!", $"Лига «{TierName(after, L)}» деңгейіне түсті. Осы аптада қайта көтерілуге болады!", $"You dropped to the {TierName(after, L)} league. Win it back this week!")
        : L.T($"Вы остаётесь в лиге «{TierName(after, L)}».", $"Сіз «{TierName(after, L)}» лигасында қаласыз.", $"You stay in the {TierName(after, L)} league."),
        L.T("К лиге", "Лигаға", "League"));
}
