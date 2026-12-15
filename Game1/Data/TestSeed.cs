using Game1.Models;
using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Data;

/// <summary>
/// Demo quizzes and assignments for the seeded courses: every "test" lesson gets a quiz,
/// every "assignment" lesson gets an assignment (deadline counted from the student's enrolment).
/// Runs on every start: only lessons without a quiz / assignment get one, so new lessons from a content update are covered.
/// </summary>
public static partial class TestSeed
{
    private record Q(string Text, string Topic, int Correct, string Explanation, string[] Options, string? Code = null);

    private static readonly Dictionary<string, (string Difficulty, int Minutes, Q[] Questions)> Quizzes = new()
    {
        ["Тест: основы Laravel"] = ("easy", 10,
        [
            new("Что означает буква «C» в аббревиатуре MVC?", "MVC", 1, "MVC = Model–View–Controller. Контроллер принимает запрос и связывает модель с представлением.", ["Component", "Controller", "Container", "Collection"]),
            new("Какой слой отвечает за бизнес-логику и работу с данными?", "MVC", 1, "Модель хранит данные и правила работы с ними; представление только показывает.", ["View", "Model", "Router", "Middleware"]),
            new("Где в Laravel по умолчанию хранятся шаблоны представлений?", "Laravel", 1, "Blade-шаблоны лежат в resources/views, например resources/views/posts/index.blade.php.", ["app/Views", "resources/views", "public/views", "routes/views"]),
            new("Какая команда создаёт новый контроллер?", "Laravel", 0, "Artisan — консоль Laravel; make:controller создаёт заготовку в app/Http/Controllers.", ["php artisan make:controller", "php artisan new:controller", "composer controller", "laravel make controller"]),
            new("Какой файл описывает веб-маршруты?", "Laravel", 0, "routes/web.php — маршруты для браузера (с сессиями и CSRF), routes/api.php — для API.", ["routes/web.php", "app/routes.php", "config/routes.php", "public/index.php"]),
            new("Для чего нужен Middleware?", "Laravel", 1, "Middleware стоит между запросом и контроллером: проверяет вход, CSRF, роли и т. д.", ["Для стилизации страниц", "Для фильтрации HTTP-запросов", "Для миграций", "Для тестов"]),
        ]),
        ["Тест: Eloquent ORM"] = ("hard", 15,
        [
            new("Какой метод Eloquent описывает связь «один ко многим»?", "Eloquent", 2, "hasMany() — у одной записи много связанных (у автора много постов). Обратная сторона — belongsTo().", ["belongsTo()", "hasOne()", "hasMany()", "morphTo()"],
                "public function posts()\n{\n    return $this->______(Post::class);\n}"),
            new("Что делает метод with() в Eloquent?", "Eloquent", 0, "with() загружает связи заранее одним запросом и убирает проблему N+1.", ["Жадная загрузка связей", "Удаляет записи", "Создаёт транзакцию", "Сортирует результат"]),
            new("Что вернёт INNER JOIN, если в правой таблице нет совпадений?", "SQL JOIN", 1, "INNER JOIN оставляет только пары. Чтобы сохранить строку без пары, нужен LEFT JOIN.", ["Строку с NULL", "Строка не попадёт в результат", "Ошибку", "Все строки правой таблицы"]),
            new("Зачем модели свойство $fillable?", "Eloquent", 2, "$fillable перечисляет поля, которые можно заполнять массово через create() — защита от подмены полей вроде is_admin.", ["Для сортировки", "Для связей", "Для защиты от массового присвоения", "Для кеша"]),
            new("Какая связь нужна для «студенты ↔ курсы»?", "Eloquent", 3, "Много студентов на много курсов — belongsToMany через промежуточную таблицу.", ["hasOne", "hasMany", "belongsTo", "belongsToMany"]),
        ]),
        ["Тест: REST API"] = ("medium", 10,
        [
            new("Какой метод HTTP используют, чтобы создать новую запись?", "REST", 1, "POST создаёт ресурс; GET только читает, PUT/PATCH меняют существующий, DELETE удаляет.", ["GET", "POST", "PUT", "DELETE"]),
            new("Какой адрес соответствует принципам REST для удаления поста 5?", "REST", 2, "В REST адрес — это ресурс (существительное), а действие задаёт метод: DELETE /api/posts/5.", ["GET /api/deletePost?id=5", "POST /api/posts/5/delete", "DELETE /api/posts/5", "DELETE /api/delete/posts"]),
            new("Какой код вернёт API, если не прошла валидация данных?", "HTTP", 3, "422 Unprocessable Entity — данные пришли, но не прошли проверку. Laravel возвращает его сам вместе со списком ошибок.", ["200", "401", "404", "422"]),
            new("Чем 401 отличается от 403?", "HTTP", 0, "401 — пользователь не опознан (нет токена или он неверный). 403 — опознан, но прав на действие нет.", ["401 — не вошёл, 403 — вошёл, но нет прав", "401 — нет записи, 403 — ошибка сервера", "Это одно и то же", "401 — ошибка валидации, 403 — успех"]),
            new("Как клиент передаёт токен Sanctum в запросе?", "Sanctum", 1, "Токен передают в заголовке Authorization со словом Bearer перед ним.", ["В адресе: /api/posts?token=…", "В заголовке Authorization: Bearer <токен>", "В cookie с именем sanctum", "В теле каждого запроса"]),
            new("Что делает middleware auth:sanctum на маршруте?", "Sanctum", 2, "Middleware пропускает запрос дальше только с действительным токеном; иначе ответ 401.", ["Шифрует ответ", "Создаёт токен", "Пропускает только запросы с действительным токеном", "Включает кэш"]),
        ]),
        ["Тест: основы SQL"] = ("easy", 10,
        [
            new("Какой оператор выбирает данные из таблицы?", "SELECT", 0, "SELECT читает строки; INSERT, UPDATE и DELETE их меняют.", ["SELECT", "INSERT", "UPDATE", "CREATE"]),
            new("Что делает WHERE?", "SELECT", 1, "WHERE отбирает строки по условию до группировки и сортировки.", ["Сортирует строки", "Фильтрует строки", "Группирует строки", "Создаёт индекс"]),
            new("Как отсортировать по убыванию?", "SELECT", 2, "ORDER BY столбец DESC — по убыванию, ASC (по умолчанию) — по возрастанию.", ["ORDER BY score UP", "SORT BY score", "ORDER BY score DESC", "GROUP BY score DESC"]),
            new("Что такое первичный ключ?", "Таблицы", 1, "Первичный ключ уникален и не бывает NULL — по нему находят ровно одну строку.", ["Самый большой столбец", "Столбец, однозначно определяющий строку", "Столбец с паролем", "Любой текстовый столбец"]),
            new("Какой тип подойдёт для даты и времени в SQL Server?", "Таблицы", 3, "DATETIME2 хранит дату и время с высокой точностью.", ["INT", "BIT", "NVARCHAR(10)", "DATETIME2"]),
        ]),
        ["Тест: синтаксис ES2024"] = ("medium", 10,
        [
            new("Чем const отличается от let?", "Переменные", 0, "const нельзя переназначить; но содержимое объекта в const менять можно.", ["const нельзя переназначить", "const работает быстрее", "let нельзя менять", "Ничем"]),
            new("Что выведет код?", "Деструктуризация", 2, "Деструктуризация берёт свойство name из объекта user.", ["undefined", "user", "Аня", "Ошибку"], "const user = { name: 'Аня', age: 20 };\nconst { name } = user;\nconsole.log(name);"),
            new("Что делает оператор ... в { ...user, age: 21 }?", "Spread", 1, "Spread копирует свойства в новый объект; age затем перезаписывается.", ["Удаляет user", "Копирует свойства user в новый объект", "Создаёт массив", "Ничего"]),
            new("Есть ли у стрелочной функции свой this?", "Функции", 1, "Стрелочная функция берёт this из окружающего кода — поэтому удобна в обработчиках.", ["Да, всегда", "Нет, она берёт this снаружи", "Только в классах", "Только в модулях"]),
            new("Что вернёт [1, 2, 3].map(x => x * 2)?", "Массивы", 3, "map создаёт новый массив, применяя функцию к каждому элементу.", ["6", "[1, 2, 3]", "[2, 3, 4]", "[2, 4, 6]"]),
        ]),
        ["Тест: Pandas"] = ("easy", 10,
        [
            new("Как загрузить CSV в Pandas?", "Pandas", 0, "pd.read_csv читает файл в DataFrame.", ["pd.read_csv('data.csv')", "pd.open('data.csv')", "pd.load('data.csv')", "csv.read('data.csv')"]),
            new("Что показывает df.head()?", "Pandas", 1, "head() возвращает первые 5 строк (или сколько укажете).", ["Названия столбцов", "Первые строки таблицы", "Последние строки", "Типы данных"]),
            new("Как удалить строки с пропусками?", "Очистка", 2, "dropna() удаляет строки, где есть NaN; fillna() заполняет пропуски.", ["df.clean()", "df.fillna()", "df.dropna()", "df.remove()"]),
            new("Как посчитать среднюю цену по городам?", "Группировка", 3, "groupby группирует строки, затем mean() считает среднее в каждой группе.", ["df.price.mean('city')", "df.mean().city", "df.sort('city').price", "df.groupby('city').price.mean()"]),
            new("Какой график лучше показывает распределение значений?", "Визуализация", 1, "Гистограмма показывает, как часто встречаются значения в разных диапазонах.", ["Круговая диаграмма", "Гистограмма", "Линейный график", "Таблица"]),
        ]),
        ["Тест: сложность алгоритмов"] = ("medium", 15,
        [
            new("Какова сложность поиска элемента в несортированном массиве?", "Big O", 1, "В худшем случае нужно проверить все n элементов — O(n).", ["O(1)", "O(n)", "O(log n)", "O(n²)"]),
            new("Какова сложность бинарного поиска?", "Big O", 2, "Каждый шаг делит диапазон пополам — O(log n). Работает только на отсортированных данных.", ["O(n)", "O(1)", "O(log n)", "O(n log n)"]),
            new("Сколько в среднем работает быстрая сортировка?", "Сортировки", 3, "Quicksort в среднем O(n log n), в худшем (плохой опорный элемент) — O(n²).", ["O(n)", "O(n²)", "O(log n)", "O(n log n)"]),
            new("Доступ по индексу в массиве — это…", "Структуры данных", 0, "Адрес элемента вычисляется сразу, поэтому доступ мгновенный — O(1).", ["O(1)", "O(n)", "O(log n)", "O(n²)"]),
            new("Сложность двух вложенных циклов по n?", "Big O", 3, "Внутренний цикл выполняется n раз для каждой из n итераций внешнего — n·n = O(n²).", ["O(n)", "O(2n)", "O(log n)", "O(n²)"], "for (int i = 0; i < n; i++)\n    for (int j = 0; j < n; j++)\n        sum += a[i] * a[j];"),
        ]),
        ["Тест: основы ML"] = ("medium", 10,
        [
            new("Зачем делить данные на обучающую и тестовую выборки?", "Оценка", 2, "Тест на невиденных данных показывает, как модель будет работать в реальности, а не как она запомнила примеры.", ["Чтобы обучение шло быстрее", "Чтобы данных было больше", "Чтобы честно проверить модель на новых данных", "Так требует Python"]),
            new("Какая задача — регрессия?", "Задачи", 0, "Регрессия предсказывает число (цену, температуру); классификация — класс.", ["Предсказать цену квартиры", "Отличить кошку от собаки", "Найти спам", "Сгруппировать клиентов"]),
            new("Что такое переобучение?", "Оценка", 1, "Переобученная модель запомнила обучающие примеры и плохо работает на новых.", ["Модель обучалась слишком долго по времени", "Модель отлично работает на обучении и плохо на новых данных", "Модель не обучилась", "Слишком мало признаков"]),
            new("Какая метрика подходит для регрессии?", "Метрики", 3, "Средняя квадратичная ошибка (MSE) меряет, насколько предсказания отличаются от реальных чисел.", ["Accuracy", "Precision", "Recall", "MSE"]),
            new("Какой метод в scikit-learn обучает модель?", "scikit-learn", 1, "fit(X, y) обучает модель, predict(X) — предсказывает.", ["train()", "fit()", "learn()", "run()"]),
        ]),
        ["Quiz: IT vocabulary"] = ("easy", 10,
        [
            new("What does “deploy” mean?", "Vocabulary", 2, "To deploy = to release code to a server so users can use it.", ["To delete code", "To write tests", "To release code to a server", "To rename a file"]),
            new("A “pull request” is…", "Git", 0, "A pull request asks teammates to review and merge your branch.", ["A request to review and merge changes", "A download of the repository", "A bug report", "A server error"]),
            new("Which phrase is the most polite in a code review?", "Code review", 3, "Questions and suggestions sound friendlier than orders.", ["Fix this.", "This is wrong.", "Why did you do this?!", "Could we extract this into a helper?"]),
            new("“Deadline” means…", "Vocabulary", 1, "A deadline is the latest time something must be done.", ["The first day of a project", "The latest time to finish", "A broken line of code", "A meeting"]),
            new("What is “documentation”?", "Vocabulary", 0, "Documentation explains how to use and maintain software.", ["Written explanation of how software works", "A list of bugs", "A type of database", "A programming language"]),
        ]),
        ["Quiz: meetings and teamwork"] = ("easy", 10,
        [
            new("At a stand-up you say what you did yesterday. Which tense fits best?", "Stand-up", 1, "Finished actions yesterday — Past Simple: “Yesterday I fixed the login bug.”", ["Present Simple: I fix", "Past Simple: I fixed", "Future: I will fix", "Present Continuous: I am fixing"]),
            new("What does “I'm blocked by the API” mean?", "Stand-up", 2, "A blocker is something that stops your work: you can't continue until the API is ready.", ["The API is too fast", "I deleted the API", "I can't continue until the API is ready", "I finished the API"]),
            new("You didn't hear a colleague on a call. What is the best phrase?", "Meetings", 0, "“Sorry, could you repeat that?” is polite and normal, even for native speakers.", ["Sorry, could you repeat that?", "What?!", "Speak normally.", "I don't care."]),
            new("“Let's wrap up” means…", "Meetings", 3, "To wrap up = to finish the meeting and sum up.", ["Let's start", "Let's take a break", "Let's argue", "Let's finish the meeting"]),
            new("Which email subject is the clearest?", "Emails", 2, "A good subject says exactly what the email is about.", ["Question", "Hi!", "Login API returns 500 on wrong password", "Important!!!"]),
            new("What does “FYI” stand for?", "Vocabulary", 1, "FYI = for your information: “just so you know”, no action needed.", ["Fix your issue", "For your information", "Find your idea", "File your invoice"]),
        ]),
        ["Тест: изменение данных и нормализация"] = ("medium", 10,
        [
            new("Что произойдёт после запроса UPDATE students SET group_name = 'IT-2' без WHERE?", "UPDATE", 2, "Без WHERE условие выполняется для каждой строки — все студенты окажутся в группе IT-2.", ["Ошибка синтаксиса", "Изменится первая строка", "Изменятся все строки таблицы", "Ничего не изменится"]),
            new("Какая команда добавляет новую строку в таблицу?", "INSERT", 0, "INSERT INTO таблица (столбцы) VALUES (значения) добавляет строки.", ["INSERT INTO", "ADD ROW", "UPDATE", "CREATE ROW"]),
            new("Что безопаснее сделать перед DELETE с условием?", "DELETE", 1, "SELECT с тем же WHERE показывает, какие строки будут удалены, — так легко заметить ошибку в условии.", ["Ничего, DELETE всегда безопасен", "Выполнить SELECT с тем же WHERE", "Удалить индексы", "Сделать TRUNCATE"]),
            new("Нарушение какой нормальной формы — «Python, SQL» в одной ячейке?", "Нормализация", 0, "1НФ требует атомарных значений: в каждой ячейке одно значение.", ["1НФ", "2НФ", "3НФ", "Никакой"]),
            new("В таблице orders хранится телефон клиента. Почему это плохо?", "Нормализация", 3, "Телефон зависит от клиента, а не от заказа: при смене номера придётся менять много строк, и данные начнут противоречить друг другу.", ["Телефоны занимают много места", "Заказы нельзя будет удалить", "Это запрещено SQL", "Телефон повторяется и может «разъехаться» при изменении"]),
            new("Какая связь между студентами и курсами, если студент учится на многих курсах, а на курсе много студентов?", "Проектирование", 2, "Многие ко многим реализуют через промежуточную таблицу, например enrollments(student_id, course_id).", ["Один к одному", "Один ко многим", "Многие ко многим", "Связи нет"]),
        ]),
        ["Тест: индексы и транзакции"] = ("medium", 10,
        [
            new("Зачем нужен индекс?", "Индексы", 1, "Индекс работает как указатель в книге: база сразу находит нужные строки, не читая всю таблицу.", ["Чтобы сжать таблицу", "Чтобы ускорить поиск строк", "Чтобы запретить дубликаты в любом столбце", "Чтобы хранить резервную копию"]),
            new("Когда индекс может навредить?", "Индексы", 2, "Каждый INSERT и UPDATE обновляет все индексы таблицы, поэтому их лишнее количество замедляет запись.", ["Когда таблица большая", "Когда по столбцу часто ищут", "Когда таблица очень часто меняется, а индексов много", "Никогда"]),
            new("Какая команда показывает план выполнения запроса?", "Индексы", 0, "EXPLAIN показывает, использует ли база индекс или читает всю таблицу.", ["EXPLAIN", "DESCRIBE INDEX", "SHOW PLAN TABLE", "ANALYZE ROWS"]),
            new("Что означает «атомарность» транзакции?", "Транзакции", 3, "Atomicity: все команды транзакции выполняются вместе, либо не выполняется ни одна.", ["Транзакция выполняется очень быстро", "Данные хранятся в одном файле", "Транзакции не видят друг друга", "Всё или ничего"]),
            new("Что делает ROLLBACK?", "Транзакции", 1, "ROLLBACK отменяет все изменения, сделанные после BEGIN.", ["Сохраняет изменения", "Отменяет изменения текущей транзакции", "Удаляет таблицу", "Перезапускает сервер"]),
            new("В каком случае транзакция нужнее всего?", "Транзакции", 0, "Перевод денег — два изменения, имеющие смысл только вместе: списание и зачисление.", ["Перевод денег между счетами", "Один SELECT", "Создание индекса", "Чтение настроек"]),
        ]),
        ["Тест: DOM и события"] = ("medium", 10,
        [
            new("Что вернёт document.querySelector('.card')?", "DOM", 1, "querySelector возвращает первый подходящий элемент (или null), querySelectorAll — все.", ["Все элементы с классом card", "Первый элемент с классом card", "Количество карточек", "Массив строк"]),
            new("Почему данные от пользователя нельзя вставлять через innerHTML?", "DOM", 2, "innerHTML разбирает HTML, поэтому чужой <script> или onerror выполнится — это XSS.", ["Это медленно", "Текст станет невидимым", "Можно получить XSS-уязвимость", "innerHTML не работает со строками"]),
            new("Что делает event.preventDefault() в обработчике submit?", "События", 0, "Отменяет действие браузера по умолчанию — здесь перезагрузку страницы при отправке формы.", ["Отменяет перезагрузку страницы при отправке формы", "Удаляет форму", "Останавливает весь JavaScript", "Очищает поля формы"]),
            new("В чём идея делегирования событий?", "События", 3, "Событие всплывает к родителю, поэтому один обработчик на контейнере обслуживает всех детей, включая добавленных позже.", ["Каждой кнопке свой обработчик", "Обработчик вызывается дважды", "Событие отправляется на сервер", "Один обработчик на общем родителе"]),
            new("Как подключить файл-модуль в браузере?", "Модули", 1, "Атрибут type=\"module\" включает import/export в браузере.", ["<script src=\"app.js\" async>", "<script type=\"module\" src=\"app.js\">", "<link rel=\"module\" href=\"app.js\">", "<module src=\"app.js\">"]),
            new("Сколько экспортов по умолчанию (export default) может быть в одном файле?", "Модули", 0, "Экспорт по умолчанию — только один на модуль, именованных — сколько угодно.", ["Один", "Два", "Сколько угодно", "Ни одного"]),
        ]),
        ["Тест: TypeScript"] = ("medium", 10,
        [
            new("Когда TypeScript находит ошибки типов?", "TypeScript", 1, "Проверка типов идёт при компиляции и прямо в редакторе — до запуска программы.", ["Только во время работы программы", "До запуска: в редакторе и при компиляции", "Только на сервере", "Никогда, это делает браузер"]),
            new("Что означает знак ? в interface Student { email?: string }?", "Типы", 2, "Знак вопроса делает поле необязательным: его можно не указывать.", ["Поле обязательное", "Поле только для чтения", "Поле необязательное", "Поле может быть числом"]),
            new("Какой тип разрешает только значения 'draft' | 'published'?", "Типы", 0, "Объединение строковых литералов разрешает только перечисленные строки.", ["type Status = 'draft' | 'published'", "type Status = string", "type Status = any", "type Status = object"]),
            new("Почему стоит избегать any?", "Типы", 3, "any отключает проверку типов: ошибка пройдёт незамеченной до запуска.", ["Он медленный", "Его нельзя скомпилировать", "Он занимает больше памяти", "Он выключает проверку типов"]),
            new("Что такое generic в function first<T>(items: T[]): T?", "Generics", 1, "T — тип-параметр: функция работает с массивом любого типа и возвращает элемент того же типа.", ["Специальный тип чисел", "Тип-параметр, который подставляется при вызове", "Ошибка синтаксиса", "Тип для классов"]),
        ]),
        ["Тест: анализ данных"] = ("medium", 10,
        [
            new("Что делает df.groupby('city')['price'].sum()?", "groupby", 2, "groupby разбивает таблицу на группы по городу и суммирует цену в каждой.", ["Сортирует по городу", "Удаляет дубликаты городов", "Считает сумму цен для каждого города", "Считает число городов"]),
            new("Какой параметр merge оставит все строки левой таблицы?", "merge", 1, "how='left' — как LEFT JOIN в SQL.", ["how='inner'", "how='left'", "how='right'", "how='cross'"]),
            new("После merge строк стало больше, чем было. Что вероятнее всего?", "merge", 0, "Если ключ повторяется в правой таблице, каждая левая строка размножается.", ["Ключ повторяется в правой таблице", "Pandas добавил пустые строки", "Это нормально всегда", "Удалились дубликаты"]),
            new("Какой метод склеивает таблицы друг под другом?", "concat", 3, "pd.concat([a, b]) ставит таблицы одну под другой; merge соединяет по ключу.", ["merge", "join", "groupby", "concat"]),
            new("Что делает pd.pivot_table?", "Сводные таблицы", 1, "pivot_table строит сводную таблицу, как в Excel: строки, столбцы и агрегат.", ["Поворачивает график", "Строит сводную таблицу", "Удаляет пропуски", "Сохраняет в Excel"]),
            new("Какой вывод по данным самый полезный?", "Выводы", 2, "Хороший вывод: факт + сравнение + что это значит для решения.", ["В Алматы выручка 12 млн", "Данных много", "Алматы даёт 45% выручки, но средний чек там на 15% ниже — стоит проверить скидки", "График красивый"]),
        ]),
        ["Тест: исследование пользователей"] = ("easy", 10,
        [
            new("Какой вопрос лучше задать на интервью?", "Интервью", 1, "Вопросы о реальном прошлом опыте дают честные ответы, а о гипотетическом будущем — вежливые «да».", ["Вам бы понравилось наше приложение?", "Расскажите, как вы готовились к последнему экзамену", "Правда ведь, напоминания удобны?", "Сколько вы готовы заплатить?"]),
            new("Сколько интервью обычно достаточно, чтобы увидеть повторяющиеся проблемы?", "Интервью", 0, "В качественных исследованиях после 5–8 разговоров ответы начинают повторяться.", ["5–8", "1", "500", "10 000"]),
            new("Что такое персона?", "Персоны", 2, "Персона — собирательный портрет пользователя на основе исследования: цели, боли, контекст.", ["Реальный пользователь с паспортными данными", "Вся целевая аудитория", "Собирательный портрет пользователя на основе исследования", "Аватар в профиле"]),
            new("Что показывает Customer Journey Map?", "CJM", 3, "CJM — путь пользователя по этапам: действия, мысли, эмоции, точки контакта и боли.", ["Структуру базы данных", "Карту офиса", "План спринта", "Шаги пользователя к цели, его эмоции и боли"]),
            new("Чем качественные исследования отличаются от количественных?", "Методы", 1, "Качественные (интервью) отвечают на «почему?», количественные (опросы, аналитика) — на «сколько?».", ["Качественные дороже", "Качественные отвечают на «почему?», количественные — на «сколько?»", "Это одно и то же", "Количественные проводят только с 5 людьми"]),
        ]),
        ["Тест: дизайн-системы и тестирование"] = ("medium", 10,
        [
            new("Чем дизайн-система отличается от UI-кита?", "Дизайн-система", 2, "UI-кит — это библиотека компонентов; дизайн-система добавляет правила, токены, документацию и код.", ["Ничем", "UI-кит больше", "Дизайн-система включает ещё правила, токены, документацию и код", "Дизайн-система — это только цвета"]),
            new("Что такое дизайн-токен?", "Дизайн-система", 0, "Токен — именованное базовое значение (цвет, отступ, радиус), которое используется везде.", ["Именованное базовое значение: цвет, отступ, радиус", "Пароль от Figma", "Компонент кнопки", "Иконка"]),
            new("Сколько участников юзабилити-теста обычно находит большинство проблем?", "Тестирование", 1, "Около 5 участников находят примерно 85% проблем интерфейса.", ["1", "5", "50", "500"]),
            new("Участник теста застрял. Что лучше сделать?", "Тестирование", 3, "Подсказка испортит результат. Вопрос «что бы вы сделали?» помогает понять ход мыслей.", ["Показать, куда нажать", "Закончить тест", "Сказать, что он ошибся", "Спросить: «Что бы вы сделали сейчас?»"]),
            new("Какой минимальный контраст текста к фону требует WCAG AA?", "Визуальный дизайн", 2, "Для обычного текста — не меньше 4.5:1.", ["1:1", "2:1", "4.5:1", "10:1"]),
        ]),
        ["Тест: структуры данных"] = ("medium", 15,
        [
            new("Какая структура работает по принципу LIFO?", "Стек", 0, "Стек: последний положенный элемент забирается первым, как стопка тарелок.", ["Стек", "Очередь", "Хеш-таблица", "Дерево"]),
            new("Какая средняя сложность поиска по ключу в Dictionary?", "Хеш-таблицы", 1, "Хеш-функция сразу указывает на ячейку, поэтому в среднем — O(1).", ["O(n)", "O(1)", "O(log n)", "O(n²)"]),
            new("Что такое коллизия в хеш-таблице?", "Хеш-таблицы", 2, "Коллизия — два разных ключа дали одинаковый хеш и попали в одну ячейку.", ["Удаление ключа", "Переполнение памяти", "Два разных ключа с одинаковым хешем", "Повторный ключ"]),
            new("Как обойти бинарное дерево поиска, чтобы получить значения отсортированными?", "Деревья", 3, "In-order: левое поддерево → узел → правое поддерево.", ["Pre-order", "Post-order", "В ширину", "In-order (левое — узел — правое)"]),
            new("Какая структура нужна для обхода графа в ширину?", "Очередь", 1, "BFS берёт вершины в порядке добавления — нужна очередь (FIFO).", ["Стек", "Очередь", "Множество", "Куча"]),
            new("Почему дерево поиска может стать медленным?", "Деревья", 0, "При вставке отсортированных данных дерево вырождается в цепочку, и поиск становится O(n).", ["Оно вытянулось в «палку» из-за отсортированных вставок", "В нём слишком много листьев", "Оно хранит строки", "Оно слишком сбалансировано"]),
        ]),
        ["Тест: графы и динамическое программирование"] = ("hard", 15,
        [
            new("Что находит поиск в ширину (BFS) в невзвешенном графе?", "BFS", 2, "BFS обходит граф волнами и находит путь с минимальным числом рёбер.", ["Самый длинный путь", "Все циклы", "Кратчайший путь по числу рёбер", "Минимальное остовное дерево"]),
            new("Какой алгоритм подходит для кратчайшего пути с весами рёбер (без отрицательных)?", "Дейкстра", 1, "Дейкстра работает с неотрицательными весами; для отрицательных — Беллман — Форд.", ["BFS", "Алгоритм Дейкстры", "Бинарный поиск", "Сортировка слиянием"]),
            new("Какова сложность обхода графа BFS или DFS?", "Графы", 3, "Каждая вершина и каждое ребро обрабатываются один раз — O(V + E).", ["O(1)", "O(V²·E)", "O(log V)", "O(V + E)"]),
            new("В чём главная идея динамического программирования?", "ДП", 0, "Задачу решают через ответы на меньшие подзадачи и запоминают их, чтобы не считать дважды.", ["Решать через подзадачи и запоминать их ответы", "Перебрать все варианты", "Сортировать данные", "Использовать только рекурсию без памяти"]),
            new("Можно шагать на 1 или 2 ступеньки. Какая формула для числа способов ways[i]?", "ДП", 2, "На i-ю ступеньку попадаем с (i−1) или с (i−2): ways[i] = ways[i−1] + ways[i−2].", ["ways[i] = 2 · i", "ways[i] = ways[i−1] · 2", "ways[i] = ways[i−1] + ways[i−2]", "ways[i] = i²"]),
        ]),
        ["Тест: классификация"] = ("medium", 10,
        [
            new("Что предсказывает логистическая регрессия?", "Логистическая регрессия", 1, "Она выдаёт вероятность класса (от 0 до 1), а по порогу — сам класс.", ["Любое число", "Вероятность принадлежности к классу", "Кластеры", "Цену"]),
            new("95% студентов сдают. Модель всегда говорит «сдаст». Её accuracy?", "Метрики", 2, "Она права в 95 случаях из 100, но бесполезна: не находит ни одного отстающего.", ["50%", "0%", "95%", "100%"]),
            new("Что показывает recall (полнота)?", "Метрики", 0, "Recall = TP / (TP + FN): какую долю реальных положительных случаев нашла модель.", ["Какую долю реальных случаев модель нашла", "Долю верных среди отмеченных", "Скорость обучения", "Размер выборки"]),
            new("Какой параметр ограничивает переобучение дерева решений?", "Деревья", 3, "max_depth ограничивает глубину дерева, и оно не «зазубривает» данные.", ["n_jobs", "random_state", "fit_intercept", "max_depth"]),
            new("Что такое случайный лес?", "Ансамбли", 1, "Много деревьев, обученных на разных частях данных, голосуют вместе.", ["Одно очень глубокое дерево", "Много деревьев, которые голосуют вместе", "Нейросеть", "Метод очистки данных"]),
        ]),
    };

    public static void Run(AppDbContext db)
    {
        // Demo courses only, and not ones an admin has changed in the course studio.
        var lessons = db.Lessons.Include(l => l.Module).ThenInclude(m => m.Course)
            .Where(l => (l.Type == "test" || l.Type == "assignment") && l.Module.Course.TeacherId == null && l.Module.Course.EditedAt == null).ToList();
        var tests = db.Tests.Include(t => t.Questions).Where(t => t.LessonId != null).ToDictionary(t => t.LessonId!.Value);
        var assigned = db.Assignments.Where(a => a.LessonId != null).ToDictionary(a => a.LessonId!.Value);

        foreach (var l in lessons.Where(l => l.Type == "test"))
        {
            if (!QuizOf(l.Title, out var difficulty, out var minutes, out var qs)) continue;
            if (!tests.TryGetValue(l.Id, out var test))
            {
                db.Tests.Add(test = new TestEntity
                {
                    CourseId = l.Module.CourseId, LessonId = l.Id, Title = l.Title.Replace("Тест: ", "").Replace("Quiz: ", ""),
                    Difficulty = difficulty, Minutes = minutes,
                });
            }
            // New questions go to the end: attempts store answers by position, so existing ones keep their place.
            var have = test.Questions.Select(q => q.Text).ToHashSet();
            var order = test.Questions.Count == 0 ? 0 : test.Questions.Max(q => q.Order) + 1;
            foreach (var q in qs.Where(q => !have.Contains(q.Text)))
                test.Questions.Add(new QuestionEntity
                {
                    Order = order++, Text = q.Text, Topic = q.Topic, Correct = q.Correct, Explanation = q.Explanation,
                    Options = string.Join('\n', q.Options), Code = q.Code,
                });
            l.Duration = $"{test.Questions.Count} вопр.";
            Translate(l.Title, qs, test);
        }

        var due = 7 + 3 * assigned.Count;
        foreach (var l in lessons.Where(l => l.Type == "assignment"))
        {
            // The task text follows the lesson, so a content update reaches existing assignments too.
            if (assigned.TryGetValue(l.Id, out var existing)) { existing.Description = l.Body; continue; }
            db.Assignments.Add(new AssignmentEntity
            {
                CourseId = l.Module.CourseId, LessonId = l.Id, Title = l.Title.Replace("Практика: ", ""),
                Description = l.Body, MaxScore = 100, Xp = 100, DueDays = due, Formats = ".zip,.pdf,.docx,.sql,.php,.js,.py,.ipynb,.fig,.png", MaxMb = 25,
            });
            due += 3;
        }
        db.SaveChanges();
    }

    /// <summary>All questions of a demo quiz: the first set plus <see cref="MoreQuestions"/>, or a module quiz.</summary>
    private static bool QuizOf(string title, out string difficulty, out int minutes, out Q[] questions)
    {
        if (Quizzes.TryGetValue(title, out var quiz) || ModuleQuizzes.TryGetValue(title, out quiz))
        {
            (difficulty, minutes, questions) = quiz;
            questions = [.. questions, .. MoreQuestions.GetValueOrDefault(title, [])];
            return true;
        }
        (difficulty, minutes, questions) = ("medium", 10, []);
        return false;
    }

    // ------------------------------------------------------------------ translations

    /// <summary>A question in Kazakh or English: same position in the quiz, same option order.</summary>
    private record Tq(string Text, string Topic, string Explanation, string[] Options);

    private static readonly Lazy<Dictionary<string, Dictionary<string, Tq[]>>> Translations = new(() => new()
    {
        ["kk"] = Kk1.Concat(Kk2).ToDictionary(),
        ["en"] = En1.Concat(En2).ToDictionary(),
    });

    /// <summary>Writes the Kazakh / English versions into each question's I18n (see Services/ContentText).</summary>
    private static void Translate(string quiz, Q[] questions, TestEntity test)
    {
        var langs = Translations.Value
            .Select(t => (Lang: t.Key, Items: t.Value.GetValueOrDefault(quiz)))
            .Where(t => t.Items != null).ToList();
        foreach (var (lang, items) in langs)
            if (items!.Length != questions.Length)
                throw new InvalidOperationException($"Quiz «{quiz}»: {lang} has {items.Length} questions, expected {questions.Length}.");

        for (var i = 0; i < questions.Length; i++)
        {
            var entity = test.Questions.FirstOrDefault(q => q.Text == questions[i].Text);
            if (entity == null) continue;
            var fields = new Dictionary<string, Dictionary<string, string>>();
            foreach (var (lang, items) in langs)
            {
                var t = items![i];
                if (t.Options.Length != questions[i].Options.Length)
                    throw new InvalidOperationException($"Quiz «{quiz}», question {i + 1}: {lang} has {t.Options.Length} options, expected {questions[i].Options.Length}.");
                fields[lang] = new()
                {
                    ["Text"] = t.Text, ["Topic"] = t.Topic, ["Explanation"] = t.Explanation, ["Options"] = string.Join('\n', t.Options),
                };
            }
            entity.I18n = ContentText.Write(fields);
        }
    }
}
