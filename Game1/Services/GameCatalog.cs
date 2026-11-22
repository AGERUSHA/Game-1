namespace Game1.Services;

/// <summary>
/// One game in the "Game zone".
/// Category drives the accent color: code | data | web | algo | sec | quiz.
/// Playable = false → shown as a "coming soon" concept card.
/// </summary>
public record GameInfo(
    string Id, string Title, string Tagline, string Category, string Icon,
    int Minutes, int Difficulty, string Topic, string Skill, int MaxXp, bool Playable = true, string Mode = "solo");

/// <summary>Catalog of games shown in the hub. Game content lives in wwwroot/js/games/*.js and changes every round.</summary>
public class GameCatalog(LangService l)
{
    private string T(string ru, string kk, string en) => l.T(ru, kk, en);

    public List<GameInfo> All() =>
    [
        new("kodl", T("Кодл", "Кодл", "Codle"),
            T("Угадай IT-слово в 3D: слово дня, марафон на 3 минуты и подсказки.", "IT-сөзді 3D-де тап: күн сөзі, 3 минуттық марафон және кеңестер.", "Guess the IT word in 3D: daily word, a 3-minute marathon and helps."),
            "quiz", "spell-check", 5, 1, T("Термины", "Терминдер", "Terms"), T("Словарь разработчика", "Әзірлеуші сөздігі", "Dev vocabulary"), 80),
        new("bughunt", T("Баг-хантер", "Баг-хантер", "Bug hunter"),
            T("Найди строку с ошибкой быстрее таймера. Комбо за серию.", "Қате жолды таймерден жылдам тап.", "Spot the buggy line before the timer runs out."),
            "code", "bug", 4, 2, "PHP · JS · Python · SQL", T("Код-ревью", "Код-ревью", "Code review"), 120),
        new("output", T("Что выведет?", "Не шығарады?", "What's the output?"),
            T("Прочитай код и предскажи результат. Разбор после каждого ответа.", "Кодты оқып, нәтижені болжа.", "Read the code and predict what it prints."),
            "code", "terminal", 4, 2, "JS · Python · PHP", T("Трассировка кода", "Кодты трассировкалау", "Code tracing"), 100),
        new("puzzle", T("Код-пазл", "Код-пазл", "Code puzzle"),
            T("Собери программу из перемешанных строк. Осторожно: есть лишние!", "Араласқан жолдардан бағдарлама құрастыр.", "Rebuild the program from shuffled lines. Watch out for decoys!"),
            "code", "puzzle", 5, 2, "PHP · JS · Python", T("Структура программ", "Бағдарлама құрылымы", "Program structure"), 90),
        new("sqldet", T("SQL-детектив", "SQL-детектив", "SQL detective"),
            T("В EDU-Сити украли Золотую сову. Найди вора настоящими SQL-запросами.", "EDU-Сити-де Алтын үкі ұрланды. Ұрыны SQL арқылы тап.", "The Golden Owl was stolen in EDU City. Catch the thief with real SQL."),
            "data", "search", 12, 3, "SQL: SELECT · JOIN · WHERE", T("Реальный SQL", "Нақты SQL", "Real SQL"), 200),
        new("sort", T("Будь сортировкой", "Сұрыптау бол", "Be the sort"),
            T("Сортируй кристаллы шаг за шагом, как настоящий алгоритм.", "Кристалдарды алгоритм сияқты сұрыпта.", "Sort the crystals step by step, exactly like the algorithm."),
            "algo", "bar-chart-3", 4, 2, T("Сортировки", "Сұрыптаулар", "Sorting"), T("Алгоритмы", "Алгоритмдер", "Algorithms"), 90),
        new("robot", T("Робот Мысықай", "Робот Мысықай", "Robo-Mysykai"),
            T("Запрограммируй робота-котика: шаги, повороты и функции.", "Робот-мысықты бағдарламала: қадамдар, бұрылыстар, функциялар.", "Program the robot kitten with moves, turns and functions."),
            "algo", "bot", 6, 2, T("Циклы и функции", "Циклдер мен функциялар", "Loops & functions"), T("Алгоритмическое мышление", "Алгоритмдік ойлау", "Algorithmic thinking"), 120),
        new("regex", T("Регулярка-ниндзя", "Регекс-ниндзя", "Regex ninja"),
            T("Напиши регулярку, которая ловит всё слева и ничего справа.", "Сол жақтағының бәрін ұстайтын регекс жаз.", "Write a regex that matches everything left and nothing right."),
            "web", "regex", 5, 3, "RegExp", T("Регулярные выражения", "Тұрақты өрнектер", "Regular expressions"), 100),
        new("blitz", T("Блиц-викторина", "Блиц-викторина", "Blitz quiz"),
            T("60 секунд, вопросы по всем курсам. Быстрее ответ — больше очков.", "60 секунд, барлық курстар бойынша сұрақтар.", "60 seconds of questions across all courses. Faster is better."),
            "quiz", "zap", 1, 1, T("Все курсы", "Барлық курстар", "All courses"), T("Быстрые знания", "Жылдам білім", "Quick recall"), 60),

        new("garden", T("CSS-оранжерея", "CSS-жылыжай", "CSS greenhouse"),
            T("Расставь горшки Мысықай с помощью flexbox и grid.", "Мысықайдың құмыраларын flexbox пен grid арқылы орналастыр.", "Arrange Mysykai's plants with flexbox and grid."),
            "web", "flower-2", 5, 1, "Flexbox · Grid", T("Вёрстка", "Беттеу", "Layout"), 90),

        // ---- Concepts (coming soon) ----
        new("fortress", T("Кибер-крепость", "Кибер-қамал", "Cyber fortress"),
            T("Tower defense: защищай сервер от SQL-инъекций и XSS правильным кодом.", "Серверді SQL-инъекция мен XSS-тен қорға.", "Tower defense: protect the server from SQLi and XSS with the right fix."),
            "sec", "castle", 8, 3, "OWASP Top 10", T("Безопасность", "Қауіпсіздік", "Security"), 150, Playable: false),
        new("duel", T("Дуэль 1×1", "Дуэль 1×1", "Duel 1×1"),
            T("Вызови одногруппника: одинаковые задачи, кто быстрее и точнее.", "Топтасыңды шақыр: кім жылдам әрі дәл.", "Challenge a classmate: same tasks, fastest and most accurate wins."),
            "quiz", "swords", 5, 2, T("Все курсы", "Барлық курстар", "All courses"), T("Соревнование", "Жарыс", "Competition"), 40, Playable: false, Mode: "duel"),
        new("senior", T("Кто хочет стать сеньором?", "Кім сеньор болғысы келеді?", "Who wants to be a senior?"),
            T("15 вопросов от джуна до сеньора с подсказками.", "Джуннан сеньорға дейін 15 сұрақ.", "15 questions from junior to senior with lifelines."),
            "quiz", "crown", 10, 3, T("Все курсы", "Барлық курстар", "All courses"), T("Глубокие знания", "Терең білім", "Deep knowledge"), 150, Playable: false),
        new("git", T("Git-ветки", "Git-тармақтар", "Git branches"),
            T("Командами git приведи дерево коммитов к цели.", "git командаларымен коммит ағашын мақсатқа жеткіз.", "Use git commands to shape the commit tree."),
            "sec", "git-branch", 6, 2, "Git", T("Контроль версий", "Нұсқаларды басқару", "Version control"), 100, Playable: false),
    ];

    public GameInfo? Find(string id) => All().FirstOrDefault(g => g.Id == id);

    /// <summary>"What it teaches" + the course it belongs to + practical tips, shown on the intro screen.</summary>
    public record GameGuide(string Teaches, int? CourseId, string[] Tips);

    public GameGuide? Guide(string id) => id switch
    {
        "kodl" => new(T("Словарь разработчика: термины из кода, баз данных, Git и веба — и что они значат.", "Әзірлеуші сөздігі: код, деректер қоры, Git және веб терминдері мен олардың мағынасы.", "Developer vocabulary: terms from code, databases, Git and the web — and what they mean."),
            8, [T("Начните со слова с разными гласными: AUDIO, QUERY, ARRAY.", "Әртүрлі дауысты әріптері бар сөзден бастаңыз: AUDIO, QUERY, ARRAY.", "Start with a word full of different vowels: AUDIO, QUERY, ARRAY."),
                T("Жёлтая буква есть в слове, но не здесь — переставьте её.", "Сары әріп сөзде бар, бірақ мұнда емес — орнын ауыстырыңыз.", "A yellow letter is in the word but not here — move it."),
                T("В марафоне не тратьте время на одно слово: подсказка стоит 10 секунд, а бонус за слово — до 35.", "Марафонда бір сөзге көп уақыт жұмсамаңыз: кеңес 10 секунд, ал сөз бонусы — 35-ке дейін.", "In the marathon don't get stuck: a help costs 10 s, a solved word gives up to 35 s.")]),
        "bughunt" => new(T("Код-ревью: находить ошибки в чужом коде — опечатки, логику, граничные случаи.", "Код-ревью: бөтен кодтағы қателерді табу — қате жазу, логика, шекаралық жағдайлар.", "Code review: spotting bugs in someone else's code — typos, logic, edge cases."),
            3, [T("Сначала прочитайте, что функция должна делать, потом ищите, где она делает другое.", "Алдымен функция не істеуі керек екенін оқыңыз, сосын басқаша істейтін жерін іздеңіз.", "Read what the function should do first, then look for where it does something else."),
                T("Частые баги: опечатка в имени переменной, < вместо <=, забытый return.", "Жиі қателер: айнымалы атындағы қате, <= орнына <, ұмытылған return.", "Common bugs: a typo in a variable name, < instead of <=, a missing return.")]),
        "output" => new(T("Трассировка: выполнять код в уме и точно предсказывать результат.", "Трассировка: кодты ойша орындап, нәтижені дәл болжау.", "Tracing: running code in your head and predicting the result exactly."),
            3, [T("Записывайте значения переменных на каждой строке — как в отладчике.", "Әр жолдағы айнымалы мәндерін жазып отырыңыз — отладчиктегідей.", "Track every variable line by line — like a debugger."),
                T("Помните ловушки: 0.1 + 0.2, целочисленное деление, изменяемые списки.", "Тұзақтарды есте сақтаңыз: 0.1 + 0.2, бүтін бөлу, өзгермелі тізімдер.", "Remember the traps: 0.1 + 0.2, integer division, mutable lists.")]),
        "puzzle" => new(T("Структура программ: порядок строк, вложенность блоков и лишний код.", "Бағдарлама құрылымы: жолдар реті, блоктардың кірістірілуі және артық код.", "Program structure: line order, nested blocks and code that doesn't belong."),
            4, [T("Найдите первую и последнюю строку — объявление функции и return.", "Бірінші және соңғы жолды табыңыз — функцияны жариялау және return.", "Find the first and last line — the function header and the return."),
                T("Отступы подсказывают, какая строка внутри цикла или условия.", "Шегіністер қай жол цикл не шарт ішінде екенін көрсетеді.", "Indentation tells you which line sits inside a loop or condition.")]),
        "sqldet" => new(T("Настоящий SQL: SELECT, WHERE, JOIN и LIKE на живой базе данных.", "Нақты SQL: тірі деректер қорында SELECT, WHERE, JOIN және LIKE.", "Real SQL: SELECT, WHERE, JOIN and LIKE on a live database."),
            2, [T("Начните с отчёта о преступлении: SELECT * FROM crime_reports WHERE …", "Қылмыс туралы есептен бастаңыз: SELECT * FROM crime_reports WHERE …", "Start with the crime report: SELECT * FROM crime_reports WHERE …"),
                T("Связывайте таблицы через JOIN по id — так находятся показания и машины.", "Кестелерді id бойынша JOIN арқылы байланыстырыңыз — куәлік пен көліктер осылай табылады.", "Join tables on id — that's how you find statements and cars."),
                T("Каждая подсказка и каждое ложное обвинение уменьшают награду.", "Әр кеңес пен әр жалған айыптау марапатты азайтады.", "Every hint and every false accusation lowers the reward.")]),
        "sort" => new(T("Алгоритмы сортировки шаг за шагом: сравнения, обмены и почему они работают.", "Сұрыптау алгоритмдері қадам-қадаммен: салыстыру, алмастыру және неге жұмыс істейтіні.", "Sorting algorithms step by step: comparisons, swaps and why they work."),
            6, [T("Пузырёк: меняйте пару, только если левый больше правого.", "Көпіршік: сол жақтағы оң жақтағыдан үлкен болса ғана ауыстырыңыз.", "Bubble: swap a pair only when the left one is bigger."),
                T("Выбором: найдите минимум неотсортированной части и поставьте его в начало.", "Таңдау: сұрыпталмаған бөліктің минимумын тауып, басына қойыңыз.", "Selection: find the minimum of the unsorted part and put it first.")]),
        "robot" => new(T("Алгоритмическое мышление: последовательность команд, циклы через функцию и отладка маршрута.", "Алгоритмдік ойлау: командалар тізбегі, функция арқылы цикл және маршрутты жөндеу.", "Algorithmic thinking: command sequences, loops through a function and debugging a route."),
            6, [T("Повторяющийся кусок маршрута вынесите в F1 — программа станет короче.", "Маршруттың қайталанатын бөлігін F1-ге шығарыңыз — бағдарлама қысқарады.", "Move a repeating part of the route into F1 — the program gets shorter."),
                T("F1, который вызывает сам себя, — это цикл. Следите, чтобы он заканчивался.", "Өзін-өзі шақыратын F1 — бұл цикл. Оның аяқталуын қадағалаңыз.", "An F1 that calls itself is a loop. Make sure it ends.")]),
        "regex" => new(T("Регулярные выражения: классы символов, якоря, квантификаторы и группы.", "Тұрақты өрнектер: таңба кластары, зәкірлер, квантификаторлар және топтар.", "Regular expressions: character classes, anchors, quantifiers and groups."),
            3, [T("^ и $ привязывают шаблон к началу и концу строки.", "^ және $ үлгіні жолдың басы мен соңына байлайды.", "^ and $ pin the pattern to the start and end of the string."),
                T("Чем короче регулярка, тем больше звёзд — но сначала добейтесь правильности.", "Регекс неғұрлым қысқа болса, соғұрлым жұлдыз көп — бірақ алдымен дұрыстыққа жетіңіз.", "Shorter regexes earn more stars — but get it right first.")]),
        "blitz" => new(T("Быстрое повторение всех курсов: термины, синтаксис, правила.", "Барлық курстарды жылдам қайталау: терминдер, синтаксис, ережелер.", "Quick recall across all courses: terms, syntax, rules."),
            null, [T("Не задерживайтесь: ошибка стоит 3 секунды, а серия из 5 даёт комбо.", "Кідірмеңіз: қате 3 секунд тұрады, ал 5 қатар дұрыс жауап комбо береді.", "Don't linger: a mistake costs 3 s, a streak of 5 gives a combo."),
                T("Клавиши 1–4 и стрелки ← → отвечают быстрее мыши.", "1–4 пернелері мен ← → бағыттары тінтуірден жылдам.", "Keys 1–4 and arrows ← → are faster than the mouse.")]),
        "garden" => new(T("Вёрстка: flexbox и grid — выравнивание, порядок и сетки.", "Беттеу: flexbox пен grid — туралау, рет және торлар.", "Layout: flexbox and grid — alignment, order and grids."),
            5, [T("justify-content двигает по главной оси, align-items — по поперечной.", "justify-content негізгі ось бойымен, align-items — көлденең ось бойымен жылжытады.", "justify-content moves along the main axis, align-items across it."),
                T("Меньше свойств — больше звёзд: ищите одно точное правило.", "Қасиет аз болса — жұлдыз көп: бір дәл ережені іздеңіз.", "Fewer declarations, more stars: look for the one exact rule.")]),
        _ => null,
    };

    /// <summary>Same "game of the day" for everyone, changes at midnight.</summary>
    public GameInfo GameOfDay()
    {
        var playable = All().Where(g => g.Playable && g.Id != "kodl").ToList();
        return playable[DateTime.Today.DayOfYear % playable.Count];
    }
}
