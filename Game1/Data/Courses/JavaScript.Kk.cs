using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class JavaScript
{
    public static CourseText Kk => new(
        "Modern JavaScript", "ES2024 · TypeScript",
        "Заманауи синтаксис, массив әдістері, асинхрондық, DOM және оқиғалармен жұмыс, модульдер және TypeScript негіздері — практикалық мысалдармен.",
        ["Заманауи JavaScript (ES2024) жазу", "map, filter, reduce арқылы массивтермен жұмыс істеу", "async/await және fetch арқылы асинхронды код жазу", "DOM және оқиғалар арқылы бетті басқару", "Кодты TypeScript-те типтеу"],
        [
            new("1-модуль. Заманауи синтаксис",
                L("let, const және бағыттауыш функциялар", """
                    Заманауи JavaScript-те айнымалыларды `const` және `let` арқылы жариялайды. Ескі `var`-ды қолданбаған дұрыс.

                    ## const және let
                    ```js
                    const pi = 3.14;      // қайта меншіктеуге болмайды
                    let count = 0;        // өзгертуге болады
                    count = count + 1;
                    ```
                    > Ереже: әдепкі бойынша `const` жазыңыз. Мән шынымен өзгеретін болса ғана `let`-ке ауыстырыңыз.

                    `const` қайта меншіктеуге тыйым салады, бірақ ішіндегісін өзгертуге емес: `const user = {}; user.name = 'Айдана'` жұмыс істейді.

                    ## Неге var емес
                    `var` бүкіл функцияда, тіпті `{}` блогынан тыс та «көрінеді», бұл таңғаларлық қателерге әкеледі. `let` пен `const` тек өз блогының ішінде өмір сүреді.

                    ## Бағыттауыш (arrow) функциялар
                    ```js
                    // кәдімгі функция
                    function square(x) { return x * x; }

                    // бағыттауыш функция
                    const square = x => x * x;
                    const sum = (a, b) => a + b;
                    const greet = () => console.log('Сәлем!');
                    ```
                    Денесі бір өрнек болса, `return` пен жүйелі жақшалар керек емес.

                    Бағыттауыш функцияның өз `this`-і жоқ: ол оны сырттан алады. Сондықтан оны өңдегіштерге және массив әдістеріне беру ыңғайлы.
                    """, "G4aqyf0OWQw", "16:11"),
                L("Деструктуризация және spread", """
                    Деструктуризация объектіні немесе массивті бір жолда айнымалыларға «ашуға» мүмкіндік береді.

                    ## Объектілер
                    ```js
                    const user = { name: 'Тимур', age: 20, city: 'Алматы' };
                    const { name, age } = user;
                    const { city: town = 'Астана' } = user;   // атын өзгерту және әдепкі мән
                    ```

                    ## Массивтер
                    ```js
                    const [first, second] = [10, 20, 30];
                    [a, b] = [b, a];                          // мәндерді алмастыру
                    ```

                    ## Функция параметрлерінде
                    ```js
                    function showUser({ name, age }) {
                        console.log(`${name}, ${age} жаста`);
                    }
                    ```

                    ## Spread `...` — ашу
                    ```js
                    const copy = { ...user, age: 21 };        // бір өрісі өзгерген көшірме
                    const all = [...arr1, ...arr2];           // массивтерді біріктіру
                    Math.max(...[3, 7, 2]);                   // 7
                    ```

                    ## Rest `...` — қалғанын жинау
                    ```js
                    const { name, ...rest } = user;           // rest = { age, city }
                    const sumAll = (...nums) => nums.reduce((a, b) => a + b, 0);
                    ```
                    > Сол үш нүкте: `=` оң жағында немесе шақыруда олар **ашады** (spread), сол жағында немесе параметрлерде — **жинайды** (rest).
                    """),
                L("Массив әдістері: map, filter, reduce", """
                    Массив әдістері `for` циклдерінің көбін алмастырады және кодты қысқа әрі түсінікті етеді.

                    ```js
                    const students = [
                        { name: 'Айдана', score: 92 },
                        { name: 'Тимур',  score: 67 },
                        { name: 'Ерлан',  score: 81 },
                    ];
                    ```

                    ## map — әр элементті түрлендіру
                    ```js
                    const names = students.map(s => s.name);   // ['Айдана', 'Тимур', 'Ерлан']
                    ```

                    ## filter — сәйкес келетіндерді қалдыру
                    ```js
                    const good = students.filter(s => s.score >= 80);
                    ```

                    ## reduce — бір мәнге жинау
                    ```js
                    const total = students.reduce((sum, s) => sum + s.score, 0);
                    const avg = total / students.length;       // 80
                    ```

                    ## Тағы пайдалылары
                    - `find(s => s.score > 90)` — бірінші сәйкес элемент.
                    - `some(...)` / `every(...)` — ең болмаса біреуі / бәрі сәйкес пе.
                    - `includes(x)` — мән массивте бар ма.
                    - `toSorted((a, b) => b.score - a.score)` — сұрыпталған көшірме (ES2023).

                    > `map` пен `filter` бастапқы массивті өзгертпейді, жаңасын қайтарады. Бұл кодты болжамды етеді.
                    """, "G8IGcltLfSo", "7:29"),
                QuizKk("Тест: ES2024 синтаксисі")),

            new("2-модуль. Асинхрондық",
                L("Event Loop", """
                    JavaScript кодты бір ағында орындайды: бір уақытта бір тапсырма. Сонда сервердің жауабын күткенде ол қалай «қатып қалмайды»? Event Loop — оқиғалар циклі көмектеседі.

                    ## Бұл қалай жұмыс істейді
                    1. Код **шақырулар стегінде** жол-жолымен орындалады.
                    2. Ұзақ операциялар (таймер, серверге сұрау) браузерге беріледі.
                    3. Операция дайын болғанда, оның колбэгі **кезекке** тұрады.
                    4. Стек босаған бойда Event Loop кезектен тапсырманы алады.

                    ```js
                    console.log('1');
                    setTimeout(() => console.log('2'), 0);
                    Promise.resolve().then(() => console.log('3'));
                    console.log('4');
                    // Шығарады: 1, 4, 3, 2
                    ```

                    ## Неге осы рет
                    - `1` және `4` — кәдімгі код, бірден орындалады.
                    - `3` — промис, бұл **микротапсырма**: олар басқалардан бұрын орындалады.
                    - `2` — таймер, бұл **макротапсырма**: 0 кідірісте де өз кезегін күтеді.

                    > Миллион итерациялы ауыр цикл бетті «қатырып» тастайды: стек бос емес кезде Event Loop басуды да, қайта сызуды да өңдей алмайды.
                    """),
                L("Promise және async/await", """
                    Promise (промис) — нәтижені кейінірек қайтаруға берілген уәде. Оның үш күйі бар: күту, орындалды, қабылданбады.

                    ## then бар Promise
                    ```js
                    fetch('/api/courses')
                        .then(response => response.json())
                        .then(courses => console.log(courses))
                        .catch(error => console.error('Қате:', error));
                    ```

                    ## async/await-пен дәл солай
                    ```js
                    async function loadCourses() {
                        try {
                            const response = await fetch('/api/courses');
                            const courses = await response.json();
                            console.log(courses);
                        } catch (error) {
                            console.error('Қате:', error);
                        }
                    }
                    ```
                    `await` промис орындалғанша функцияны «кідіртеді», бірақ бетті бұғаттамайды. Код кәдімгідей жоғарыдан төмен оқылады.

                    ## Бірнеше сұрауды қатар орындау
                    ```js
                    const [users, courses] = await Promise.all([
                        fetch('/api/users').then(r => r.json()),
                        fetch('/api/courses').then(r => r.json()),
                    ]);
                    ```
                    > `await` тек `async`-функцияның ішінде (және модульдердің жоғарғы деңгейінде) жұмыс істейді. Қателерді `try/catch` арқылы ұстаңыз.
                    """),
                L("Fetch API: серверден деректер", """
                    `fetch` — HTTP сұрауларына арналған браузердің кіріктірілген функциясы. Оның көмегімен бет деректерді қайта жүктелмей алады және жібереді.

                    ## GET — алу
                    ```js
                    const res = await fetch('https://jsonplaceholder.typicode.com/users');
                    if (!res.ok) throw new Error(`Қате ${res.status}`);
                    const users = await res.json();
                    ```

                    ## POST — жіберу
                    ```js
                    const res = await fetch('/api/posts', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ title: 'Сәлем', body: 'Мәтін' }),
                    });
                    const created = await res.json();
                    ```

                    > Маңызды тұзақ: `fetch` 404 немесе 500 жауаптарында қате лақтырмайды. Ол жауапты «сәтті» алды, тек статусы нашар. Әрқашан `res.ok` тексеріңіз.

                    ## Жүктелу күйін көрсетеміз
                    ```js
                    list.textContent = 'Жүктелуде…';
                    try {
                        const users = await loadUsers();
                        list.innerHTML = users.map(u => `<li>${u.name}</li>`).join('');
                    } catch {
                        list.textContent = 'Жүктеу мүмкін болмады. Қайталап көріңіз.';
                    }
                    ```
                    """),
                QuizKk("Тест: асинхрондық"),
                L("Практика: API-ден деректерді жүктеу", """
                    `https://jsonplaceholder.typicode.com/users` ашық API-інен деректерді жүктейтін «Пайдаланушылар каталогы» бетін жасаңыз.

                    ## Талаптар
                    1. Ашқанда «Жүктелуде…» көрсетіледі, содан кейін карточкалар тізімі: аты, email, қала.
                    2. Іздеу өрісі жаңа сұраусыз тізімді аты бойынша сүзеді (`filter`).
                    3. Желі қатесі кезінде түсінікті хабарлама және «Қайталау» батырмасы шығады.
                    4. Код `async/await`-те жазылған, жауап `res.ok` арқылы тексеріледі.

                    ## Қалай тапсыру керек
                    `index.html`, `style.css`, `app.js` файлдары бар `.zip` архиві немесе түсініктемеде GitHub Pages сілтемесі.

                    > Бағалау: жүктеу және көрсету (40), іздеу (25), қателерді өңдеу (20), ұқыпты код (15).
                    """)),

            new("3-модуль. DOM және оқиғалар",
                L("DOM: элементтерді табу және өзгерту", """
                    DOM (Document Object Model) — объектілер ағашы түріндегі бет. Ол арқылы JavaScript пайдаланушы көретіннің бәрін оқиды және өзгертеді.

                    ## Элементтерді табу
                    ```js
                    const title = document.querySelector('h1');          // бірінші сәйкесі
                    const buttons = document.querySelectorAll('.btn');   // барлық сәйкестері
                    const form = document.getElementById('login');
                    ```
                    `querySelector`-ге кәдімгі CSS селекторларын жазады: `'#id'`, `'.class'`, `'ul > li'`.

                    ## Өзгерту
                    ```js
                    title.textContent = 'Жаңа тақырып';
                    title.classList.add('active');
                    title.classList.toggle('hidden');
                    input.value = '';
                    img.setAttribute('alt', 'Фото');
                    ```

                    ## Жасау және қосу
                    ```js
                    const li = document.createElement('li');
                    li.textContent = 'Жаңа тармақ';
                    list.append(li);
                    li.remove();
                    ```
                    > `textContent` қауіпсіз: мәтінді сол күйінде қояды. `innerHTML` HTML-ді талдайды, сондықтан пайдаланушы деректерін ешқашан ол арқылы қоймаңыз: XSS осалдықтары осылай пайда болады.
                    """, "0TS2lBBnKJQ", "17:53"),
                L("Оқиғалар және делегирлеу", """
                    Оқиға — бірдеңе болғаны туралы сигнал: басу, мәтін енгізу, форманы жіберу, беттің жүктелуі.

                    ## Өңдегіш
                    ```js
                    button.addEventListener('click', event => {
                        console.log('Басылды!', event.target);
                    });
                    ```

                    ## Жиі кездесетін оқиғалар
                    - `click` — басу, `input` — әр таңбаны енгізу, `change` — мән өзгерді.
                    - `submit` — форманы жіберу, `keydown` — пернені басу.
                    - `DOMContentLoaded` — бет құрылды.

                    ## Әдепкі әрекетті болдырмау
                    ```js
                    form.addEventListener('submit', e => {
                        e.preventDefault();          // бетті қайта жүктемеу
                        sendForm(new FormData(form));
                    });
                    ```

                    ## Делегирлеу
                    Жүз батырманың әрқайсысына өңдегіш қоймай, біреуін ортақ контейнерге қоямыз. Оқиға батырмадан ағаш бойымен жоғары «қалқып шығады».
                    ```js
                    list.addEventListener('click', e => {
                        const btn = e.target.closest('[data-delete]');
                        if (!btn) return;
                        btn.closest('li').remove();
                    });
                    ```
                    > Делегирлеу кейін қосылған элементтер үшін де жұмыс істейді. Тізімнің жаңа тармақтарын қайта «жазылдырудың» қажеті жоқ.
                    """, "Br_7LqsYu4A", "13:19"),
                L("Модульдер: import және export", """
                    Модульдер кодты файлдарға бөлуге мүмкіндік береді. Әр файл — басқаларға кедергі келтірмейтін өз айнымалылары бар бөлек модуль.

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
                    - **Атаулы экспорт** (`export const`) — сол атпен жүйелі жақшада импортталады.
                    - **Әдепкі экспорт** (`export default`) — файлға біреу, импорттағанда кез келген ат таңдауға болады.

                    ## Браузерде қосу
                    ```html
                    <script type="module" src="app.js"></script>
                    ```
                    > Модуль он жерде импортталса да, бір рет жүктеледі. Ал модуль ішіндегі код әрқашан қатаң режимде жұмыс істейді.
                    """),
                QuizKk("Тест: DOM және оқиғалар")),

            new("4-модуль. TypeScript",
                L("TypeScript не үшін керек", """
                    TypeScript — типтері бар JavaScript. Қандай деректер күтілетінін көрсетесіз, ал редактор қателерді бағдарлама іске қосылғанға дейін табады.

                    ## TypeScript ұстайтын қате
                    ```ts
                    function total(price: number, count: number): number {
                        return price * count;
                    }
                    total('100', 2);   // қате: '100' — жол, ал сан керек
                    ```

                    ## Негізгі типтер
                    ```ts
                    let name: string = 'Айдана';
                    let age: number = 19;
                    let active: boolean = true;
                    let tags: string[] = ['js', 'ts'];
                    let id: number | string = 42;        // екеуінің бірі
                    ```

                    ## Объектіні сипаттаймыз
                    ```ts
                    interface Student {
                        id: number;
                        name: string;
                        email?: string;                   // міндетті емес өріс
                    }

                    function greet(s: Student) {
                        return `Сәлем, ${s.name}!`;
                    }
                    ```
                    TypeScript `tsc` командасымен кәдімгі JavaScript-ке компиляцияланады. Браузерге таза JS жетеді.

                    > Көбіне типтерді жазудың қажеті жоқ: TypeScript оларды өзі шығарады. `let x = 5` типі қазірдің өзінде `number`.
                    """, "gLUTvpLdl3s", "12:17"),
                L("Типтер, интерфейстер және generics", """
                    ## type және interface
                    Екеуі де объектінің пішінін сипаттайды. `interface`-ті кеңейтуге болады, `type` біріктірулерді біледі.
                    ```ts
                    interface User { id: number; name: string }
                    interface Admin extends User { permissions: string[] }

                    type Status = 'draft' | 'published' | 'archived';
                    ```
                    `Status` типі тек үш жолға рұқсат береді. `'publshed'` деген қатенің астын TypeScript бірден сызады.

                    ## Функцияларды типтеу
                    ```ts
                    const format = (value: number, currency = '₸'): string =>
                        `${value.toLocaleString('kk-KZ')} ${currency}`;
                    ```

                    ## Generics — тип-параметрлер
                    ```ts
                    function first<T>(items: T[]): T | undefined {
                        return items[0];
                    }
                    first([1, 2, 3]);        // number
                    first(['a', 'b']);       // string
                    ```

                    ## Типтелген fetch
                    ```ts
                    async function getUsers(): Promise<User[]> {
                        const res = await fetch('/api/users');
                        return res.json();
                    }
                    ```
                    > `any`-ден аулақ болыңыз: ол типтерді тексеруді өшіреді. Тип белгісіз болса, `unknown` қолданып, мәнді пайдаланар алдында тексеріңіз.
                    """),
                QuizKk("Тест: TypeScript")),
        ],
        [
            M("Async/Await және Promise", """
                Промистер туралы толығырақ: өз Promise-іңізді қалай жасау керек, resolve және reject деген не, then тізбектерін қалай құру және қателерді қалай өңдеу керек.

                «Promise және async/await» сабағын жақсы толықтырады.
                """, "ey_rkH0HZa8", "50:29"),
            M("TypeScript: толық курс", """
                TypeScript бойынша негізден күрделі типтерге дейінгі іргелі курс: generics, utility types, декораторлар, tsconfig баптау.

                Тереңірек үйренгіңіз келсе, 4-модульден кейін бөлім-бөлімімен қараңыз.
                """, "gLUTvpLdl3s", "12:18"),
            M("JavaScript бойынша шпаргалка", """
                ## Массивтер
                ```js
                arr.map(x => x * 2)          arr.filter(x => x > 0)
                arr.reduce((s, x) => s + x, 0)
                arr.find(x => x.id === 5)    arr.some(...)  arr.every(...)
                ```

                ## Объектілер
                ```js
                const { a, b = 1, ...rest } = obj;
                const copy = { ...obj, a: 2 };
                Object.keys(obj)  Object.values(obj)  Object.entries(obj)
                ```

                ## Асинхрондық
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
                """, meta: "5 мин оқу"),
        ]);
}
