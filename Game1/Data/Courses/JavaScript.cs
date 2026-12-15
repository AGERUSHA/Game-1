using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class JavaScript
{
    public static CourseDef Course => new(
        "Modern JavaScript", "ES2024 · TypeScript", "Программирование", "Тимур Касымов", "fuchsia", "braces", "Средний", 40,
        "Современный синтаксис, методы массивов, асинхронность, работа с DOM и событиями, модули и основы TypeScript — на практических примерах.",
        ["Писать современный JavaScript (ES2024)", "Работать с массивами через map, filter, reduce", "Писать асинхронный код с async/await и fetch", "Управлять страницей через DOM и события", "Типизировать код на TypeScript"],
        [
            new("Модуль 1. Современный синтаксис",
                Video("let, const и стрелочные функции", "ZV8fNtV1mOM", "9:33", """
                    В современном JavaScript переменные объявляют через `const` и `let`. Старый `var` лучше не использовать.

                    ## const и let
                    ```js
                    const pi = 3.14;      // нельзя переприсвоить
                    let count = 0;        // можно менять
                    count = count + 1;
                    ```
                    > Правило: пишите `const` по умолчанию. Меняйте на `let`, только если значение действительно будет меняться.

                    `const` запрещает переприсваивание, но не изменение содержимого: `const user = {}; user.name = 'Айдана'` работает.

                    ## Почему не var
                    `var` «видна» во всей функции, даже вне блока `{}`, и это приводит к странным ошибкам. `let` и `const` живут только внутри своего блока.

                    ## Стрелочные функции
                    ```js
                    // обычная функция
                    function square(x) { return x * x; }

                    // стрелочная
                    const square = x => x * x;
                    const sum = (a, b) => a + b;
                    const greet = () => console.log('Привет!');
                    ```
                    Если тело — одно выражение, `return` и фигурные скобки не нужны.

                    У стрелочной функции нет своего `this`: она берёт его снаружи. Поэтому её удобно передавать в обработчики и методы массивов.
                    """),
                Video("Деструктуризация и spread", "SGeQ-U0G7dE", "24:08", """
                    Деструктуризация позволяет «распаковать» объект или массив в переменные одной строкой.

                    ## Объекты
                    ```js
                    const user = { name: 'Тимур', age: 20, city: 'Алматы' };
                    const { name, age } = user;
                    const { city: town = 'Астана' } = user;   // переименование и значение по умолчанию
                    ```

                    ## Массивы
                    ```js
                    const [first, second] = [10, 20, 30];
                    [a, b] = [b, a];                          // обмен значений
                    ```

                    ## В параметрах функции
                    ```js
                    function showUser({ name, age }) {
                        console.log(`${name}, ${age} лет`);
                    }
                    ```

                    ## Spread `...` — развернуть
                    ```js
                    const copy = { ...user, age: 21 };        // копия с изменённым полем
                    const all = [...arr1, ...arr2];           // склеить массивы
                    Math.max(...[3, 7, 2]);                   // 7
                    ```

                    ## Rest `...` — собрать остаток
                    ```js
                    const { name, ...rest } = user;           // rest = { age, city }
                    const sumAll = (...nums) => nums.reduce((a, b) => a + b, 0);
                    ```
                    > Одни и те же три точки: справа от `=` или в вызове они **разворачивают** (spread), слева или в параметрах — **собирают** (rest).
                    """),
                Video("Методы массивов: map, filter, reduce", "nEabP9CYCAQ", "24:05", """
                    Методы массивов заменяют большинство циклов `for` и делают код короче и понятнее.

                    ```js
                    const students = [
                        { name: 'Айдана', score: 92 },
                        { name: 'Тимур',  score: 67 },
                        { name: 'Ерлан',  score: 81 },
                    ];
                    ```

                    ## map — преобразовать каждый элемент
                    ```js
                    const names = students.map(s => s.name);   // ['Айдана', 'Тимур', 'Ерлан']
                    ```

                    ## filter — оставить подходящие
                    ```js
                    const good = students.filter(s => s.score >= 80);
                    ```

                    ## reduce — свернуть в одно значение
                    ```js
                    const total = students.reduce((sum, s) => sum + s.score, 0);
                    const avg = total / students.length;       // 80
                    ```

                    ## Ещё полезные
                    - `find(s => s.score > 90)` — первый подходящий элемент.
                    - `some(...)` / `every(...)` — есть ли хоть один / все ли подходят.
                    - `includes(x)` — есть ли значение в массиве.
                    - `toSorted((a, b) => b.score - a.score)` — отсортированная копия (ES2023).

                    > `map` и `filter` не меняют исходный массив, а возвращают новый. Это делает код предсказуемым.
                    """),
                Test("Тест: синтаксис ES2024")),

            new("Модуль 2. Асинхронность",
                Video("Event Loop", "377qAu37OTE", "5:51", """
                    JavaScript выполняет код в одном потоке: одну задачу за раз. Как же он не «замирает», пока ждёт ответ сервера? Помогает Event Loop — цикл событий.

                    ## Как это работает
                    1. Код выполняется построчно в **стеке вызовов**.
                    2. Долгие операции (таймер, запрос к серверу) отдаются браузеру.
                    3. Когда операция готова, её колбэк встаёт в **очередь**.
                    4. Event Loop берёт задачу из очереди, как только стек освободится.

                    ```js
                    console.log('1');
                    setTimeout(() => console.log('2'), 0);
                    Promise.resolve().then(() => console.log('3'));
                    console.log('4');
                    // Выведет: 1, 4, 3, 2
                    ```

                    ## Почему такой порядок
                    - `1` и `4` — обычный код, выполняется сразу.
                    - `3` — промис, это **микрозадача**: они выполняются раньше остальных.
                    - `2` — таймер, это **макрозадача**: ждёт своей очереди даже при задержке 0.

                    > Тяжёлый цикл на миллион итераций «вешает» страницу: пока стек занят, Event Loop не может обработать ни клик, ни отрисовку.
                    """),
                Video("Promise и async/await", "SHiUyM_fFME", "14:12", """
                    Promise (промис) — обещание вернуть результат позже. У него три состояния: ожидание, выполнен, отклонён.

                    ## Promise с then
                    ```js
                    fetch('/api/courses')
                        .then(response => response.json())
                        .then(courses => console.log(courses))
                        .catch(error => console.error('Ошибка:', error));
                    ```

                    ## То же на async/await
                    ```js
                    async function loadCourses() {
                        try {
                            const response = await fetch('/api/courses');
                            const courses = await response.json();
                            console.log(courses);
                        } catch (error) {
                            console.error('Ошибка:', error);
                        }
                    }
                    ```
                    `await` «ставит функцию на паузу», пока промис не выполнится, но не блокирует страницу. Код читается сверху вниз, как обычный.

                    ## Несколько запросов параллельно
                    ```js
                    const [users, courses] = await Promise.all([
                        fetch('/api/users').then(r => r.json()),
                        fetch('/api/courses').then(r => r.json()),
                    ]);
                    ```
                    > `await` работает только внутри `async`-функции (и на верхнем уровне модулей). Ошибки ловите через `try/catch`.
                    """),
                Video("Fetch API: данные с сервера", "dyTmhq9nc6o", "9:21", """
                    `fetch` — встроенная функция браузера для HTTP-запросов. С её помощью страница получает и отправляет данные без перезагрузки.

                    ## GET — получить
                    ```js
                    const res = await fetch('https://jsonplaceholder.typicode.com/users');
                    if (!res.ok) throw new Error(`Ошибка ${res.status}`);
                    const users = await res.json();
                    ```

                    ## POST — отправить
                    ```js
                    const res = await fetch('/api/posts', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ title: 'Привет', body: 'Текст' }),
                    });
                    const created = await res.json();
                    ```

                    > Важная ловушка: `fetch` не выбрасывает ошибку при ответах 404 или 500. Он «успешно» получил ответ, просто с плохим статусом. Всегда проверяйте `res.ok`.

                    ## Показываем состояние загрузки
                    ```js
                    list.textContent = 'Загрузка…';
                    try {
                        const users = await loadUsers();
                        list.innerHTML = users.map(u => `<li>${u.name}</li>`).join('');
                    } catch {
                        list.textContent = 'Не удалось загрузить. Попробуйте ещё раз.';
                    }
                    ```
                    """),
                Test("Тест: асинхронность"),
                Assignment("Практика: загрузка данных из API", "1 ч", """
                    Сделайте страницу «Каталог пользователей», которая загружает данные из открытого API `https://jsonplaceholder.typicode.com/users`.

                    ## Требования
                    1. При открытии показывается «Загрузка…», затем список карточек: имя, email, город.
                    2. Поле поиска фильтрует список по имени без новых запросов (`filter`).
                    3. При ошибке сети выводится понятное сообщение и кнопка «Повторить».
                    4. Код на `async/await`, ответ проверяется через `res.ok`.

                    ## Как сдать
                    Архив `.zip` с файлами `index.html`, `style.css`, `app.js` или ссылка на GitHub Pages в комментарии.

                    > Критерии: загрузка и отображение (40), поиск (25), обработка ошибок (20), аккуратный код (15).
                    """)),

            new("Модуль 3. DOM и события",
                Video("DOM: поиск и изменение элементов", "01RGJQn-lAY", "15:55", """
                    DOM (Document Object Model) — это страница в виде дерева объектов. Через него JavaScript читает и меняет всё, что видит пользователь.

                    ## Найти элементы
                    ```js
                    const title = document.querySelector('h1');          // первый подходящий
                    const buttons = document.querySelectorAll('.btn');   // все подходящие
                    const form = document.getElementById('login');
                    ```
                    В `querySelector` пишут обычные CSS-селекторы: `'#id'`, `'.class'`, `'ul > li'`.

                    ## Изменить
                    ```js
                    title.textContent = 'Новый заголовок';
                    title.classList.add('active');
                    title.classList.toggle('hidden');
                    input.value = '';
                    img.setAttribute('alt', 'Фото');
                    ```

                    ## Создать и добавить
                    ```js
                    const li = document.createElement('li');
                    li.textContent = 'Новый пункт';
                    list.append(li);
                    li.remove();
                    ```
                    > `textContent` безопасен: он вставляет текст как есть. `innerHTML` разбирает HTML, поэтому никогда не вставляйте через него данные от пользователя: так появляются XSS-уязвимости.
                    """),
                Video("События и делегирование", "BY4lw9uykFk", "20:38", """
                    Событие — сигнал, что что-то произошло: клик, ввод текста, отправка формы, загрузка страницы.

                    ## Обработчик
                    ```js
                    button.addEventListener('click', event => {
                        console.log('Нажали!', event.target);
                    });
                    ```

                    ## Частые события
                    - `click` — клик, `input` — каждый ввод символа, `change` — значение изменено.
                    - `submit` — отправка формы, `keydown` — нажатие клавиши.
                    - `DOMContentLoaded` — страница построена.

                    ## Отменить действие по умолчанию
                    ```js
                    form.addEventListener('submit', e => {
                        e.preventDefault();          // не перезагружать страницу
                        sendForm(new FormData(form));
                    });
                    ```

                    ## Делегирование
                    Вместо обработчика на каждой из ста кнопок вешаем один на общий контейнер. Событие «всплывает» от кнопки вверх по дереву.
                    ```js
                    list.addEventListener('click', e => {
                        const btn = e.target.closest('[data-delete]');
                        if (!btn) return;
                        btn.closest('li').remove();
                    });
                    ```
                    > Делегирование работает и для элементов, добавленных позже. Новые пункты списка не нужно «подписывать» заново.
                    """),
                Video("Модули: import и export", "vA5iT8rN5HU", "31:42", """
                    Модули позволяют разбить код на файлы. Каждый файл — отдельный модуль со своими переменными, которые не мешают другим.

                    ## Экспорт
                    ```js
                    // math.js
                    export const PI = 3.14;
                    export function sum(a, b) { return a + b; }
                    export default function multiply(a, b) { return a * b; }
                    ```

                    ## Импорт
                    ```js
                    // app.js
                    import multiply, { sum, PI } from './math.js';
                    import * as math from './math.js';
                    ```
                    - **Именованный экспорт** (`export const`) — импортируют в фигурных скобках с тем же именем.
                    - **Экспорт по умолчанию** (`export default`) — один на файл, при импорте имя можно выбрать любое.

                    ## Подключение в браузере
                    ```html
                    <script type="module" src="app.js"></script>
                    ```
                    > Модули загружаются один раз, даже если их импортируют в десяти местах. А код внутри модуля всегда работает в строгом режиме.
                    """),
                Test("Тест: DOM и события")),

            new("Модуль 4. TypeScript",
                Video("Зачем нужен TypeScript", "w3bOHpu0z9o", "9:29", """
                    TypeScript — это JavaScript с типами. Вы указываете, какого вида данные ожидаются, и редактор находит ошибки ещё до запуска программы.

                    ## Ошибка, которую поймает TypeScript
                    ```ts
                    function total(price: number, count: number): number {
                        return price * count;
                    }
                    total('100', 2);   // ошибка: '100' — строка, а нужно число
                    ```

                    ## Базовые типы
                    ```ts
                    let name: string = 'Айдана';
                    let age: number = 19;
                    let active: boolean = true;
                    let tags: string[] = ['js', 'ts'];
                    let id: number | string = 42;        // одно из двух
                    ```

                    ## Описываем объект
                    ```ts
                    interface Student {
                        id: number;
                        name: string;
                        email?: string;                   // необязательное поле
                    }

                    function greet(s: Student) {
                        return `Привет, ${s.name}!`;
                    }
                    ```
                    TypeScript компилируется в обычный JavaScript командой `tsc`. В браузер попадает чистый JS.

                    > Часто типы можно не писать: TypeScript сам выводит их. `let x = 5` уже имеет тип `number`.
                    """),
                Article("Типы, интерфейсы и generics", "10 мин", """
                    ## type и interface
                    Оба описывают форму объекта. `interface` можно расширять, `type` умеет объединения.
                    ```ts
                    interface User { id: number; name: string }
                    interface Admin extends User { permissions: string[] }

                    type Status = 'draft' | 'published' | 'archived';
                    ```
                    Тип `Status` разрешает только три строки. Опечатку `'publshed'` TypeScript сразу подчеркнёт.

                    ## Типизируем функции
                    ```ts
                    const format = (value: number, currency = '₸'): string =>
                        `${value.toLocaleString('ru-RU')} ${currency}`;
                    ```

                    ## Generics — типы-параметры
                    ```ts
                    function first<T>(items: T[]): T | undefined {
                        return items[0];
                    }
                    first([1, 2, 3]);        // number
                    first(['a', 'b']);       // string
                    ```

                    ## Типизированный fetch
                    ```ts
                    async function getUsers(): Promise<User[]> {
                        const res = await fetch('/api/users');
                        return res.json();
                    }
                    ```
                    > Избегайте `any`: он выключает проверку типов. Если тип неизвестен, используйте `unknown` и проверьте значение перед использованием.
                    """),
                Test("Тест: TypeScript")),
        ],
        [
            VideoMaterial("Async/Await и Promise", "1idOY3C1gYU", "23:17", """
                Подробно о промисах: как создать свой Promise, что такое resolve и reject, как строить цепочки then и обрабатывать ошибки.

                Хорошо дополняет урок «Promise и async/await».
                """),
            VideoMaterial("TypeScript: полный курс", "LWtHl__oEWc", "2:43:03", """
                Фундаментальный курс по TypeScript от основ до продвинутых типов: generics, utility types, декораторы, настройка tsconfig.

                Смотрите по частям после модуля 4, если хотите углубиться.
                """),
            Note("Шпаргалка по JavaScript", "5 мин чтения", """
                ## Массивы
                ```js
                arr.map(x => x * 2)          arr.filter(x => x > 0)
                arr.reduce((s, x) => s + x, 0)
                arr.find(x => x.id === 5)    arr.some(...)  arr.every(...)
                ```

                ## Объекты
                ```js
                const { a, b = 1, ...rest } = obj;
                const copy = { ...obj, a: 2 };
                Object.keys(obj)  Object.values(obj)  Object.entries(obj)
                ```

                ## Асинхронность
                ```js
                const res = await fetch(url);
                if (!res.ok) throw new Error(res.status);
                const data = await res.json();
                await Promise.all([p1, p2]);
                ```

                ## DOM
                ```js
                document.querySelector('.card')
                el.classList.toggle('open')
                el.addEventListener('click', e => { ... })
                ```
                """),
        ]);
}
