using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class JavaScript
{
    public static CourseText En => new(
        "Modern JavaScript", "ES2024 · TypeScript",
        "Modern syntax, array methods, asynchronous code, working with the DOM and events, modules and TypeScript basics — with hands-on examples.",
        ["Write modern JavaScript (ES2024)", "Work with arrays using map, filter and reduce", "Write asynchronous code with async/await and fetch", "Control the page through the DOM and events", "Add types with TypeScript"],
        [
            new("Module 1. Modern syntax",
                L("let, const and arrow functions", """
                    In modern JavaScript variables are declared with `const` and `let`. It's best not to use the old `var`.

                    ## const and let
                    ```js
                    const pi = 3.14;      // can't be reassigned
                    let count = 0;        // can change
                    count = count + 1;
                    ```
                    > Rule: write `const` by default. Switch to `let` only when the value really will change.

                    `const` forbids reassignment, not changing the contents: `const user = {}; user.name = 'Aidana'` works.

                    ## Why not var
                    `var` is visible in the whole function, even outside the `{}` block, and that leads to strange bugs. `let` and `const` live only inside their own block.

                    ## Arrow functions
                    ```js
                    // a regular function
                    function square(x) { return x * x; }

                    // an arrow function
                    const square = x => x * x;
                    const sum = (a, b) => a + b;
                    const greet = () => console.log('Hi!');
                    ```
                    If the body is a single expression, you need neither `return` nor curly braces.

                    An arrow function has no `this` of its own: it takes it from outside. That makes it handy to pass into handlers and array methods.
                    """, "9WIJQDvt4Us", "8:37"),
                L("Destructuring and spread", """
                    Destructuring lets you "unpack" an object or an array into variables in one line.

                    ## Objects
                    ```js
                    const user = { name: 'Timur', age: 20, city: 'Almaty' };
                    const { name, age } = user;
                    const { city: town = 'Astana' } = user;   // renaming and a default value
                    ```

                    ## Arrays
                    ```js
                    const [first, second] = [10, 20, 30];
                    [a, b] = [b, a];                          // swap values
                    ```

                    ## In function parameters
                    ```js
                    function showUser({ name, age }) {
                        console.log(`${name}, ${age} years old`);
                    }
                    ```

                    ## Spread `...` — expand
                    ```js
                    const copy = { ...user, age: 21 };        // a copy with one field changed
                    const all = [...arr1, ...arr2];           // join arrays
                    Math.max(...[3, 7, 2]);                   // 7
                    ```

                    ## Rest `...` — collect the rest
                    ```js
                    const { name, ...rest } = user;           // rest = { age, city }
                    const sumAll = (...nums) => nums.reduce((a, b) => a + b, 0);
                    ```
                    > The same three dots: on the right of `=` or in a call they **expand** (spread); on the left or in parameters they **collect** (rest).
                    """, "UgEaJBz3bjY", "3:31"),
                L("Array methods: map, filter, reduce", """
                    Array methods replace most `for` loops and make code shorter and clearer.

                    ```js
                    const students = [
                        { name: 'Aidana', score: 92 },
                        { name: 'Timur',  score: 67 },
                        { name: 'Yerlan', score: 81 },
                    ];
                    ```

                    ## map — transform each element
                    ```js
                    const names = students.map(s => s.name);   // ['Aidana', 'Timur', 'Yerlan']
                    ```

                    ## filter — keep the matching ones
                    ```js
                    const good = students.filter(s => s.score >= 80);
                    ```

                    ## reduce — fold into one value
                    ```js
                    const total = students.reduce((sum, s) => sum + s.score, 0);
                    const avg = total / students.length;       // 80
                    ```

                    ## More useful ones
                    - `find(s => s.score > 90)` — the first matching element.
                    - `some(...)` / `every(...)` — does at least one / does every element match.
                    - `includes(x)` — is the value in the array.
                    - `toSorted((a, b) => b.score - a.score)` — a sorted copy (ES2023).

                    > `map` and `filter` don't change the original array; they return a new one. That keeps code predictable.
                    """, "PojpwEbOQJg", "11:47"),
                QuizEn("Quiz: ES2024 syntax")),

            new("Module 2. Asynchronous code",
                L("Event Loop", """
                    JavaScript runs code in a single thread: one task at a time. So how does it not "freeze" while waiting for the server? The Event Loop helps.

                    ## How it works
                    1. Code runs line by line on the **call stack**.
                    2. Long operations (a timer, a server request) are handed to the browser.
                    3. When an operation is ready, its callback joins a **queue**.
                    4. The Event Loop takes a task from the queue as soon as the stack is free.

                    ```js
                    console.log('1');
                    setTimeout(() => console.log('2'), 0);
                    Promise.resolve().then(() => console.log('3'));
                    console.log('4');
                    // Prints: 1, 4, 3, 2
                    ```

                    ## Why this order
                    - `1` and `4` are ordinary code and run right away.
                    - `3` is a promise, a **microtask**: those run before the rest.
                    - `2` is a timer, a **macrotask**: it waits its turn even with a 0 delay.

                    > A heavy loop of a million iterations "hangs" the page: while the stack is busy, the Event Loop can handle neither a click nor a repaint.
                    """, "eiC58R16hb8", "12:35"),
                L("Promise and async/await", """
                    A Promise is a promise to return a result later. It has three states: pending, fulfilled, rejected.

                    ## Promise with then
                    ```js
                    fetch('/api/courses')
                        .then(response => response.json())
                        .then(courses => console.log(courses))
                        .catch(error => console.error('Error:', error));
                    ```

                    ## The same with async/await
                    ```js
                    async function loadCourses() {
                        try {
                            const response = await fetch('/api/courses');
                            const courses = await response.json();
                            console.log(courses);
                        } catch (error) {
                            console.error('Error:', error);
                        }
                    }
                    ```
                    `await` "pauses" the function until the promise settles, but doesn't block the page. The code reads top to bottom like ordinary code.

                    ## Several requests in parallel
                    ```js
                    const [users, courses] = await Promise.all([
                        fetch('/api/users').then(r => r.json()),
                        fetch('/api/courses').then(r => r.json()),
                    ]);
                    ```
                    > `await` works only inside an `async` function (and at the top level of modules). Catch errors with `try/catch`.
                    """, "670f71LTWpM", "13:55"),
                L("Fetch API: data from the server", """
                    `fetch` is the browser's built-in function for HTTP requests. With it a page gets and sends data without reloading.

                    ## GET — read
                    ```js
                    const res = await fetch('https://jsonplaceholder.typicode.com/users');
                    if (!res.ok) throw new Error(`Error ${res.status}`);
                    const users = await res.json();
                    ```

                    ## POST — send
                    ```js
                    const res = await fetch('/api/posts', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ title: 'Hello', body: 'Text' }),
                    });
                    const created = await res.json();
                    ```

                    > An important trap: `fetch` doesn't throw on a 404 or 500. It "successfully" got a response, just with a bad status. Always check `res.ok`.

                    ## Show the loading state
                    ```js
                    list.textContent = 'Loading…';
                    try {
                        const users = await loadUsers();
                        list.innerHTML = users.map(u => `<li>${u.name}</li>`).join('');
                    } catch {
                        list.textContent = 'Could not load. Please try again.';
                    }
                    ```
                    """, "cuEtnrL9-H0", "6:35"),
                QuizEn("Quiz: asynchronous code"),
                L("Practice: loading data from an API", """
                    Build a "User directory" page that loads data from the open API `https://jsonplaceholder.typicode.com/users`.

                    ## Requirements
                    1. On open it shows "Loading…", then a list of cards: name, email, city.
                    2. A search field filters the list by name without new requests (`filter`).
                    3. On a network error a clear message and a "Retry" button appear.
                    4. The code uses `async/await` and checks the response with `res.ok`.

                    ## How to hand in
                    A `.zip` archive with `index.html`, `style.css`, `app.js` or a GitHub Pages link in the comment.

                    > Grading: loading and display (40), search (25), error handling (20), tidy code (15).
                    """)),

            new("Module 3. DOM and events",
                L("DOM: finding and changing elements", """
                    The DOM (Document Object Model) is the page as a tree of objects. Through it JavaScript reads and changes everything the user sees.

                    ## Find elements
                    ```js
                    const title = document.querySelector('h1');          // the first match
                    const buttons = document.querySelectorAll('.btn');   // every match
                    const form = document.getElementById('login');
                    ```
                    `querySelector` takes ordinary CSS selectors: `'#id'`, `'.class'`, `'ul > li'`.

                    ## Change them
                    ```js
                    title.textContent = 'A new title';
                    title.classList.add('active');
                    title.classList.toggle('hidden');
                    input.value = '';
                    img.setAttribute('alt', 'Photo');
                    ```

                    ## Create and add
                    ```js
                    const li = document.createElement('li');
                    li.textContent = 'A new item';
                    list.append(li);
                    li.remove();
                    ```
                    > `textContent` is safe: it inserts text as is. `innerHTML` parses HTML, so never insert user data through it: that is how XSS vulnerabilities appear.
                    """, "y17RuWkWdn8", "18:37"),
                L("Events and delegation", """
                    An event is a signal that something happened: a click, typing, submitting a form, the page loading.

                    ## A handler
                    ```js
                    button.addEventListener('click', event => {
                        console.log('Clicked!', event.target);
                    });
                    ```

                    ## Common events
                    - `click` — a click, `input` — every keystroke in a field, `change` — the value changed.
                    - `submit` — a form is sent, `keydown` — a key is pressed.
                    - `DOMContentLoaded` — the page is built.

                    ## Cancel the default action
                    ```js
                    form.addEventListener('submit', e => {
                        e.preventDefault();          // don't reload the page
                        sendForm(new FormData(form));
                    });
                    ```

                    ## Delegation
                    Instead of a handler on each of a hundred buttons, put one on their common container. The event "bubbles" up the tree from the button.
                    ```js
                    list.addEventListener('click', e => {
                        const btn = e.target.closest('[data-delete]');
                        if (!btn) return;
                        btn.closest('li').remove();
                    });
                    ```
                    > Delegation also works for elements added later. New list items don't need to be "subscribed" again.
                    """, "XF1_MlZ5l6M", "18:03"),
                L("Modules: import and export", """
                    Modules let you split code into files. Each file is a separate module with its own variables that don't clash with others.

                    ## Export
                    ```js
                    // math.js
                    export const PI = 3.14;
                    export function sum(a, b) { return a + b; }
                    export default function multiply(a, b) { return a * b; }
                    ```

                    ## Import
                    ```js
                    // app.js
                    import multiply, { sum, PI } from './math.js';
                    import * as math from './math.js';
                    ```
                    - **Named export** (`export const`) is imported in curly braces under the same name.
                    - **Default export** (`export default`) — one per file; you can pick any name when importing.

                    ## In the browser
                    ```html
                    <script type="module" src="app.js"></script>
                    ```
                    > A module loads once, even if ten places import it. And code inside a module always runs in strict mode.
                    """, "fl-_6d18DN0", "6:05"),
                QuizEn("Quiz: DOM and events")),

            new("Module 4. TypeScript",
                L("Why TypeScript", """
                    TypeScript is JavaScript with types. You state what kind of data is expected, and the editor finds mistakes before the program even runs.

                    ## A mistake TypeScript catches
                    ```ts
                    function total(price: number, count: number): number {
                        return price * count;
                    }
                    total('100', 2);   // error: '100' is a string, a number is needed
                    ```

                    ## Basic types
                    ```ts
                    let name: string = 'Aidana';
                    let age: number = 19;
                    let active: boolean = true;
                    let tags: string[] = ['js', 'ts'];
                    let id: number | string = 42;        // one of the two
                    ```

                    ## Describing an object
                    ```ts
                    interface Student {
                        id: number;
                        name: string;
                        email?: string;                   // an optional field
                    }

                    function greet(s: Student) {
                        return `Hi, ${s.name}!`;
                    }
                    ```
                    TypeScript compiles to plain JavaScript with the `tsc` command. Only plain JS reaches the browser.

                    > Often you don't need to write types: TypeScript infers them. `let x = 5` already has the type `number`.
                    """, "ahCwqrYpIuM", "12:01"),
                L("Types, interfaces and generics", """
                    ## type and interface
                    Both describe the shape of an object. An `interface` can be extended; a `type` can form unions.
                    ```ts
                    interface User { id: number; name: string }
                    interface Admin extends User { permissions: string[] }

                    type Status = 'draft' | 'published' | 'archived';
                    ```
                    The `Status` type allows only three strings. TypeScript underlines the typo `'publshed'` at once.

                    ## Typing functions
                    ```ts
                    const format = (value: number, currency = '₸'): string =>
                        `${value.toLocaleString('en-US')} ${currency}`;
                    ```

                    ## Generics — type parameters
                    ```ts
                    function first<T>(items: T[]): T | undefined {
                        return items[0];
                    }
                    first([1, 2, 3]);        // number
                    first(['a', 'b']);       // string
                    ```

                    ## A typed fetch
                    ```ts
                    async function getUsers(): Promise<User[]> {
                        const res = await fetch('/api/users');
                        return res.json();
                    }
                    ```
                    > Avoid `any`: it switches type checking off. If a type is unknown, use `unknown` and check the value before using it.
                    """),
                QuizEn("Quiz: TypeScript")),
        ],
        [
            M("Async/Await and Promise", """
                Promises in detail: how to create your own Promise, what resolve and reject are, how to chain then and handle errors.

                A good companion to the "Promise and async/await" lesson.
                """, "DHvZLI7Db8E", "11:31"),
            M("TypeScript: full course", """
                A complete TypeScript course for beginners: types, interfaces, classes, generics and setting up the compiler.

                Watch it in parts after module 4 if you want to go deeper.
                """, "d56mG7DezGs", "1:04:28"),
            M("JavaScript cheat sheet", """
                ## Arrays
                ```js
                arr.map(x => x * 2)          arr.filter(x => x > 0)
                arr.reduce((s, x) => s + x, 0)
                arr.find(x => x.id === 5)    arr.some(...)  arr.every(...)
                ```

                ## Objects
                ```js
                const { a, b = 1, ...rest } = obj;
                const copy = { ...obj, a: 2 };
                Object.keys(obj)  Object.values(obj)  Object.entries(obj)
                ```

                ## Asynchronous code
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
                """, meta: "5 min read"),
        ]);
}
