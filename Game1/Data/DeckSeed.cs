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

    /// <summary>Kazakh and English texts of the demo decks (deck titles, topics, card sides), read by Services/ContentText.</summary>
    public static IEnumerable<(string Front, string Back, (string Front, string Back) Kk, (string Front, string Back) En)> Translations()
    {
        static (string, string, (string, string), (string, string)) T(string ru, string kk, string en) => (ru, "", (kk, ""), (en, ""));
        static (string, string, (string, string), (string, string)) C(string f, string b, string kf, string kb, string ef, string eb) => (f, b, (kf, kb), (ef, eb));
        return
        [
            T("SQL: индексы и JOIN", "SQL: индекстер және JOIN", "SQL: indexes and JOIN"),
            T("HTTP и REST", "HTTP және REST", "HTTP and REST"),
            T("Алгоритмы: сложность", "Алгоритмдер: күрделілік", "Algorithms: complexity"),
            T("Индексы", "Индекстер", "Indexes"), T("Оптимизация", "Оңтайландыру", "Optimisation"), T("Агрегация", "Агрегация", "Aggregation"),
            T("Связи", "Байланыстар", "Relations"), T("Производительность", "Өнімділік", "Performance"), T("Безопасность", "Қауіпсіздік", "Security"),
            T("Миграции", "Миграциялар", "Migrations"), T("Сортировки", "Сұрыптаулар", "Sorting"), T("Структуры данных", "Деректер құрылымдары", "Data structures"),
            C("Чем B-Tree индекс отличается от Hash индекса?", "B-Tree хранит ключи упорядоченно: подходит для диапазонов (<, >, BETWEEN) и сортировки. Hash — только для точного равенства (=), но очень быстрый.",
              "B-Tree индексі Hash индексінен немен ерекшеленеді?", "B-Tree кілттерді ретпен сақтайды: ауқымдарға (<, >, BETWEEN) және сұрыптауға жарайды. Hash — тек дәл теңдікке (=), бірақ өте жылдам.",
              "How is a B-Tree index different from a Hash index?", "A B-Tree keeps keys in order, so it works for ranges (<, >, BETWEEN) and sorting. A Hash index only handles exact equality (=), but is very fast."),
            C("Что вернёт LEFT JOIN, если справа нет совпадения?", "Строку из левой таблицы, а поля правой таблицы будут NULL.",
              "Оң жақта сәйкестік болмаса, LEFT JOIN не қайтарады?", "Сол жақ кестенің жолын, ал оң жақ кестенің өрістері NULL болады.",
              "What does LEFT JOIN return when there is no match on the right?", "The row from the left table, with the right table's columns set to NULL."),
            C("Что такое покрывающий индекс?", "Индекс, который содержит все колонки запроса — СУБД отвечает, не читая саму таблицу.",
              "Жабатын (covering) индекс дегеніміз не?", "Сұраудың барлық бағандарын қамтитын индекс — ДҚБЖ кестенің өзін оқымай жауап береді.",
              "What is a covering index?", "An index that contains every column the query needs, so the database answers without reading the table itself."),
            C("Зачем нужен EXPLAIN?", "Показывает план выполнения запроса: какие индексы используются, сколько строк читается, где полный перебор.",
              "EXPLAIN не үшін керек?", "Сұраудың орындалу жоспарын көрсетеді: қандай индекстер қолданылады, қанша жол оқылады, қай жерде толық іздеу бар.",
              "What is EXPLAIN for?", "It shows the query plan: which indexes are used, how many rows are read and where a full scan happens."),
            C("Чем WHERE отличается от HAVING?", "WHERE фильтрует строки до группировки, HAVING — группы после GROUP BY.",
              "WHERE мен HAVING-тің айырмашылығы неде?", "WHERE топтауға дейін жолдарды сүзеді, HAVING — GROUP BY-дан кейін топтарды.",
              "How is WHERE different from HAVING?", "WHERE filters rows before grouping; HAVING filters groups after GROUP BY."),
            C("Что такое внешний ключ?", "Столбец, который ссылается на первичный ключ другой таблицы и не даёт удалить запись, на которую ещё ссылаются.",
              "Сыртқы кілт дегеніміз не?", "Басқа кестенің бастапқы кілтіне сілтейтін баған; әлі сілтеме бар жазбаны жоюға жол бермейді.",
              "What is a foreign key?", "A column that points to another table's primary key and prevents deleting a row that is still referenced."),
            C("hasMany vs belongsTo", "hasMany — у этой модели много связанных (у автора много постов). belongsTo — эта модель принадлежит одной (пост принадлежит автору).",
              "hasMany vs belongsTo", "hasMany — бұл модельде көп байланысты жазба бар (авторда көп пост). belongsTo — бұл модель біреуге тиесілі (пост авторға тиесілі).",
              "hasMany vs belongsTo", "hasMany: this model has many related records (an author has many posts). belongsTo: this model belongs to one (a post belongs to an author)."),
            C("Что такое проблема N+1?", "Загрузили N записей, а потом для каждой отдельный запрос за связью — всего N+1 запросов. Решение: with('relation').",
              "N+1 мәселесі деген не?", "N жазба жүктеліп, әрқайсысы үшін байланысқа жеке сұрау жіберіледі — барлығы N+1 сұрау. Шешімі: with('relation').",
              "What is the N+1 problem?", "You load N records and then run a separate query for each one's relation: N+1 queries in total. Fix: with('relation')."),
            C("Зачем $fillable?", "Список полей, которые можно заполнять массово через create()/fill(). Защищает от подмены полей вроде is_admin.",
              "$fillable не үшін керек?", "create()/fill() арқылы жаппай толтыруға болатын өрістер тізімі. is_admin сияқты өрістерді ауыстырудан қорғайды.",
              "Why $fillable?", "The list of fields that can be mass-assigned via create()/fill(). It stops attackers from setting fields like is_admin."),
            C("Как создать миграцию?", "php artisan make:migration create_posts_table — затем php artisan migrate.",
              "Миграцияны қалай жасайды?", "php artisan make:migration create_posts_table — содан кейін php artisan migrate.",
              "How do you create a migration?", "php artisan make:migration create_posts_table, then php artisan migrate."),
            C("Какой метод для обновления ресурса?", "PUT (целиком) или PATCH (частично).",
              "Ресурсты жаңарту үшін қай әдіс?", "PUT (толығымен) немесе PATCH (ішінара).",
              "Which method updates a resource?", "PUT (the whole resource) or PATCH (part of it)."),
            C("Что значит код 201?", "Created — ресурс успешно создан (ответ на POST).",
              "201 коды нені білдіреді?", "Created — ресурс сәтті жасалды (POST-қа жауап).",
              "What does status 201 mean?", "Created: the resource was created (the answer to a POST)."),
            C("Что значит код 422?", "Unprocessable Entity — данные не прошли валидацию.",
              "422 коды нені білдіреді?", "Unprocessable Entity — деректер тексеруден өтпеді.",
              "What does status 422 mean?", "Unprocessable Entity: the data failed validation."),
            C("Чем 401 отличается от 403?", "401 — не авторизован (нужно войти). 403 — вошли, но прав не хватает.",
              "401 мен 403-тің айырмашылығы неде?", "401 — авторизацияланбаған (кіру керек). 403 — кірдіңіз, бірақ құқық жетпейді.",
              "How is 401 different from 403?", "401: not authenticated (you need to sign in). 403: signed in, but not allowed."),
            C("Сложность бинарного поиска?", "O(log n) — каждый шаг делит диапазон пополам. Нужен отсортированный массив.",
              "Екілік іздеудің күрделілігі?", "O(log n) — әр қадам ауқымды екіге бөледі. Сұрыпталған массив керек.",
              "Complexity of binary search?", "O(log n): each step halves the range. The array must be sorted."),
            C("Сложность быстрой сортировки?", "В среднем O(n log n), в худшем O(n²).",
              "Жылдам сұрыптаудың күрделілігі?", "Орташа O(n log n), ең нашар жағдайда O(n²).",
              "Complexity of quicksort?", "O(n log n) on average, O(n²) in the worst case."),
            C("Доступ по индексу в массиве?", "O(1).", "Массивте индекс бойынша қол жеткізу?", "O(1).", "Access by index in an array?", "O(1)."),
            C("Вставка в начало связного списка?", "O(1) — меняем пару ссылок.",
              "Байланысқан тізімнің басына кірістіру?", "O(1) — бірнеше сілтемені ауыстырамыз.",
              "Insert at the head of a linked list?", "O(1): just change a couple of links."),
        ];
    }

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
