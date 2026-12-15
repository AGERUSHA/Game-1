namespace Game1.Data;

// English versions of the quiz questions (PHP, SQL, JavaScript), in the same order as the
// Russian ones (first set, then MoreQuestions / ModuleQuizzes). Options keep their positions.
public static partial class TestSeed
{
    private static Dictionary<string, Tq[]> En1 => new()
    {
        ["Тест: основы Laravel"] =
        [
            new("What does the letter “C” stand for in MVC?", "MVC", "MVC = Model–View–Controller. The controller takes the request and connects the model with the view.", ["Component", "Controller", "Container", "Collection"]),
            new("Which layer is responsible for business logic and working with data?", "MVC", "The model holds the data and the rules for it; the view only displays.", ["View", "Model", "Router", "Middleware"]),
            new("Where does Laravel keep view templates by default?", "Laravel", "Blade templates live in resources/views, e.g. resources/views/posts/index.blade.php.", ["app/Views", "resources/views", "public/views", "routes/views"]),
            new("Which command creates a new controller?", "Laravel", "Artisan is Laravel's console; make:controller creates a stub in app/Http/Controllers.", ["php artisan make:controller", "php artisan new:controller", "composer controller", "laravel make controller"]),
            new("Which file describes the web routes?", "Laravel", "routes/web.php holds browser routes (with sessions and CSRF); routes/api.php is for the API.", ["routes/web.php", "app/routes.php", "config/routes.php", "public/index.php"]),
            new("What is middleware for?", "Laravel", "Middleware sits between the request and the controller: it checks sign-in, CSRF, roles and so on.", ["Styling pages", "Filtering HTTP requests", "Migrations", "Tests"]),
            new("What does {{ $title }} print in Blade?", "Blade", "Double curly braces print the value and escape HTML — protection against XSS.", ["Nothing, it's a comment", "The value without escaping", "The value with HTML escaped", "The variable's name"]),
            new("Which Blade directive pulls in a shared page layout?", "Blade", "@extends('layouts.app') says the page inherits a layout; the content goes in through @section.", ["@extends", "@include", "@yield", "@csrf"]),
        ],
        ["Тест: MVC и валидация"] =
        [
            new("In MVC, who receives the HTTP request and decides what to do?", "MVC", "The controller receives the request, talks to the model and picks the view.", ["Model", "View", "Controller", "Middleware"]),
            new("Where should business logic go if a controller method has grown large?", "MVC", "A controller should stay \"thin\": move the logic into the model or a separate service.", ["Into the model or a separate service", "Into a Blade template", "Into the routes file", "Into .env"]),
            new("What does $request->validate([...]) do when validation fails?", "Validation", "Laravel itself sends the user back to the form with the errors and the old values.", ["Deletes the record", "Returns to the form with errors and the entered data", "Shows a 500 error", "Lets the data through"]),
            new("How do you show a field's old value after failed validation?", "Blade", "old('title') returns what the user typed before the error.", ["{{ $title }}", "@csrf", "{{ request() }}", "{{ old('title') }}"]),
            new("What does the rule 'required|max:255' mean?", "Validation", "The field is required and at most 255 characters long.", ["A required field of at most 255 characters", "The field is optional", "Exactly 255 characters", "A number up to 255"]),
            new("Which error do you get without @csrf in a POST form?", "Security", "Laravel rejects the request with 419 (Page Expired) — protection against CSRF attacks.", ["404", "500", "419", "401"]),
            new("Which command creates a Form Request class?", "Validation", "make:request creates a class with validation rules in app/Http/Requests.", ["php artisan make:rule", "php artisan make:request StorePostRequest", "php artisan make:validator", "composer request"]),
            new("How many routes does Route::resource('posts', PostController::class) create?", "Routes", "7 routes: index, create, store, show, edit, update, destroy.", ["1", "3", "5", "7"]),
        ],
        ["Тест: Eloquent ORM"] =
        [
            new("Which Eloquent method describes a one-to-many relationship?", "Eloquent", "hasMany() — one record has many related ones (an author has many posts). The other side is belongsTo().", ["belongsTo()", "hasOne()", "hasMany()", "morphTo()"]),
            new("What does the with() method do in Eloquent?", "Eloquent", "with() loads relations up front in one query and removes the N+1 problem.", ["Eager-loads relations", "Deletes records", "Starts a transaction", "Sorts the result"]),
            new("What does INNER JOIN return if the right table has no match?", "SQL JOIN", "INNER JOIN keeps only pairs. To keep a row without a pair you need LEFT JOIN.", ["A row with NULL", "The row is left out of the result", "An error", "Every row of the right table"]),
            new("Why does a model have a $fillable property?", "Eloquent", "$fillable lists the fields that may be mass-assigned via create() — protection against slipping in fields like is_admin.", ["For sorting", "For relations", "To guard against mass assignment", "For caching"]),
            new("Which relationship fits \"students ↔ courses\"?", "Eloquent", "Many students on many courses — belongsToMany through a pivot table.", ["hasOne", "hasMany", "belongsTo", "belongsToMany"]),
            new("What does Post::find(999) return if there is no such record?", "Eloquent", "find() returns null; findOrFail() throws instead and shows a 404.", ["An empty model", "null", "A 500 error", "The first record"]),
            new("How does Eloquent solve the N+1 query problem?", "Eloquent", "Eager loading with('user') fetches the related records in one extra query.", ["By caching the page", "With a table index", "With the save() method", "With eager loading via with()"]),
            new("Which command applies new migrations?", "Migrations", "php artisan migrate runs the migrations in database/migrations that haven't run yet.", ["php artisan migrate", "php artisan db:seed", "composer migrate", "php artisan make:migration"]),
        ],
        ["Тест: REST API"] =
        [
            new("Which HTTP method is used to create a new record?", "REST", "POST creates a resource; GET only reads, PUT/PATCH change an existing one, DELETE deletes.", ["GET", "POST", "PUT", "DELETE"]),
            new("Which address follows REST principles for deleting post 5?", "REST", "In REST the address is the resource (a noun) and the method sets the action: DELETE /api/posts/5.", ["GET /api/deletePost?id=5", "POST /api/posts/5/delete", "DELETE /api/posts/5", "DELETE /api/delete/posts"]),
            new("Which code does an API return when data validation fails?", "HTTP", "422 Unprocessable Entity — the data arrived but failed validation. Laravel returns it itself with the list of errors.", ["200", "401", "404", "422"]),
            new("How is 401 different from 403?", "HTTP", "401 — the user isn't identified (no token or a wrong one). 403 — identified, but not allowed to do this.", ["401 — not signed in, 403 — signed in but not allowed", "401 — no record, 403 — server error", "They're the same", "401 — validation error, 403 — success"]),
            new("How does a client send a Sanctum token with a request?", "Sanctum", "The token goes in the Authorization header, preceded by the word Bearer.", ["In the URL: /api/posts?token=…", "In the header Authorization: Bearer <token>", "In a cookie named sanctum", "In the body of every request"]),
            new("What does the auth:sanctum middleware do on a route?", "Sanctum", "The middleware lets the request through only with a valid token; otherwise the answer is 401.", ["Encrypts the response", "Creates a token", "Lets through only requests with a valid token", "Turns on caching"]),
            new("Which status code means \"record created\"?", "HTTP", "201 Created is the standard answer to a successful POST.", ["200", "201", "204", "302"]),
            new("What best describes a REST resource in the address?", "REST", "The address holds a plural noun (/api/posts); the HTTP method sets the action.", ["A verb: /api/getPosts", "A function number: /api/f12", "A noun: /api/posts", "A table name with a prefix: /api/tbl_posts"]),
        ],
        ["Тест: основы SQL"] =
        [
            new("Which statement selects data from a table?", "SELECT", "SELECT reads rows; INSERT, UPDATE and DELETE change them.", ["SELECT", "INSERT", "UPDATE", "CREATE"]),
            new("What does WHERE do?", "SELECT", "WHERE picks rows by a condition, before grouping and sorting.", ["Sorts rows", "Filters rows", "Groups rows", "Creates an index"]),
            new("How do you sort in descending order?", "SELECT", "ORDER BY column DESC — descending; ASC (the default) — ascending.", ["ORDER BY score UP", "SORT BY score", "ORDER BY score DESC", "GROUP BY score DESC"]),
            new("What is a primary key?", "Tables", "A primary key is unique and never NULL — it finds exactly one row.", ["The biggest column", "A column that uniquely identifies a row", "A column with a password", "Any text column"]),
            new("Which type fits a date and time in SQL Server?", "Tables", "DATETIME2 stores a date and time with high precision.", ["INT", "BIT", "NVARCHAR(10)", "DATETIME2"]),
            new("How do you find students whose email is not filled in?", "WHERE", "NULL is compared with IS NULL; = NULL is always \"unknown\" and finds no rows.", ["WHERE email = NULL", "WHERE email = ''", "WHERE email IS NULL", "WHERE NOT email"]),
            new("What does LIMIT 10 (or TOP 10 in SQL Server) do?", "SELECT", "It limits the result to the first 10 rows — usually together with ORDER BY.", ["Returns the first 10 rows", "Deletes 10 rows", "Selects 10 columns", "Waits 10 seconds"]),
            new("Which condition finds names starting with \"A\"?", "WHERE", "LIKE with a pattern: % means any number of any characters.", ["name = 'A*'", "name IN ('A')", "name BETWEEN 'A'", "name LIKE 'A%'"]),
        ],
        ["Тест: JOIN и группировка"] =
        [
            new("Which JOIN shows every student, even those without grades?", "JOIN", "LEFT JOIN keeps every row of the left table; without a pair the right side is NULL.", ["INNER JOIN", "LEFT JOIN", "CROSS JOIN", "None"]),
            new("How do you find students without a single grade?", "JOIN", "LEFT JOIN and a check that there's no pair on the right: WHERE g.id IS NULL.", ["INNER JOIN ... WHERE g.score = 0", "SELECT * FROM grades WHERE student_id IS NULL", "GROUP BY without HAVING", "LEFT JOIN grades g ... WHERE g.id IS NULL"]),
            new("What does the foreign key student_id REFERENCES students(id) do?", "Keys", "The database won't let you record a grade for a student who isn't in the students table.", ["Prevents pointing to a student who doesn't exist", "Speeds up sorting", "Encrypts the data", "Removes duplicates"]),
            new("How is WHERE different from HAVING?", "GROUP BY", "WHERE filters rows before grouping, HAVING filters groups after it.", ["No difference", "HAVING only works with JOIN", "WHERE filters rows, HAVING filters groups", "WHERE only works with numbers"]),
            new("Which function calculates the average score?", "Aggregates", "AVG() is the average; SUM is the total, COUNT the number.", ["SUM()", "AVG()", "MAX()", "COUNT()"]),
            new("What happens with ON DELETE CASCADE when a student is deleted?", "Keys", "The related rows (grades) are deleted automatically.", ["Their grades are deleted automatically", "The deletion is forbidden", "The grades stay unchanged", "The whole grades table is deleted"]),
            new("Why can't you just add a name column without an aggregate to a SELECT with GROUP BY?", "GROUP BY", "A group has many rows and the database doesn't know which name to show — the column must be in GROUP BY or in an aggregate.", ["name is a reserved word", "It slows the query down", "SQL forbids strings", "The database doesn't know which of the group's values to show"]),
            new("What does the alias s in FROM students s do?", "JOIN", "A short table name: s.name instead of students.name.", ["Sorts the table", "Copies the table", "Gives the table a short name in the query", "Turns on an index"]),
        ],
        ["Тест: изменение данных и нормализация"] =
        [
            new("What happens after UPDATE students SET group_name = 'IT-2' without WHERE?", "UPDATE", "Without WHERE the update applies to every row — all students end up in group IT-2.", ["A syntax error", "The first row changes", "Every row of the table changes", "Nothing changes"]),
            new("Which command adds a new row to a table?", "INSERT", "INSERT INTO table (columns) VALUES (values) adds rows.", ["INSERT INTO", "ADD ROW", "UPDATE", "CREATE ROW"]),
            new("What is the safe thing to do before a DELETE with a condition?", "DELETE", "A SELECT with the same WHERE shows which rows will be deleted — an easy way to spot a wrong condition.", ["Nothing, DELETE is always safe", "Run a SELECT with the same WHERE", "Drop the indexes", "Run TRUNCATE"]),
            new("\"Python, SQL\" in one cell breaks which normal form?", "Normalization", "1NF requires atomic values: one value per cell.", ["1NF", "2NF", "3NF", "None"]),
            new("The orders table stores the client's phone. Why is that bad?", "Normalization", "The phone depends on the client, not the order: when the number changes many rows need updating, and the data starts contradicting itself.", ["Phones take a lot of space", "Orders can't be deleted", "SQL forbids it", "The phone repeats and can get out of sync when it changes"]),
            new("What relationship is it if a student takes many courses and a course has many students?", "Design", "Many-to-many is built with a pivot table, e.g. enrollments(student_id, course_id).", ["One to one", "One to many", "Many to many", "No relationship"]),
            new("What does TRUNCATE TABLE logs do?", "DELETE", "TRUNCATE quickly deletes every row of the table but keeps the table itself.", ["Drops the whole table", "Deletes the first row", "Quickly empties every row of the table", "Compresses the table"]),
            new("Which pivot table is needed for the many-to-many \"students — courses\" relationship?", "Design", "enrollments(student_id, course_id) stores the pairs \"who is on which course\".", ["enrollments(student_id, course_id)", "students(course_id)", "courses(student_id)", "None — one column is enough"]),
        ],
        ["Тест: индексы и транзакции"] =
        [
            new("What is an index for?", "Indexes", "An index works like the index of a book: the database finds the rows at once without reading the whole table.", ["To compress the table", "To speed up finding rows", "To forbid duplicates in any column", "To keep a backup"]),
            new("When can an index hurt?", "Indexes", "Every INSERT and UPDATE updates all the table's indexes, so too many of them slow writes down.", ["When the table is large", "When the column is often searched", "When the table changes very often and has many indexes", "Never"]),
            new("Which command shows a query's execution plan?", "Indexes", "EXPLAIN shows whether the database uses an index or reads the whole table.", ["EXPLAIN", "DESCRIBE INDEX", "SHOW PLAN TABLE", "ANALYZE ROWS"]),
            new("What does a transaction's \"atomicity\" mean?", "Transactions", "Atomicity: all the transaction's commands run together, or none of them does.", ["The transaction runs very fast", "The data is kept in one file", "Transactions don't see each other", "All or nothing"]),
            new("What does ROLLBACK do?", "Transactions", "ROLLBACK undoes every change made after BEGIN.", ["Saves the changes", "Undoes the current transaction's changes", "Drops the table", "Restarts the server"]),
            new("When is a transaction needed most?", "Transactions", "A money transfer is two changes that only make sense together: the debit and the credit.", ["A transfer between accounts", "A single SELECT", "Creating an index", "Reading settings"]),
            new("Which constraints create an index automatically?", "Indexes", "PRIMARY KEY and UNIQUE check uniqueness through an index, so one is created for them.", ["NOT NULL", "PRIMARY KEY and UNIQUE", "CHECK", "DEFAULT"]),
            new("What does Durability guarantee in ACID?", "Transactions", "After COMMIT the data survives even a crash or a power cut.", ["Transactions don't see each other", "Every database rule holds", "All or nothing", "After COMMIT the data survives even a crash"]),
        ],
        ["Тест: синтаксис ES2024"] =
        [
            new("How is const different from let?", "Variables", "A const can't be reassigned, but the contents of an object in a const can change.", ["A const can't be reassigned", "const is faster", "let can't change", "No difference"]),
            new("What does this code print?", "Destructuring", "Destructuring takes the name property from the user object.", ["undefined", "user", "Аня", "An error"]),
            new("What does ... do in { ...user, age: 21 }?", "Spread", "Spread copies the properties into a new object; age is then overwritten.", ["Deletes user", "Copies user's properties into a new object", "Creates an array", "Nothing"]),
            new("Does an arrow function have its own this?", "Functions", "An arrow function takes this from the surrounding code — that's why it's handy in handlers.", ["Yes, always", "No, it takes this from outside", "Only in classes", "Only in modules"]),
            new("What does [1, 2, 3].map(x => x * 2) return?", "Arrays", "map creates a new array by applying the function to each element.", ["6", "[1, 2, 3]", "[2, 3, 4]", "[2, 4, 6]"]),
            new("What does [1, 2, 3, 4].filter(x => x % 2 === 0) return?", "Arrays", "filter keeps the elements for which the condition is true — the even numbers.", ["[1, 3]", "[2, 4]", "[true, false]", "4"]),
            new("What is [1, 2, 3].reduce((s, x) => s + x, 0)?", "Arrays", "reduce adds the elements into an accumulator starting from 0: 0+1+2+3 = 6.", ["0", "3", "6", "[1, 2, 3]"]),
            new("What does const { name, ...rest } = user do?", "Destructuring", "name gets the name field, and rest gets an object with all the other fields.", ["Takes name and collects the other fields into rest", "Copies the whole user into rest", "Deletes name from user", "A syntax error"]),
        ],
        ["Тест: асинхронность"] =
        [
            new("In what order is this printed: console.log(1); setTimeout(() => console.log(2)); Promise.resolve().then(() => console.log(3)); console.log(4)?", "Event Loop", "Synchronous code first (1, 4), then microtasks (3), then the timer (2).", ["1, 2, 3, 4", "1, 4, 3, 2", "1, 4, 2, 3", "4, 3, 2, 1"]),
            new("Does fetch throw an error on a 404 response?", "fetch", "No: fetch rejects only on a network error. Check the status with res.ok.", ["Yes, always", "Only in Chrome", "No, you have to check res.ok", "Only for POST"]),
            new("Where can you use await?", "async/await", "Inside an async function (and at the top level of ES modules).", ["Inside an async function", "Anywhere in the code", "Only in loops", "Only in click handlers"]),
            new("How do you run two requests in parallel and wait for both?", "Promise", "Promise.all starts the promises at once and waits until all of them settle.", ["Two awaits in a row", "setTimeout", "Promise.resolve", "Promise.all([p1, p2])"]),
            new("How do you catch an error in an async function?", "async/await", "Errors from await are caught with an ordinary try/catch.", ["With if (error)", "try { await ... } catch (e) { ... }", "With return false", "They can't be caught"]),
            new("What do you pass to fetch to send JSON with POST?", "fetch", "method, a Content-Type header and a body built with JSON.stringify.", ["method: 'POST', headers Content-Type: application/json, body: JSON.stringify(data)", "Only the URL", "body: data without converting", "type: 'json'"]),
            new("Why does a heavy loop of a million iterations \"hang\" the page?", "Event Loop", "While the stack is busy, the Event Loop can handle neither clicks nor repaints.", ["The browser limits loops", "The loop deletes the DOM", "The call stack is busy and events wait", "A timer fires"]),
            new("What three states does a Promise have?", "Promise", "pending, fulfilled, rejected.", ["start, run, stop", "true, false, null", "open, closed, error", "pending, fulfilled, rejected"]),
        ],
        ["Тест: DOM и события"] =
        [
            new("What does document.querySelector('.card') return?", "DOM", "querySelector returns the first matching element (or null); querySelectorAll returns all.", ["Every element with the card class", "The first element with the card class", "The number of cards", "An array of strings"]),
            new("Why must user data never be inserted through innerHTML?", "DOM", "innerHTML parses HTML, so someone's <script> or onerror would run — that's XSS.", ["It's slow", "The text becomes invisible", "It can create an XSS vulnerability", "innerHTML doesn't work with strings"]),
            new("What does event.preventDefault() do in a submit handler?", "Events", "It cancels the browser's default action — here, reloading the page when the form is sent.", ["Stops the page reloading when the form is sent", "Deletes the form", "Stops all JavaScript", "Clears the form fields"]),
            new("What is the idea of event delegation?", "Events", "An event bubbles up to the parent, so one handler on the container serves all children, including ones added later.", ["Each button gets its own handler", "The handler runs twice", "The event is sent to the server", "One handler on a shared parent"]),
            new("How do you include a module file in the browser?", "Modules", "The type=\"module\" attribute turns on import/export in the browser.", ["<script src=\"app.js\" async>", "<script type=\"module\" src=\"app.js\">", "<link rel=\"module\" href=\"app.js\">", "<module src=\"app.js\">"]),
            new("How many default exports (export default) can one file have?", "Modules", "Only one default export per module; named exports — as many as you like.", ["One", "Two", "As many as you like", "None"]),
            new("Why is textContent safer than innerHTML?", "DOM", "textContent inserts text as is; HTML and scripts aren't parsed.", ["It inserts text without parsing HTML", "It's 100 times faster", "It supports CSS", "It isn't, they're the same"]),
            new("Which event fires on every character typed into a field?", "Events", "input fires on every change of the value; change fires after leaving the field.", ["change", "submit", "input", "load"]),
        ],
        ["Тест: TypeScript"] =
        [
            new("When does TypeScript find type errors?", "TypeScript", "Type checking happens at compile time and right in the editor — before the program runs.", ["Only while the program runs", "Before it runs: in the editor and at compile time", "Only on the server", "Never, the browser does it"]),
            new("What does ? mean in interface Student { email?: string }?", "Types", "The question mark makes the field optional: you may leave it out.", ["The field is required", "The field is read-only", "The field is optional", "The field may be a number"]),
            new("Which type allows only the values 'draft' | 'published'?", "Types", "A union of string literals allows only the listed strings.", ["type Status = 'draft' | 'published'", "type Status = string", "type Status = any", "type Status = object"]),
            new("Why avoid any?", "Types", "any switches type checking off: a mistake slips through until the program runs.", ["It's slow", "It can't be compiled", "It uses more memory", "It switches type checking off"]),
            new("What is the generic in function first<T>(items: T[]): T?", "Generics", "T is a type parameter: the function works with an array of any type and returns an element of the same type.", ["A special number type", "A type parameter filled in at the call", "A syntax error", "A type for classes"]),
            new("What does TypeScript compile to before running in the browser?", "TypeScript", "tsc turns TypeScript into plain JavaScript; the types are erased.", ["Bytecode", "Plain JavaScript", "WebAssembly", "Nothing, browsers understand TS"]),
            new("What is safer to use for a value of unknown type?", "Types", "unknown makes you check the type before use, while any switches checking off.", ["any", "object", "unknown", "never"]),
            new("What type does a variable get after let count = 5?", "Types", "TypeScript infers the type itself: number.", ["number", "any", "string", "unknown"]),
        ],
    };
}
