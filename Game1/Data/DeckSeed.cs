using Game1.Models;

namespace Game1.Data;

/// <summary>Demo flashcard decks for the seeded courses (runs once, when there are no decks).</summary>
public static class DeckSeed
{
    private record C(string Front, string Back, string Topic, string? Code = null);

    private static readonly (string Course, string Title, string Icon, C[] Cards)[] Decks =
    [
        ("SQL и базы данных", "SQL: индексы и JOIN", "database",
        [
            new("Чем B-Tree индекс отличается от Hash индекса?", "B-Tree хранит ключи упорядоченно: подходит для диапазонов (<, >, BETWEEN) и сортировки. Hash — только для точного равенства (=), но очень быстрый.", "Индексы"),
            new("Что вернёт LEFT JOIN, если справа нет совпадения?", "Строку из левой таблицы, а поля правой таблицы будут NULL.", "JOIN", "SELECT u.name, o.id\nFROM users u\nLEFT JOIN orders o ON o.user_id = u.id;"),
            new("Что такое покрывающий индекс?", "Индекс, который содержит все колонки запроса — СУБД отвечает, не читая саму таблицу.", "Индексы"),
            new("Зачем нужен EXPLAIN?", "Показывает план выполнения запроса: какие индексы используются, сколько строк читается, где полный перебор.", "Оптимизация"),
            new("Чем WHERE отличается от HAVING?", "WHERE фильтрует строки до группировки, HAVING — группы после GROUP BY.", "Агрегация"),
            new("Что такое внешний ключ?", "Столбец, который ссылается на первичный ключ другой таблицы и не даёт удалить запись, на которую ещё ссылаются.", "Связи"),
        ]),
        ("PHP & Laravel", "Laravel: Eloquent", "layers",
        [
            new("hasMany vs belongsTo", "hasMany — у этой модели много связанных (у автора много постов). belongsTo — эта модель принадлежит одной (пост принадлежит автору).", "Связи"),
            new("Что такое проблема N+1?", "Загрузили N записей, а потом для каждой отдельный запрос за связью — всего N+1 запросов. Решение: with('relation').", "Производительность"),
            new("Зачем $fillable?", "Список полей, которые можно заполнять массово через create()/fill(). Защищает от подмены полей вроде is_admin.", "Безопасность"),
            new("Как создать миграцию?", "php artisan make:migration create_posts_table — затем php artisan migrate.", "Миграции"),
        ]),
        ("PHP & Laravel", "HTTP и REST", "globe",
        [
            new("Какой метод для обновления ресурса?", "PUT (целиком) или PATCH (частично).", "REST"),
            new("Что значит код 201?", "Created — ресурс успешно создан (ответ на POST).", "HTTP"),
            new("Что значит код 422?", "Unprocessable Entity — данные не прошли валидацию.", "HTTP"),
            new("Чем 401 отличается от 403?", "401 — не авторизован (нужно войти). 403 — вошли, но прав не хватает.", "HTTP"),
        ]),
        ("Алгоритмы и структуры данных", "Алгоритмы: сложность", "binary",
        [
            new("Сложность бинарного поиска?", "O(log n) — каждый шаг делит диапазон пополам. Нужен отсортированный массив.", "Big O"),
            new("Сложность быстрой сортировки?", "В среднем O(n log n), в худшем O(n²).", "Сортировки"),
            new("Доступ по индексу в массиве?", "O(1).", "Структуры данных"),
            new("Вставка в начало связного списка?", "O(1) — меняем пару ссылок.", "Структуры данных"),
        ]),
    ];

    public static void Run(AppDbContext db)
    {
        if (db.Decks.Any()) return;
        var courses = db.Courses.ToDictionary(c => c.Title, c => c.Id);
        foreach (var (course, title, icon, cards) in Decks.Where(d => courses.ContainsKey(d.Course)))
            db.Decks.Add(new DeckEntity
            {
                CourseId = courses[course], Title = title, Icon = icon,
                Cards = cards.Select(c => new FlashcardEntity { Front = c.Front, Back = c.Back, Topic = c.Topic, Code = c.Code }).ToList(),
            });
        db.SaveChanges();
    }
}
