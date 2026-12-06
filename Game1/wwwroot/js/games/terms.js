/* Term bank shared by the simple games (true/false, pairs, odd one out, unscramble).
   Each term: one word (letters only, so it can be unscrambled), a topic and a short definition in three languages.
   Topics: code — programming, data — databases and SQL, web — the web, cs — algorithms and computer science. */
(function () {
  "use strict";
  const t = (w, topic, ru, kk, en) => ({ w, topic, d: { ru, kk, en } });

  const TERMS = [
    // ---- code
    t("VARIABLE", "code", "Именованная ячейка памяти, в которой хранится значение", "Мән сақталатын атауы бар жад ұяшығы", "A named place in memory that holds a value"),
    t("FUNCTION", "code", "Именованный блок кода, который можно вызвать много раз", "Бірнеше рет шақыруға болатын атауы бар код блогы", "A named block of code you can call many times"),
    t("LOOP", "code", "Конструкция, которая повторяет код несколько раз", "Кодты бірнеше рет қайталайтын құрылым", "A construct that repeats code several times"),
    t("ARRAY", "code", "Упорядоченный набор элементов с индексами", "Индекстері бар реттелген элементтер жиыны", "An ordered collection of items with indexes"),
    t("CLASS", "code", "Шаблон, по которому создаются объекты", "Объектілер жасалатын үлгі", "A blueprint objects are created from"),
    t("OBJECT", "code", "Экземпляр класса со своими данными и методами", "Өз деректері мен әдістері бар класс данасы", "An instance of a class with its own data and methods"),
    t("STRING", "code", "Тип данных для текста — последовательность символов", "Мәтінге арналған деректер түрі — таңбалар тізбегі", "A data type for text — a sequence of characters"),
    t("BOOLEAN", "code", "Тип, у которого всего два значения: истина и ложь", "Тек екі мәні бар түр: ақиқат және жалған", "A type with only two values: true and false"),
    t("CONSTANT", "code", "Значение, которое нельзя изменить после объявления", "Жарияланғаннан кейін өзгертуге болмайтын мән", "A value that can't change after it is declared"),
    t("COMPILER", "code", "Программа, которая переводит исходный код в машинный", "Бастапқы кодты машиналық кодқа аударатын бағдарлама", "A program that turns source code into machine code"),
    t("BUG", "code", "Ошибка в программе, из-за которой она работает неправильно", "Бағдарламаның дұрыс жұмыс істемеуіне себеп болатын қате", "A mistake in a program that makes it behave wrongly"),
    t("DEBUGGER", "code", "Инструмент для пошагового выполнения и поиска ошибок", "Кодты қадамдап орындап, қате іздейтін құрал", "A tool to run code step by step and find bugs"),
    t("METHOD", "code", "Функция, которая принадлежит классу или объекту", "Класқа немесе объектіге тиесілі функция", "A function that belongs to a class or object"),
    t("COMMIT", "code", "Сохранённый снимок изменений в Git", "Git-тегі өзгерістердің сақталған суреті", "A saved snapshot of changes in Git"),

    // ---- data
    t("TABLE", "data", "Набор строк и столбцов в реляционной базе данных", "Реляциялық деректер қорындағы жолдар мен бағандар жиыны", "A set of rows and columns in a relational database"),
    t("SELECT", "data", "SQL-команда, которая читает данные из таблицы", "Кестеден деректерді оқитын SQL командасы", "The SQL command that reads data from a table"),
    t("JOIN", "data", "Соединение строк двух таблиц по общему полю", "Екі кестенің жолдарын ортақ өріс бойынша біріктіру", "Combines rows of two tables on a shared column"),
    t("WHERE", "data", "Часть запроса, которая фильтрует строки по условию", "Жолдарды шарт бойынша сүзетін сұрау бөлігі", "The part of a query that filters rows by a condition"),
    t("INDEX", "data", "Структура, которая ускоряет поиск строк в таблице", "Кестеден жол іздеуді жылдамдататын құрылым", "A structure that speeds up finding rows in a table"),
    t("QUERY", "data", "Запрос к базе данных", "Деректер қорына жіберілетін сұрау", "A request sent to a database"),
    t("KEY", "data", "Поле, которое однозначно определяет строку", "Жолды бірмәнді анықтайтын өріс", "A column that uniquely identifies a row"),
    t("SCHEMA", "data", "Описание структуры базы: таблицы, поля и связи", "Деректер қорының құрылымы: кестелер, өрістер және байланыстар", "The structure of a database: tables, columns and relations"),
    t("INSERT", "data", "SQL-команда, которая добавляет новые строки", "Жаңа жолдар қосатын SQL командасы", "The SQL command that adds new rows"),
    t("DELETE", "data", "SQL-команда, которая удаляет строки", "Жолдарды жоятын SQL командасы", "The SQL command that removes rows"),
    t("TRANSACTION", "data", "Группа операций, которая выполняется целиком или не выполняется совсем", "Толық орындалатын немесе мүлде орындалмайтын әрекеттер тобы", "A group of operations that runs completely or not at all"),
    t("NULL", "data", "Отметка, что значение отсутствует или неизвестно", "Мәннің жоқ немесе белгісіз екенін білдіретін белгі", "A marker that a value is missing or unknown"),

    // ---- web
    t("BROWSER", "web", "Программа, которая открывает и показывает веб-страницы", "Веб-беттерді ашып көрсететін бағдарлама", "A program that opens and shows web pages"),
    t("SERVER", "web", "Компьютер или программа, которая отвечает на запросы клиентов", "Клиенттердің сұрауларына жауап беретін компьютер не бағдарлама", "A computer or program that answers clients' requests"),
    t("COOKIE", "web", "Небольшие данные, которые сайт хранит в браузере", "Сайттың браузерде сақтайтын шағын деректері", "Small data a website keeps in the browser"),
    t("DOMAIN", "web", "Имя сайта в интернете, например example.com", "Сайттың интернеттегі аты, мысалы example.com", "A website's name on the internet, like example.com"),
    t("HTML", "web", "Язык разметки, который задаёт структуру веб-страницы", "Веб-беттің құрылымын беретін белгілеу тілі", "The markup language that structures a web page"),
    t("CSS", "web", "Язык стилей: цвета, шрифты и расположение на странице", "Стиль тілі: беттегі түстер, қаріптер және орналасу", "The style language: colors, fonts and layout"),
    t("API", "web", "Набор правил, по которым программы обмениваются данными", "Бағдарламалардың деректер алмасу ережелерінің жиыны", "A set of rules programs use to exchange data"),
    t("JSON", "web", "Текстовый формат данных из пар «ключ: значение»", "«Кілт: мән» жұптарынан тұратын мәтіндік деректер пішімі", "A text data format of key: value pairs"),
    t("URL", "web", "Адрес ресурса в интернете", "Интернеттегі ресурстың мекенжайы", "The address of a resource on the internet"),
    t("FORM", "web", "Элемент страницы, через который пользователь вводит данные", "Пайдаланушы деректер енгізетін бет элементі", "A page element where the user enters data"),
    t("HTTPS", "web", "Защищённая версия протокола HTTP с шифрованием", "Шифрлауы бар HTTP хаттамасының қорғалған нұсқасы", "The secure, encrypted version of HTTP"),
    t("FRONTEND", "web", "Часть сайта, которую пользователь видит в браузере", "Пайдаланушы браузерде көретін сайт бөлігі", "The part of a site the user sees in the browser"),

    // ---- cs
    t("ALGORITHM", "cs", "Точная последовательность шагов для решения задачи", "Есепті шешуге арналған қадамдардың нақты реті", "An exact sequence of steps that solves a problem"),
    t("RECURSION", "cs", "Когда функция вызывает саму себя", "Функцияның өзін-өзі шақыруы", "When a function calls itself"),
    t("STACK", "cs", "Структура «последним пришёл — первым ушёл»", "«Соңғы келген — бірінші кетеді» құрылымы", "A last in, first out structure"),
    t("QUEUE", "cs", "Структура «первым пришёл — первым ушёл»", "«Бірінші келген — бірінші кетеді» құрылымы", "A first in, first out structure"),
    t("TREE", "cs", "Структура из узлов, где у каждого узла есть дети", "Әр түйіннің балалары бар түйіндерден тұратын құрылым", "A structure of nodes where each node has children"),
    t("GRAPH", "cs", "Набор вершин, соединённых рёбрами", "Қырлармен қосылған төбелер жиыны", "A set of vertices connected by edges"),
    t("SORTING", "cs", "Расстановка элементов по порядку", "Элементтерді ретімен орналастыру", "Putting items in order"),
    t("BINARY", "cs", "Система счисления из двух цифр: 0 и 1", "Екі цифрдан тұратын санау жүйесі: 0 және 1", "A number system with two digits: 0 and 1"),
    t("BIT", "cs", "Самая маленькая единица информации: 0 или 1", "Ақпараттың ең кіші бірлігі: 0 немесе 1", "The smallest unit of information: 0 or 1"),
    t("HASH", "cs", "Короткое значение фиксированной длины, вычисленное из данных", "Деректерден есептелген тұрақты ұзындықтағы қысқа мән", "A short fixed-length value computed from data"),
    t("CACHE", "cs", "Быстрая память для данных, которые нужны часто", "Жиі керек деректерге арналған жылдам жад", "Fast storage for data that is needed often"),
    t("POINTER", "cs", "Переменная, которая хранит адрес в памяти", "Жадтағы мекенжайды сақтайтын айнымалы", "A variable that holds a memory address"),
  ];

  const TOPICS = {
    code: { ru: "Программирование", kk: "Бағдарламалау", en: "Programming" },
    data: { ru: "Базы данных и SQL", kk: "Деректер қоры және SQL", en: "Databases & SQL" },
    web: { ru: "Веб", kk: "Веб", en: "The web" },
    cs: { ru: "Алгоритмы и CS", kk: "Алгоритмдер және CS", en: "Algorithms & CS" },
  };

  /** Terms of one topic ("all" or empty = every topic). */
  const of = (topic) => !topic || topic === "all" ? TERMS.slice() : TERMS.filter(x => x.topic === topic);

  window.EduTerms = { TERMS, TOPICS, of };
})();
