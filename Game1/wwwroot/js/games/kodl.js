/* Codle — Wordle for developers, in 3D.
   Modes: daily word (same for everyone, keeps a streak), practice (random word), marathon (3 minutes, as many words as possible).
   Helps (once per word): reveal a letter, remove 3 wrong letters, show the meaning.
   The board is drawn by view3D (Three.js via Edu3D) or, without WebGL / with 3D off, by viewDom. */
(function () {
  "use strict";
  const G = window.EduGames, K = window.KODL_T, $ = (s) => document.querySelector(s);

  // 5-letter IT terms with a short meaning (ru / kk / en)
  const WORDS = [
    ["ARRAY", "Упорядоченный набор элементов с индексами", "Индекстері бар реттелген элементтер жиыны", "An ordered collection of elements with indexes"],
    ["CLASS", "Шаблон объектов в ООП", "ООП-тағы объектілер үлгісі", "A blueprint for objects in OOP"],
    ["CONST", "Объявление неизменяемой переменной", "Өзгермейтін айнымалыны жариялау", "Declares a variable that can't be reassigned"],
    ["WHILE", "Цикл, пока условие истинно", "Шарт ақиқат болғанша цикл", "A loop that runs while a condition holds"],
    ["BREAK", "Досрочный выход из цикла", "Циклден мерзімінен бұрын шығу", "Exits a loop early"],
    ["FETCH", "Функция JS для HTTP-запросов", "HTTP-сұрауларға арналған JS функциясы", "The JS function for HTTP requests"],
    ["QUERY", "Запрос к базе данных", "Деректер қорына сұрау", "A request to a database"],
    ["INDEX", "Структура для быстрого поиска в таблице", "Кестеде жылдам іздеу құрылымы", "A structure that speeds up table lookups"],
    ["MERGE", "Слияние веток в Git", "Git-те тармақтарды біріктіру", "Joining branches in Git"],
    ["STACK", "Структура «последним пришёл — первым ушёл»", "«Соңғы келген — бірінші кетеді» құрылымы", "Last-in, first-out structure"],
    ["QUEUE", "Структура «первым пришёл — первым ушёл»", "«Бірінші келген — бірінші кетеді» құрылымы", "First-in, first-out structure"],
    ["TUPLE", "Неизменяемая последовательность в Python", "Python-дағы өзгермейтін тізбек", "An immutable sequence in Python"],
    ["FLOAT", "Число с плавающей точкой", "Жылжымалы нүктелі сан", "A floating-point number"],
    ["PRINT", "Вывод в консоль в Python", "Python-да консольге шығару", "Prints to the console in Python"],
    ["YIELD", "Возврат значения из генератора", "Генератордан мән қайтару", "Returns a value from a generator"],
    ["ASYNC", "Асинхронная функция", "Асинхронды функция", "An asynchronous function"],
    ["AWAIT", "Ожидание результата промиса", "Промис нәтижесін күту", "Waits for a promise to resolve"],
    ["CACHE", "Быстрое хранилище готовых результатов", "Дайын нәтижелердің жылдам қоймасы", "Fast storage for ready results"],
    ["CLONE", "Скопировать репозиторий себе", "Репозиторийді өзіңізге көшіру", "Copy a repository locally"],
    ["DEBUG", "Поиск и исправление ошибок", "Қателерді іздеу және түзету", "Finding and fixing bugs"],
    ["ERROR", "Ошибка при выполнении", "Орындау кезіндегі қате", "Something went wrong at runtime"],
    ["EVENT", "Событие: клик, ввод, загрузка", "Оқиға: басу, енгізу, жүктеу", "Something that happens: click, input, load"],
    ["FALSE", "Логическая «ложь»", "Логикалық «жалған»", "Boolean false"],
    ["FIELD", "Поле класса или таблицы", "Класс немесе кесте өрісі", "A class or table field"],
    ["GRAPH", "Вершины и рёбра между ними", "Төбелер мен олардың арасындағы қырлар", "Vertices connected by edges"],
    ["LINUX", "Популярная ОС для серверов", "Серверлерге арналған танымал ОЖ", "A popular server operating system"],
    ["LOGIN", "Вход в систему", "Жүйеге кіру", "Signing in"],
    ["MODEL", "M в MVC: данные и логика", "MVC-дағы M: деректер мен логика", "The M in MVC: data and logic"],
    ["MUTEX", "Блокировка для потоков", "Ағындарға арналған құлып", "A lock for threads"],
    ["PARSE", "Разобрать текст в структуру", "Мәтінді құрылымға талдау", "Turn text into a structure"],
    ["PIXEL", "Точка на экране", "Экрандағы нүкте", "A dot on the screen"],
    ["PROXY", "Посредник между клиентом и сервером", "Клиент пен сервер арасындағы делдал", "A middleman between client and server"],
    ["REACT", "JS-библиотека для интерфейсов", "Интерфейстерге арналған JS кітапханасы", "A JS library for building UIs"],
    ["REGEX", "Регулярное выражение", "Тұрақты өрнек", "A regular expression"],
    ["ROUTE", "Маршрут: URL → контроллер", "Маршрут: URL → контроллер", "Maps a URL to a controller"],
    ["SCOPE", "Область видимости переменной", "Айнымалының көріну аймағы", "Where a variable is visible"],
    ["SHELL", "Командная оболочка", "Командалық қабық", "A command-line shell"],
    ["SLICE", "Срез части массива или строки", "Массив не жол бөлігінің кесіндісі", "A slice of an array or string"],
    ["SPLIT", "Разбить строку на части", "Жолды бөліктерге бөлу", "Split a string into parts"],
    ["TABLE", "Таблица в базе данных", "Деректер қорындағы кесте", "A database table"],
    ["TOKEN", "Ключ доступа или лексема", "Қол жеткізу кілті немесе лексема", "An access key or a lexeme"],
    ["TRAIT", "Переиспользуемый набор методов в PHP", "PHP-дағы қайта қолданылатын әдістер жиыны", "A reusable set of methods in PHP"],
    ["VALUE", "Значение переменной", "Айнымалының мәні", "A variable's value"],
    ["BYTES", "Единицы данных по 8 бит", "8 биттік деректер бірліктері", "Units of 8 bits"],
    ["CHMOD", "Изменить права файла в Linux", "Linux-та файл құқығын өзгерту", "Change file permissions in Linux"],
    ["CRASH", "Аварийное падение программы", "Бағдарламаның апаттық құлауы", "A program crash"],
    ["FLOOR", "Округление вниз", "Төмен дөңгелектеу", "Round down"],
    ["FRAME", "Кадр анимации или фрейм", "Анимация кадры немесе фрейм", "An animation frame"],
    ["INPUT", "Поле ввода или входные данные", "Енгізу өрісі немесе кіріс деректер", "An input field or input data"],
    ["LAYER", "Слой архитектуры", "Архитектура қабаты", "An architecture layer"],
    ["LOCAL", "Локальный, не глобальный", "Жергілікті, жаһандық емес", "Local, not global"],
    ["MATCH", "Сопоставление с образцом", "Үлгімен салыстыру", "Pattern matching"],
    ["NGINX", "Веб-сервер и обратный прокси", "Веб-сервер және кері прокси", "A web server and reverse proxy"],
    ["PATCH", "HTTP-метод частичного обновления", "Ішінара жаңартудың HTTP әдісі", "HTTP method for partial updates"],
    ["PIVOT", "Опорный элемент в быстрой сортировке", "Жылдам сұрыптаудағы тірек элемент", "The pivot in quicksort"],
    ["RANGE", "Диапазон значений", "Мәндер ауқымы", "A range of values"],
    ["ROUND", "Округление числа", "Санды дөңгелектеу", "Round a number"],
    ["SHIFT", "Удалить первый элемент массива", "Массивтің бірінші элементін жою", "Remove the first array item"],
    ["SLEEP", "Пауза в выполнении", "Орындаудағы үзіліс", "Pause execution"],
    ["STYLE", "Оформление элемента в CSS", "CSS-тағы элемент безендіруі", "An element's CSS styling"],
    ["SUPER", "Обращение к родительскому классу", "Ата-ана класына жүгіну", "Calls the parent class"],
    ["SWIFT", "Язык Apple для iOS", "iOS-қа арналған Apple тілі", "Apple's language for iOS"],
    ["TIMER", "Таймер, отложенный вызов", "Таймер, кешіктірілген шақыру", "A timer, a delayed call"],
    ["TRACE", "След вызовов при ошибке", "Қате кезіндегі шақырулар ізі", "The call trace of an error"],
    ["UNION", "Объединение результатов SQL", "SQL нәтижелерін біріктіру", "Combine SQL results"],
    ["WHERE", "Условие фильтрации в SQL", "SQL-дағы сүзу шарты", "The SQL filter clause"],
    ["WRITE", "Запись данных", "Деректерді жазу", "Writing data"],
    ["CLICK", "Событие нажатия мышью", "Тышқанмен басу оқиғасы", "A mouse click event"],
    ["ASSET", "Статический ресурс: CSS, JS, картинки", "Статикалық ресурс: CSS, JS, суреттер", "A static asset: CSS, JS, images"],
    ["BLOCK", "Блок кода в фигурных скобках", "Фигуралы жақшадағы код блогы", "A code block in braces"],
    ["BUILD", "Сборка проекта", "Жобаны жинау", "Building the project"],
    ["CHAIN", "Цепочка вызовов методов", "Әдістерді шақыру тізбегі", "A chain of method calls"],
    ["COUNT", "Подсчёт количества строк", "Жолдар санын есептеу", "Counting rows"],
    ["GUARD", "Защитная проверка в начале функции", "Функция басындағы қорғаныш тексеру", "A defensive check at the start of a function"],
    ["ALERT", "Всплывающее окно в браузере", "Браузердегі қалқымалы терезе", "A browser pop-up"],
    ["STDIN", "Стандартный поток ввода программы", "Бағдарламаның стандартты енгізу ағыны", "The program's standard input stream"],
    ["REDIS", "Быстрое хранилище «ключ–значение» в памяти", "Жадтағы жылдам «кілт–мән» қоймасы", "A fast in-memory key–value store"],
    ["AGILE", "Гибкая методология разработки", "Икемді әзірлеу әдіснамасы", "A flexible development methodology"],
    ["ALIAS", "Псевдоним таблицы или команды", "Кесте не команда бүркеншік аты", "An alias for a table or a command"],
    ["BATCH", "Пакет записей, обрабатываемых вместе", "Бірге өңделетін жазбалар пакеті", "A batch of records processed together"],
    ["BLOBS", "Большие двоичные объекты в базе", "Дерекқордағы үлкен екілік объектілер", "Binary large objects in a database"],
    ["BRACE", "Фигурная скобка { }", "Фигуралы жақша { }", "A curly brace { }"],
    ["CHECK", "Ограничение CHECK в SQL", "SQL-дағы CHECK шектеуі", "The SQL CHECK constraint"],
    ["CHILD", "Дочерний элемент DOM или процесса", "DOM не процестің еншілес элементі", "A child node or process"],
    ["CHUNK", "Кусок данных при загрузке по частям", "Бөліктеп жүктегендегі деректер бөлігі", "A piece of data in chunked loading"],
    ["CLOSE", "Закрыть файл или соединение", "Файлды не байланысты жабу", "Close a file or a connection"],
    ["DEFER", "Отложить выполнение скрипта", "Скрипт орындалуын кейінге қалдыру", "Defer a script's execution"],
    ["DEQUE", "Двусторонняя очередь", "Екі жақты кезек", "A double-ended queue"],
    ["DIGIT", "Цифра числа", "Санның цифры", "A digit of a number"],
    ["ENUMS", "Перечисления именованных констант", "Аталған тұрақтылар тізбелері", "Enumerations of named constants"],
    ["FINAL", "Нельзя переопределить (Java)", "Қайта анықтауға болмайды (Java)", "Can't be overridden (Java)"],
    ["FLAGS", "Флаги — логические опции", "Жалаушалар — логикалық опциялар", "Flags — boolean options"],
    ["FLUSH", "Сбросить буфер на диск", "Буферді дискіге жазу", "Flush a buffer to disk"],
    ["FORKS", "Копии репозитория на GitHub", "GitHub-тағы репозиторий көшірмелері", "Copies of a repository on GitHub"],
    ["GRANT", "Выдать права в SQL", "SQL-да құқық беру", "Give privileges in SQL"],
    ["GROUP", "Группировка строк: GROUP BY", "Жолдарды топтау: GROUP BY", "Grouping rows: GROUP BY"],
    ["HEAPS", "Кучи — структура для приоритетов", "Үйінділер — басымдық құрылымы", "Heaps — a priority structure"],
    ["HOSTS", "Компьютеры в сети, файл hosts", "Желідегі компьютерлер, hosts файлы", "Machines on a network, the hosts file"],
    ["HTTPS", "Защищённый протокол веба", "Вебтің қорғалған хаттамасы", "The secure web protocol"],
    ["INNER", "Внутреннее соединение INNER JOIN", "INNER JOIN ішкі біріктіру", "An INNER JOIN"],
    ["JOINS", "Соединения таблиц в SQL", "SQL-дағы кестелерді біріктіру", "Table joins in SQL"],
    ["KAFKA", "Платформа потоков событий", "Оқиға ағындарының платформасы", "An event streaming platform"],
    ["LABEL", "Подпись поля формы <label>", "Форма өрісінің жазуы <label>", "A form field caption <label>"],
    ["LISTS", "Списки элементов", "Элементтер тізімдері", "Lists of items"],
    ["LOOPS", "Циклы: for, while", "Циклдер: for, while", "Loops: for, while"],
    ["MACRO", "Макрос — шаблон кода", "Макрос — код үлгісі", "A macro — a code template"],
    ["MAVEN", "Сборщик проектов на Java", "Java жобаларын жинаушы", "A Java build tool"],
    ["MIXIN", "Примесь — общий код для классов", "Миксин — сыныптарға ортақ код", "A mixin — shared code for classes"],
    ["MONGO", "Документная база MongoDB", "MongoDB құжаттық дерекқоры", "The MongoDB document database"],
    ["OAUTH", "Протокол входа через другой сервис", "Басқа қызмет арқылы кіру хаттамасы", "Sign-in through another service"],
    ["ORDER", "Сортировка ORDER BY", "ORDER BY сұрыптауы", "Sorting with ORDER BY"],
    ["OUTER", "Внешнее соединение OUTER JOIN", "OUTER JOIN сыртқы біріктіру", "An OUTER JOIN"],
    ["PANIC", "Аварийная остановка программы (Go)", "Бағдарламаның апаттық тоқтауы (Go)", "A crash stop of a program (Go)"],
    ["PATHS", "Пути к файлам", "Файлдарға жолдар", "File paths"],
    ["PIPES", "Каналы | между командами", "Командалар арасындағы | арналары", "Pipes | between commands"],
    ["PORTS", "Сетевые порты: 80, 443", "Желілік порттар: 80, 443", "Network ports: 80, 443"],
    ["QUOTA", "Лимит ресурсов", "Ресурстар лимиті", "A resource limit"],
    ["RAISE", "Выбросить исключение (Python)", "Ерекшелік лақтыру (Python)", "Raise an exception (Python)"],
    ["REDUX", "Хранилище состояния для React", "React үшін күй қоймасы", "A state store for React"],
    ["RESET", "Сбросить в начальное состояние", "Бастапқы күйге қайтару", "Reset to the initial state"],
    ["RETRY", "Повторить запрос после ошибки", "Қатеден кейін сұрауды қайталау", "Retry a request after a failure"],
    ["ROLES", "Роли и права пользователей", "Пайдаланушы рөлдері мен құқықтары", "User roles and permissions"],
    ["SCALA", "Язык на JVM", "JVM-дегі тіл", "A language on the JVM"],
    ["SCRUM", "Фреймворк спринтов в команде", "Командадағы спринттер фреймворкі", "A team sprint framework"],
    ["SETUP", "Настройка, установка", "Баптау, орнату", "Setup, installation"],
    ["SHARD", "Часть разделённой базы данных", "Бөлінген дерекқордың бөлігі", "A part of a split database"],
    ["SPAWN", "Запустить процесс или поток", "Процесс не ағынды іске қосу", "Start a process or a thread"],
    ["STASH", "Отложить изменения в git", "Git-те өзгерістерді уақытша сақтау", "Shelve changes in git"],
    ["TESTS", "Автотесты кода", "Кодтың автотесттері", "Automated code tests"],
    ["THROW", "Выбросить исключение", "Ерекшелік лақтыру", "Throw an exception"],
    ["TREES", "Деревья — иерархические структуры", "Ағаштар — иерархиялық құрылымдар", "Trees — hierarchical structures"],
    ["TYPES", "Типы данных", "Деректер типтері", "Data types"],
    ["VIEWS", "Представления в SQL или MVC", "SQL не MVC-дегі көріністер", "Views in SQL or MVC"],
    ["WATCH", "Следить за изменениями файлов", "Файл өзгерістерін бақылау", "Watch files for changes"],
    ["WIDTH", "Ширина элемента в CSS", "CSS-тағы элемент ені", "An element's width in CSS"],
    ["XPATH", "Язык путей в XML", "XML-дегі жолдар тілі", "A path language for XML"],
    ["EMAIL", "Электронная почта и её проверка", "Электрондық пошта және оны тексеру", "E-mail and its validation"],
    ["LINKS", "Ссылки <a> на странице", "Беттегі <a> сілтемелері", "Links <a> on a page"],
    ["CYCLE", "Цикл, повторение", "Цикл, қайталау", "A cycle, repetition"],
    ["DELTA", "Разница между значениями", "Мәндер арасындағы айырма", "A difference between values"],
    ["FLASK", "Лёгкий веб-фреймворк на Python", "Python-дағы жеңіл веб-фреймворк", "A lightweight Python web framework"],
    ["MYSQL", "Популярная реляционная СУБД", "Танымал реляциялық ДҚБЖ", "A popular relational DBMS"],
    ["CLOUD", "Облачные серверы и сервисы", "Бұлттық серверлер мен қызметтер", "Cloud servers and services"],
    ["LOGIC", "Логика: условия и решения в коде", "Логика: коддағы шарттар мен шешімдер", "Logic: conditions and decisions in code"],
    ["NODES", "Узлы дерева или графа", "Ағаш не граф түйіндері", "Nodes of a tree or graph"],
    ["PROPS", "Свойства, передаваемые компоненту React", "React компонентіне берілетін қасиеттер", "Properties passed to a React component"],
    ["STATE", "Состояние компонента или программы", "Компонент не бағдарлама күйі", "The state of a component or program"],
    ["HOOKS", "Хуки React: useState, useEffect", "React хуктары: useState, useEffect", "React hooks: useState, useEffect"],
    ["NUMPY", "Библиотека Python для массивов и математики", "Массивтер мен математикаға арналған Python кітапханасы", "A Python library for arrays and math"],
    ["ADMIN", "Администратор с полными правами", "Толық құқығы бар әкімші", "An administrator with full rights"],
  ].map(([w, ru, kk, en]) => ({ w, hint: { ru, kk, en } }));

  // Daily order: a fixed shuffle so the daily word isn't alphabetical
  const dailyOrder = (() => { const r = G.seeded(20261011), a = WORDS.slice(); for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; })();
  const KB = ["QWERTYUIOP", "ASDFGHJKL", "↵ZXCVBNM⌫"];
  const ROWS = 6, COLS = 5;
  const MARATHON_SECONDS = 180, HELP_COST = 10, MAX_HELPS = 2;
  const CLS = ["x", "y", "g"];

  /* ======================================================================
     2D board (fallback without WebGL or with 3D switched off)
     ====================================================================== */
  function viewDom() {
    const board = $("[data-board]");
    board.hidden = false;
    const tile = (r, c) => board.children[r].children[c];
    return {
      reset() { board.innerHTML = Array.from({ length: ROWS }, () => `<div class="kodl-row">${'<span class="kt"></span>'.repeat(COLS)}</div>`).join(""); },
      setActiveRow(r) { [...board.children].forEach((row, i) => row.classList.toggle("active", i === r)); },
      setLetter(r, c, ch) { const t = tile(r, c); t.textContent = ch; t.classList.remove("ghost"); t.classList.add("filled", "pop"); setTimeout(() => t.classList.remove("pop"), 120); },
      clearLetter(r, c, ghost) { const t = tile(r, c); t.textContent = ghost || ""; t.classList.remove("filled"); t.classList.toggle("ghost", !!ghost); },
      reveal(r, res, guess) {
        return new Promise(done => {
          res.forEach((v, i) => setTimeout(() => {
            const t = tile(r, i); t.classList.add("flip");
            setTimeout(() => { t.classList.add(CLS[v]); }, 180);
          }, i * 220));
          setTimeout(done, COLS * 220 + 260);
        });
      },
      shakeRow(r) { G.shake(board.children[r]); },
      win(r) { [...board.children[r].children].forEach((t, i) => setTimeout(() => { t.classList.remove("jump"); void t.offsetWidth; t.classList.add("jump"); }, i * 90)); },
      lose() { },
      restore(guesses, evals) { guesses.forEach((g, r) => [...g].forEach((ch, c) => { const t = tile(r, c); t.textContent = ch; t.classList.add("filled", CLS[evals[r]?.[c] ?? 0]); })); },
      dispose() { },
    };
  }

  /* ======================================================================
     3D board: rounded glass tiles that flip to show the result
     ====================================================================== */
  function view3D(E) {
    const host = $("[data-kodl-3d]");
    host.hidden = false;
    const st = E.stage(host, {});
    const { THREE } = E;
    const S = 1, GAP = .16, D = .36, STEP = S + GAP;
    st.fit(COLS * STEP + .6, ROWS * STEP + .4, 1.08);

    const board = new THREE.Group(); st.scene.add(board);
    const bodyGeo = E.roundedBox(S, S, D, .2, .06);
    const faceGeo = new THREE.PlaneGeometry(S * .92, S * .92);
    const mat = {
      empty: new THREE.MeshPhysicalMaterial({ color: 0x4C2A99, transparent: true, opacity: .82, roughness: .25, metalness: .1, clearcoat: 1, emissive: 0x6D28D9, emissiveIntensity: .12 }),
      filled: new THREE.MeshPhysicalMaterial({ color: 0xF5F3FF, roughness: .35, clearcoat: .8, emissive: 0x7C3AED, emissiveIntensity: .06 }),
      g: new THREE.MeshPhysicalMaterial({ color: 0x16A34A, roughness: .3, clearcoat: 1, emissive: 0x16A34A, emissiveIntensity: .25 }),
      y: new THREE.MeshPhysicalMaterial({ color: 0xF59E0B, roughness: .3, clearcoat: 1, emissive: 0xF59E0B, emissiveIntensity: .2 }),
      x: new THREE.MeshPhysicalMaterial({ color: 0x475569, roughness: .5, clearcoat: .4 }),
    };

    // Letter textures are shared: one per (letter, ink)
    const texCache = new Map();
    const tex = (ch, ink = "#2A1B4A", alpha = 1) => {
      const k = `${ch}|${ink}|${alpha}`;
      if (!texCache.has(k)) texCache.set(k, E.textTexture(ch, { fg: ink, alpha }));
      return texCache.get(k);
    };
    const blank = tex("");

    const tiles = [];
    for (let r = 0; r < ROWS; r++) {
      tiles.push([]);
      for (let c = 0; c < COLS; c++) {
        const g = new THREE.Group();
        g.position.set((c - (COLS - 1) / 2) * STEP, ((ROWS - 1) / 2 - r) * STEP, 0);
        const body = new THREE.Mesh(bodyGeo, mat.empty);
        const front = new THREE.Mesh(faceGeo, new THREE.MeshBasicMaterial({ map: blank, transparent: true, depthWrite: false }));
        front.position.z = D / 2 + .004;
        const back = new THREE.Mesh(faceGeo, new THREE.MeshBasicMaterial({ map: blank, transparent: true, depthWrite: false }));
        back.position.z = -D / 2 - .004; back.rotation.x = Math.PI;   // upright once the tile is flipped around X
        g.add(body, front, back);
        g.userData = { body, front, back, home: g.position.clone() };
        board.add(g); tiles[r].push(g);
      }
    }

    // Glowing bar behind the row being typed
    const barGeo = E.roundedBox(COLS * STEP + .24, S + .26, .06, .3, .02);
    const bar = new THREE.Mesh(barGeo, new THREE.MeshBasicMaterial({ color: 0xA78BFA, transparent: true, opacity: .22 }));
    bar.position.z = -D / 2 - .1; board.add(bar);
    st.onFrame((dt, t) => { bar.material.opacity = .16 + Math.sin(t * 3) * .07; board.rotation.y += ((st.calm ? 0 : Math.sin(t * .35) * .05) - board.rotation.y) * .05; });

    const setFace = (m, map) => { m.material.map = map; m.material.needsUpdate = true; };
    const pop = (g, k = 1.14) => st.tween(g.scale, { x: k, y: k, z: k }, { dur: .08 }).then(() => st.tween(g.scale, { x: 1, y: 1, z: 1 }, { dur: .22, ease: E.ease.outBack }));

    function resetTile(g) {
      g.rotation.set(0, 0, 0); g.scale.set(1, 1, 1); g.position.copy(g.userData.home);
      g.userData.body.material = mat.empty; setFace(g.userData.front, blank); setFace(g.userData.back, blank);
    }

    return {
      reset() {
        tiles.flat().forEach(resetTile);
        // Tiles fly in from depth, row by row
        tiles.forEach((row, r) => row.forEach((g, c) => {
          g.position.z = -6; g.scale.set(.3, .3, .3);
          st.tween(g.position, { z: 0 }, { dur: .55, delay: r * .05 + c * .03, ease: E.ease.outBack });
          st.tween(g.scale, { x: 1, y: 1, z: 1 }, { dur: .5, delay: r * .05 + c * .03, ease: E.ease.outBack });
        }));
      },
      setActiveRow(r) {
        const y = tiles[Math.min(r, ROWS - 1)][0].userData.home.y;
        bar.visible = r < ROWS;
        st.tween(bar.position, { y }, { dur: .35, ease: E.ease.outBack });
        st.tween(st.rig.position, { y: y * .18 }, { dur: .6 });
      },
      setLetter(r, c, ch) {
        const g = tiles[r][c];
        g.userData.body.material = mat.filled; setFace(g.userData.front, tex(ch));
        pop(g); st.tween(g.position, { z: .18 }, { dur: .08 }).then(() => st.tween(g.position, { z: 0 }, { dur: .25, ease: E.ease.outBack }));
      },
      clearLetter(r, c, ghost) {
        const g = tiles[r][c];
        g.userData.body.material = mat.empty;
        setFace(g.userData.front, ghost ? tex(ghost, "#22C55E", .55) : blank);
        st.tween(g.scale, { x: .9, y: .9, z: .9 }, { dur: .06 }).then(() => st.tween(g.scale, { x: 1, y: 1, z: 1 }, { dur: .18 }));
      },
      async reveal(r, res, guess) {
        await Promise.all(res.map((v, i) => {
          const g = tiles[r][i];
          let swapped = false;
          setFace(g.userData.back, tex(guess[i], "#ffffff"));
          return st.tween(g.rotation, { x: Math.PI }, {
            dur: .5, delay: i * .2, ease: E.ease.inOutCubic,
            onUpdate: p => {
              g.position.z = E.ease.arc(p) * .9;
              if (!swapped && p >= .5) { swapped = true; g.userData.body.material = mat[CLS[v]]; if (v === 2) G.sfx.click(); }
            },
          });
        }));
      },
      shakeRow(r) { tiles[r].forEach(g => st.shake(g, .16)); st.flash(0xEF4444, 350); },
      win(r) {
        tiles[r].forEach((g, i) => st.tween({ p: 0 }, { p: 1 }, { dur: .55, delay: i * .08, ease: E.ease.linear, onUpdate: p => { g.position.y = g.userData.home.y + E.ease.arc(p) * .8; g.rotation.y = p * Math.PI * 2; } }));
        st.flash(0x22C55E, 900);
        const y = tiles[r][0].userData.home.y;
        st.burst(new THREE.Vector3(0, y - .4, 1.2), { count: 170, power: 4.6 });
        setTimeout(() => st.burst(new THREE.Vector3(-2.5, y + 1, .5), { count: 70, power: 3.8 }), 250);
        setTimeout(() => st.burst(new THREE.Vector3(2.5, y + 1, .5), { count: 70, power: 3.8 }), 400);
      },
      lose() {
        st.flash(0xEF4444, 800);
        tiles.flat().forEach((g, i) => st.tween(g.rotation, { z: (Math.random() - .5) * .3 }, { dur: .4, delay: i * .01 }).then(() => st.tween(g.rotation, { z: 0 }, { dur: .5, ease: E.ease.outElastic })));
      },
      restore(guesses, evals) {
        guesses.forEach((w, r) => [...w].forEach((ch, c) => {
          const g = tiles[r][c], v = evals[r]?.[c] ?? 0;
          g.rotation.x = Math.PI; g.userData.body.material = mat[CLS[v]]; setFace(g.userData.back, tex(ch, "#ffffff"));
        }));
        bar.visible = false;
      },
      dispose() { st.dispose(); host.hidden = true; },
    };
  }

  /* ======================================================================
     Game
     ====================================================================== */
  let view = null, viewKind = null;
  let target, mode, row, col, grid, done, busy, evals, used, ghosts, removed;
  // marathon
  let clock = null, solvedCount = 0, combo = 0, bestCombo = 0, score = 0, recap = [];
  const seen = new Set();

  const msg = (t, cls = "") => { const m = $("[data-kodl-msg]"); m.textContent = t; m.className = "kodl-msg " + cls; };
  const sr = (t) => { const s = $("[data-kodl-sr]"); if (s) s.textContent = t; };

  async function ensureView() {
    const E = await G.ready3D();
    const kind = E ? "3d" : "dom";
    if (view && viewKind === kind) return;
    view?.dispose();
    $("[data-board]").hidden = true; $("[data-kodl-3d]").hidden = true;
    try { view = kind === "3d" ? view3D(E) : viewDom(); viewKind = kind; }
    catch (e) { console.warn("3D failed, using 2D", e); view = viewDom(); viewKind = "dom"; }
    $(".kodl").classList.toggle("is-3d", viewKind === "3d");
  }

  function buildKeyboard() {
    $("[data-kb]").innerHTML = KB.map(r => `<div class="kodl-kbrow">${[...r].map(k => `<button type="button" class="kk ${k === "↵" || k === "⌫" ? "wide" : ""}" data-k="${k}" aria-label="${k === "↵" ? "Enter" : k === "⌫" ? "Backspace" : k}">${k === "↵" ? "Enter" : k}</button>`).join("")}</div>`).join("");
  }

  async function start() {
    mode = G.option("mode") || "daily";
    await ensureView();
    clock?.stop(); clock = null;
    G.hud.hideAll();
    solvedCount = 0; combo = 0; bestCombo = 0; score = 0; recap = [];
    const st = G.state().kodl || {};
    if (mode === "daily" && st.date === G.todayKey()) { restoreDaily(st); return; }
    if (mode === "marathon") {
      G.hud.score(0);
      clock = G.timer(MARATHON_SECONDS, (left, total) => G.hud.timer(left, total), () => endMarathon()).start();
    }
    newWord();
    G.owl.say(mode === "daily" ? K.daily + "! 🔤" : mode === "marathon" ? K.marathonGo : "🔤", 2000);
  }

  function newWord() {
    if (mode === "daily") target = dailyOrder[G.dayNumber() % dailyOrder.length];
    else {
      // No repeats within a session until every word has come up
      const fresh = WORDS.filter(x => !seen.has(x.w));
      if (!fresh.length) seen.clear();
      const pool = fresh.length ? fresh : WORDS;
      target = pool[G.rnd(pool.length)]; seen.add(target.w);
    }
    row = 0; col = 0; done = false; busy = false;
    grid = Array.from({ length: ROWS }, () => []); evals = []; used = new Set(); ghosts = {}; removed = new Set();
    view.reset(); view.setActiveRow(0);
    buildKeyboard();
    $("[data-kodl-mode]").textContent = mode === "daily" ? `${K.daily} #${G.dayNumber() + 1}` : mode === "marathon" ? `${K.marathon} · ${K.word} ${solvedCount + 1}` : K.practice;
    $("[data-kodl-hinttext]").hidden = true; $("[data-kodl-share]").hidden = true;
    renderHelps();
    msg("");
  }

  // The daily word was already played today: show the finished board
  function restoreDaily(st) {
    target = WORDS.find(x => x.w === st.word) || dailyOrder[G.dayNumber() % dailyOrder.length];
    done = true; evals = st.evals || []; used = new Set(["letter", "remove", "meaning"]);
    buildKeyboard();
    view.reset();
    setTimeout(() => view.restore(st.guesses || [], evals), 700);
    (st.guesses || []).forEach((g, r) => [...g].forEach((ch, c) => paintKey(ch, evals[r]?.[c] ?? 0)));
    $("[data-kodl-mode]").textContent = `${K.daily} #${G.dayNumber() + 1}`;
    showMeaning(); $("[data-kodl-share]").hidden = false; renderHelps();
    msg(K.already, "info");
  }

  function evaluate(guess) {
    const res = Array(COLS).fill(0), left = {};
    [...target.w].forEach((ch, i) => { if (guess[i] === ch) res[i] = 2; else left[ch] = (left[ch] || 0) + 1; });
    [...guess].forEach((ch, i) => { if (res[i] !== 2 && left[ch]) { res[i] = 1; left[ch]--; } });
    return res;
  }

  function type(k) {
    if (done || busy) return;
    if (k === "⌫" || k === "BACKSPACE") { if (col > 0) { col--; grid[row].pop(); view.clearLetter(row, col, ghosts[col]); } return; }
    if (k === "↵" || k === "ENTER") { submit(); return; }
    if (!/^[A-Z]$/.test(k) || col >= COLS) return;
    grid[row].push(k); view.setLetter(row, col, k); col++;
    G.sfx.click();
  }

  async function submit() {
    if (col < COLS) { msg(K.notWord, "bad"); view.shakeRow(row); G.sfx.bad(); return; }
    busy = true;
    const guess = grid[row].join(""), res = evaluate(guess), r = row;
    evals.push(res);
    await view.reveal(r, res, guess);
    res.forEach((v, i) => paintKey(guess[i], v));
    sr(guess.split("").map((ch, i) => `${ch}: ${[K.srAbsent, K.srPresent, K.srCorrect][res[i]]}`).join(", "));
    const win = res.every(v => v === 2);
    row++; col = 0;
    if (win) { done = true; view.win(r); await wordEnd(true); }
    else if (row >= ROWS) { done = true; view.lose(); await wordEnd(false); }
    else {
      const greens = res.filter(v => v === 2).length;
      if (greens >= 3) G.owl.good(K.close); else if (res.some(v => v)) G.sfx.ok(); else G.owl.think();
      view.setActiveRow(row);
      Object.entries(ghosts).forEach(([c, ch]) => view.clearLetter(row, +c, ch));
    }
    busy = false;
  }

  function paintKey(ch, v) {
    const b = document.querySelector(`[data-k="${ch}"]`); if (!b) return;
    const cur = b.classList.contains("g") ? 2 : b.classList.contains("y") ? 1 : b.classList.contains("x") ? 0 : -1;
    if (v > cur) { b.classList.remove("x", "y", "g", "removed"); b.classList.add(CLS[v]); }
  }

  function showMeaning() {
    const h = $("[data-kodl-hinttext]");
    h.innerHTML = `<span class="kodl-term">${G.esc(target.w)}</span><span>${G.esc(G.tr(target.hint))}</span>`; h.hidden = false;
  }

  /* ---------- Helps (once per word) ---------- */
  function renderHelps() {
    const spent = used.size >= MAX_HELPS;   // only MAX_HELPS of the three powers per word
    document.querySelectorAll("[data-help]").forEach(b => {
      b.disabled = done || used.has(b.dataset.help) || spent;
      b.title = spent && !used.has(b.dataset.help) ? K.helpsSpent : "";
      const cost = b.querySelector("[data-cost]"); if (cost) cost.hidden = mode !== "marathon";
    });
  }
  function useHelp(kind) {
    if (done || busy || used.has(kind)) return;
    if (used.size >= MAX_HELPS) { window.eduToast?.(K.helpsSpent, "lightbulb-off"); return; }
    if (kind === "letter") {
      const known = new Set(evals.flatMap(r => r.map((v, i) => v === 2 ? i : -1)).filter(i => i >= 0).concat(Object.keys(ghosts).map(Number)));
      const free = [...Array(COLS).keys()].filter(i => !known.has(i));
      if (!free.length) return;
      const i = free[G.rnd(free.length)], ch = target.w[i];
      ghosts[i] = ch; paintKey(ch, 2);
      if (col <= i) view.clearLetter(row, i, ch);
      msg(K.letterHint.replace("{ch}", ch).replace("{n}", i + 1), "info");
    } else if (kind === "remove") {
      const pool = [..."ABCDEFGHIJKLMNOPQRSTUVWXYZ"].filter(ch => !target.w.includes(ch) && !removed.has(ch) && !document.querySelector(`[data-k="${ch}"].x`));
      G.shuffle(pool).slice(0, 3).forEach(ch => { removed.add(ch); const b = document.querySelector(`[data-k="${ch}"]`); b?.classList.add("x", "removed"); });
      msg(K.removed, "info");
    } else {
      showMeaning();
    }
    used.add(kind); renderHelps(); G.owl.think();
    if (mode === "marathon" && clock) { clock.add(-HELP_COST); G.floatText($(`[data-help="${kind}"]`), `−${HELP_COST}s`, "neg"); }
  }

  /* ---------- End of a word / of the round ---------- */
  async function wordEnd(win) {
    const tries = row;
    showMeaning();
    recap.push({ w: target.w, win, tries, last: grid[Math.max(0, tries - 1)]?.join("") || "" });
    if (mode === "marathon") {
      if (win) {
        combo++; bestCombo = Math.max(bestCombo, combo); solvedCount++;
        const pts = (ROWS + 1 - tries) * 100 * Math.min(combo, 5);
        score += pts; G.hud.score(score); G.hud.combo(combo);
        const bonus = 10 + (ROWS - tries) * 5;
        clock?.add(bonus);
        msg(`${K.solved.replace("{n}", tries)} +${pts} · +${bonus}s`, "ok");
        G.owl.good(combo >= 3 ? K.comboSay.replace("{n}", combo) : undefined);
      } else {
        combo = 0; G.hud.combo(0);
        msg(K.failed.replace("{w}", target.w), "bad"); G.owl.bad();
      }
      await new Promise(r => setTimeout(r, 1700));
      if (clock && clock.left > 0) newWord();
      return;
    }

    msg(win ? K.solved.replace("{n}", tries) : K.failed.replace("{w}", target.w), win ? "ok" : "bad");
    $("[data-kodl-share]").hidden = false; renderHelps();
    let streak = 0;
    if (mode === "daily") {
      const s = G.patch(st => {
        const prev = st.kodl || {};
        const y = new Date(Date.now() - 86400000), yKey = `${y.getFullYear()}-${String(y.getMonth() + 1).padStart(2, "0")}-${String(y.getDate()).padStart(2, "0")}`;
        const streakNow = win ? (prev.lastSolved === yKey ? (prev.streak || 0) + 1 : 1) : 0;
        st.kodl = { date: G.todayKey(), word: target.w, solved: win, guesses: grid.slice(0, tries).map(g => g.join("")), evals, streak: streakNow, lastSolved: win ? G.todayKey() : prev.lastSolved, everSolved: prev.everSolved || win };
      });
      streak = s.kodl.streak;
    }
    const base = win ? 10 + (ROWS + 1 - tries) * 5 : 0;
    setTimeout(() => G.finish("kodl", {
      win, over: !win, base, perfect: win && used.size === 0 && tries <= 3, score: win ? (ROWS + 1 - tries) * 100 : 0,
      stars: win ? (tries <= 2 ? 3 : tries <= 4 ? 2 : 1) : 0,
      title: win ? K.solved.replace("{n}", tries) : K.failed.replace("{w}", target.w),
      text: `${target.w} — ${G.tr(target.hint)}`,
      stats: [{ label: K.attempts, value: win ? `${tries}/${ROWS}` : "—" }, { label: K.helps, value: used.size }].concat(mode === "daily" ? [{ label: K.streak, value: "🔥 " + streak }] : []),
      steps: recapSteps(),
    }), 1400);
  }

  function endMarathon() {
    clock?.stop(); clock = null;
    done = true; renderHelps();
    if (!recap.length || recap.at(-1).w !== target.w) recap.push({ w: target.w, win: false, tries: 0 });
    const base = Math.min(80, solvedCount * 12 + bestCombo * 4);
    G.finish("kodl", {
      win: solvedCount > 0, base, perfect: false, score,
      stars: solvedCount >= 6 ? 3 : solvedCount >= 3 ? 2 : solvedCount >= 1 ? 1 : 0,
      title: K.marathonEnd.replace("{n}", solvedCount),
      text: K.marathonText,
      stats: [{ label: K.words, value: solvedCount }, { label: K.bestCombo, value: "×" + bestCombo }, { label: K.points, value: score }],
      steps: recapSteps(),
    });
  }

  /** One review step per word: its meaning, the last guess and the answer. */
  function recapSteps() {
    return recap.map(x => ({ q: G.tr(WORDS.find(w => w.w === x.w)?.hint), answer: x.last, right: x.w, ok: x.win, explain: x.win ? `${x.tries}/${ROWS}` : "" }));
  }

  function share() {
    const lines = evals.map(r => r.map(v => ["⬛", "🟨", "🟩"][v]).join("")).join("\n");
    const head = `${K.title} ${mode === "daily" ? "#" + (G.dayNumber() + 1) : ""} ${evals.at(-1)?.every(v => v === 2) ? evals.length : "X"}/6 · EDU AI`;
    navigator.clipboard?.writeText(head + "\n" + lines).then(() => window.eduToast?.(K.copied, "share-2"), () => window.eduToast?.(head));
  }

  document.addEventListener("click", e => {
    const k = e.target.closest("[data-k]"); if (k) type(k.dataset.k);
    const h = e.target.closest("[data-help]"); if (h) useHelp(h.dataset.help);
    if (e.target.closest("[data-kodl-share]")) share();
  });
  document.addEventListener("keydown", e => {
    if (document.querySelector("[data-game-stage]").hidden || e.ctrlKey || e.metaKey || e.altKey) return;
    if (document.querySelector("#gameResult.open")) return;
    const k = e.key.toUpperCase();
    if (k === "ENTER" || k === "BACKSPACE" || /^[A-Z]$/.test(k)) { e.preventDefault(); type(k); }
  });

  G.intro(start);
})();
