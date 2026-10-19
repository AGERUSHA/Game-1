namespace Game1.Services;

/// <summary>The badge catalog. Progress for each is measured by <see cref="Progression"/> from real activity.</summary>
public static class Achievements
{
    /// <summary>Metric: what is counted. Rarity: common | rare | epic | legendary (bonus XP 25 / 50 / 100 / 250).</summary>
    public record Def(string Key, string Emoji, string Metric, int Target, string Rarity, string[] Title, string[] Description);

    public static readonly Def[] All =
    [
        new("first_course", "🏆", "courses", 1, "common", ["Первый курс", "Алғашқы курс", "First course"], ["Завершите свой первый курс", "Алғашқы курсыңызды аяқтаңыз", "Complete your first course"]),
        new("streak7", "🔥", "streak", 7, "rare", ["7 дней подряд", "Қатарынан 7 күн", "7-day streak"], ["Занимайтесь 7 дней без перерыва", "7 күн үзіліссіз оқыңыз", "Study 7 days in a row"]),
        new("excellent", "🧠", "avg", 85, "epic", ["Отличник", "Үздік студент", "Excellent student"], ["Средний балл по 3+ тестам выше 85%", "3+ тест бойынша орташа балл 85%-дан жоғары", "Average above 85% over 3+ tests"]),
        new("fast_start", "🚀", "lessons_day", 5, "common", ["Быстрый старт", "Жылдам бастау", "Fast start"], ["Пройдите 5 уроков за один день", "Бір күнде 5 сабақ өтіңіз", "Finish 5 lessons in one day"]),
        new("sniper", "🎯", "perfect", 1, "rare", ["Снайпер", "Мерген", "Sharpshooter"], ["Наберите 100% в любом тесте", "Кез келген тестте 100% жинаңыз", "Score 100% on any test"]),
        new("bookworm", "📚", "materials", 5, "common", ["Книжный червь", "Кітапқұмар", "Bookworm"], ["Изучите 5 материалов", "5 материалды оқыңыз", "Study 5 materials"]),
        new("marathon", "⚡", "streak", 30, "epic", ["Марафонец", "Марафоншы", "Marathoner"], ["30 дней подряд", "Қатарынан 30 күн", "30-day streak"]),
        new("ai_buddy", "🤖", "ai", 25, "common", ["Друг AI", "AI досы", "AI buddy"], ["Задайте AI 25 вопросов", "AI-ға 25 сұрақ қойыңыз", "Ask the AI 25 questions"]),
        new("legend", "👑", "level", 20, "legendary", ["Легенда", "Аңыз", "Legend"], ["Достигните 20 уровня", "20-деңгейге жетіңіз", "Reach level 20"]),
        new("course_master", "💎", "courses", 5, "epic", ["Мастер курсов", "Курс шебері", "Course master"], ["Завершите 5 курсов", "5 курсты аяқтаңыз", "Complete 5 courses"]),
        new("night_owl", "🌙", "night", 1, "common", ["Ночная сова", "Түнгі үкі", "Night owl"], ["Занимайтесь после 23:00", "23:00-ден кейін оқыңыз", "Study after 11 PM"]),
        new("hard_worker", "🛠️", "assignments", 5, "rare", ["Трудяга", "Еңбекқор", "Hard worker"], ["Сдайте 5 практических работ", "5 практикалық жұмыс тапсырыңыз", "Hand in 5 assignments"]),
        new("memory", "🃏", "cards", 100, "rare", ["Отличная память", "Жақсы ес", "Great memory"], ["Повторите 100 карточек", "100 карточканы қайталаңыз", "Review 100 flashcards"]),
        new("deep_focus", "🎧", "focus", 600, "epic", ["Глубокий фокус", "Терең фокус", "Deep focus"], ["10 часов в фокус-режиме", "Фокус-режимде 10 сағат", "10 hours in focus mode"]),
    ];

    public static Def? Find(string key) => All.FirstOrDefault(a => a.Key == key);

    private static string Pick(string[] t, LangService L) => L.T(t[0], t[1], t[2]);
    public static string Title(string key, LangService L) => Find(key) is { } d ? Pick(d.Title, L) : key;
    public static string Description(string key, LangService L) => Find(key) is { } d ? Pick(d.Description, L) : "";

    public static int Bonus(string rarity) => rarity switch { "rare" => 50, "epic" => 100, "legendary" => 250, _ => 25 };
}
