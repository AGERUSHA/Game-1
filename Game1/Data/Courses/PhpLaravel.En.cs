using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class PhpLaravel
{
    public static CourseText En => new(
        "PHP & Laravel", "Backend Development",
        "Build modern web applications with Laravel: routing, MVC, Eloquent ORM and REST APIs. From installation to a finished API with authentication.",
        ["Build web applications with Laravel", "Design an MVC architecture", "Work with the database through Eloquent", "Build REST APIs with Sanctum tokens"],
        [
            new("Module 1. Introduction to Laravel",
                L("Installation and project structure", """
                    Laravel is a PHP framework: a ready-made skeleton for a website where common tasks (routes, database, forms, sign-in) are already solved. You only write your application's own logic.

                    ## What to install
                    - **PHP 8.2+** — the language Laravel runs on.
                    - **Composer** — the PHP package manager (like npm for JavaScript).
                    - A database: SQLite is enough for learning, and it is built into PHP.

                    ## Create a project
                    ```bash
                    composer create-project laravel/laravel blog
                    cd blog
                    php artisan serve
                    ```
                    Open `http://localhost:8000` and you will see the Laravel welcome page.

                    ## The main folders
                    - `app/` — your code: models (`Models`) and controllers (`Http/Controllers`).
                    - `routes/web.php` — which addresses the site has.
                    - `resources/views/` — page templates.
                    - `database/migrations/` — the description of database tables.
                    - `.env` — settings: database name, passwords. This file never goes into git.

                    > Remember the rule: address → `routes`, logic → `app`, look → `resources/views`, tables → `database`.
                    """, "DKnn8TlJ4MA", "15:18"),
                L("Routing and controllers", """
                    A route answers the question: "Which code runs when the user opens this address?"

                    ## The simplest route
                    ```php
                    // routes/web.php
                    Route::get('/hello', function () {
                        return 'Hello, Laravel!';
                    });
                    ```
                    `get` is the HTTP method (open a page). Forms are sent with `post`, changes use `put`/`patch`, and deletion uses `delete`.

                    ## Parameters in the address
                    ```php
                    Route::get('/posts/{id}', function (int $id) {
                        return "Post number $id";
                    });
                    ```

                    ## Controller
                    When the logic grows, it moves into a controller class. Create one with:
                    ```bash
                    php artisan make:controller PostController
                    ```
                    ```php
                    class PostController extends Controller
                    {
                        public function index()
                        {
                            return view('posts.index');
                        }
                    }

                    // routes/web.php
                    Route::get('/posts', [PostController::class, 'index'])->name('posts.index');
                    ```
                    > Give routes names (`->name(...)`). Then you get a link with `route('posts.index')`, and it won't break when the address changes.

                    See every route of the project: `php artisan route:list`.
                    """, "RT0DZYYE3wc", "9:14"),
                L("Blade templates", """
                    Blade is Laravel's template engine. It is plain HTML with small inserts for data. Files are named `*.blade.php` and live in `resources/views`.

                    ## Printing data
                    ```php
                    // controller
                    return view('posts.show', ['title' => 'My first post']);
                    ```
                    ```blade
                    <h1>{{ $title }}</h1>
                    ```
                    `{{ }}` escapes the text automatically, so someone else's HTML or script won't run. This protects against XSS.

                    ## Conditions and loops
                    ```blade
                    @if ($posts->isEmpty())
                        <p>No posts yet</p>
                    @else
                        @foreach ($posts as $post)
                            <li>{{ $post->title }}</li>
                        @endforeach
                    @endif
                    ```

                    ## A shared layout
                    To avoid repeating the header and footer on every page, make a layout:
                    ```blade
                    {{-- resources/views/layouts/app.blade.php --}}
                    <html><body>
                        <header>My blog</header>
                        @yield('content')
                    </body></html>

                    {{-- resources/views/posts/index.blade.php --}}
                    @extends('layouts.app')
                    @section('content')
                        <h1>All posts</h1>
                    @endsection
                    ```
                    > Turn repeated pieces (a button, a card, an alert) into components: `<x-alert type="success" />`.
                    """, "H5R3vV38QiM", "10:55"),
                QuizEn("Quiz: Laravel basics")),

            new("Module 2. MVC architecture",
                L("Models, views, controllers", """
                    MVC is a way to put code on three "shelves" so it is easy to read and change.

                    ## A restaurant analogy
                    - **Controller (the waiter)** takes the order — the HTTP request — and decides what to do.
                    - **Model (the cook)** knows the recipes: fetches and saves data and checks the rules.
                    - **View (the plating)** is what the guest sees: the HTML page.

                    ## How a request flows
                    1. The user opens `/posts`.
                    2. The route calls `PostController@index`.
                    3. The controller asks the model: `Post::latest()->get()`.
                    4. The controller passes the data to the view: `view('posts.index', compact('posts'))`.
                    5. Blade builds the HTML and the browser shows it.

                    ```php
                    public function index()
                    {
                        $posts = Post::latest()->paginate(10);
                        return view('posts.index', compact('posts'));
                    }
                    ```
                    > Keep controllers "thin". If a method has grown past 50 lines, move the logic into the model or a separate service.
                    """, "HNTsM2ZmoFQ", "10:52"),
                L("Form validation", """
                    Never trust data from a form. A user may leave a field empty, make a mistake or send harmful data on purpose.

                    ## The quick way — in the controller
                    ```php
                    public function store(Request $request)
                    {
                        $data = $request->validate([
                            'title' => 'required|string|max:255',
                            'body'  => 'required|min:10',
                            'email' => 'nullable|email',
                        ]);

                        Post::create($data);
                        return redirect()->route('posts.index')->with('success', 'Post created');
                    }
                    ```
                    If validation fails, Laravel sends the user back to the form and keeps the values and the errors.

                    ## Showing errors in Blade
                    ```blade
                    <input name="title" value="{{ old('title') }}">
                    @error('title')
                        <div class="error">{{ $message }}</div>
                    @enderror
                    ```

                    ## The proper way — Form Request
                    ```bash
                    php artisan make:request StorePostRequest
                    ```
                    The rules move into a separate class and the controller gets cleaner: `public function store(StorePostRequest $request)`.

                    > Don't forget `@csrf` inside every POST form. Without it Laravel rejects the request with error 419.
                    """, "tROESL4trkQ", "13:50"),
                L("Cheat sheet: Artisan commands", """
                    Artisan is Laravel's command-line helper. Its commands save time: they create starter files and manage the database.

                    ## Create files
                    ```bash
                    php artisan make:model Post -mcr   # model + migration + resource controller
                    php artisan make:controller PostController
                    php artisan make:request StorePostRequest
                    php artisan make:seeder PostSeeder
                    ```

                    ## Database
                    ```bash
                    php artisan migrate                # apply new migrations
                    php artisan migrate:rollback       # undo the last batch
                    php artisan migrate:fresh --seed   # rebuild the database and fill it with data
                    ```

                    ## Useful every day
                    - `php artisan serve` — run the site locally.
                    - `php artisan route:list` — all routes.
                    - `php artisan tinker` — a console to try code: `Post::count()`.
                    - `php artisan optimize:clear` — clear the cache when "nothing changes".

                    > Flags can be combined: `-m` migration, `-c` controller, `-r` resource controller, `-f` factory.
                    """),
                QuizEn("Quiz: MVC and validation"),
                L("Practice: CRUD application", """
                    Build a "Notes" application: a list, creating, editing and deleting. Use a resource controller and validation.

                    ## What it must have
                    1. A `Note` model with `title` (up to 255 characters) and `body` (text) fields.
                    2. A resource route `Route::resource('notes', NoteController::class)`.
                    3. Pages: the list of notes, a create form, an edit form.
                    4. Validation: the title is required, the text has at least 10 characters.
                    5. After saving — the message "Note saved".

                    ## How to hand in
                    Zip the project without the `vendor` and `node_modules` folders (.zip) or put a repository link in the comment.

                    > Grading: everything works (50 points), validation with error messages (25), tidy code organised by MVC (25).
                    """)),

            new("Module 3. Databases and Eloquent ORM",
                L("Migrations and seeders", """
                    A migration is a file that describes a change to the database: create a table, add a column. It is like git for the database structure: everyone on the team gets the same tables.

                    ## Create a table
                    ```bash
                    php artisan make:migration create_posts_table
                    ```
                    ```php
                    public function up(): void
                    {
                        Schema::create('posts', function (Blueprint $table) {
                            $table->id();
                            $table->string('title');
                            $table->text('body');
                            $table->foreignId('user_id')->constrained()->cascadeOnDelete();
                            $table->timestamps();   // created_at and updated_at
                        });
                    }
                    ```
                    Run it with `php artisan migrate`. The `down()` method describes how to undo everything.

                    ## Seeders — test data
                    ```php
                    // database/seeders/DatabaseSeeder.php
                    public function run(): void
                    {
                        User::factory(5)->create();
                        Post::factory(20)->create();
                    }
                    ```
                    `php artisan db:seed` fills the database, so you don't have to type data by hand.

                    > Don't edit a migration that has already run on the server. Create a new one: `add_status_to_posts_table`.
                    """, "PgeP3vsWbTc", "9:13"),
                L("Eloquent: models and queries", """
                    Eloquent is Laravel's ORM. Every table is a model class and every row is an object. Instead of SQL you write readable PHP.

                    ## A model
                    ```php
                    class Post extends Model
                    {
                        protected $fillable = ['title', 'body', 'user_id'];
                    }
                    ```
                    `$fillable` lists the fields that may be mass-assigned. It is a safeguard: an attacker can't slip in, say, `is_admin`.

                    ## Main queries
                    ```php
                    Post::all();                                  // all records
                    Post::find(5);                                // by id
                    Post::where('published', true)
                        ->orderByDesc('created_at')
                        ->take(10)
                        ->get();                                  // with conditions
                    Post::create(['title' => 'Hello', 'body' => '...']);
                    $post->update(['title' => 'New title']);
                    $post->delete();
                    ```

                    ## What it looks like in SQL
                    `Post::where('published', true)->get()` becomes `SELECT * FROM posts WHERE published = 1`.

                    > `find()` returns `null` when the record doesn't exist. In controllers `findOrFail()` is handier: it shows the 404 page itself.
                    """, "0LCAS5WXnL4", "13:00"),
                L("Eloquent Relationships", """
                    Relationships describe how tables relate to each other. In Eloquent a relationship is just a method on the model.

                    ## One to many
                    A user has many posts; a post has one author.
                    ```php
                    class User extends Model
                    {
                        public function posts() { return $this->hasMany(Post::class); }
                    }

                    class Post extends Model
                    {
                        public function user() { return $this->belongsTo(User::class); }
                    }
                    ```
                    ```php
                    $user->posts;          // all of the user's posts
                    $post->user->name;     // the post author's name
                    ```

                    ## Many to many
                    A student is enrolled in many courses, and a course has many students. You need a pivot table `course_user`.
                    ```php
                    public function courses() { return $this->belongsToMany(Course::class); }
                    ```

                    ## The N+1 problem
                    ```php
                    $posts = Post::all();
                    foreach ($posts as $post) echo $post->user->name;  // 1 + N queries!
                    ```
                    The fix is eager loading: `Post::with('user')->get()`. That's only 2 queries.

                    > If a page with a list is slow, first check whether you forgot `with()`.
                    """, "9ETUz-cgXI4", "7:47"),
                L("SQL JOIN in practice", """
                    Eloquent hides SQL, but under the hood relationships are JOINs. You need to understand them to write reports and find slow queries.

                    ## Kinds of JOIN
                    - **INNER JOIN** — only rows that have a match in both tables.
                    - **LEFT JOIN** — every row of the left table, even without a match (then the right side is NULL).
                    - **RIGHT JOIN** — the same, the other way round. Rarely used.

                    ```sql
                    SELECT users.name, COUNT(posts.id) AS posts_count
                    FROM users
                    LEFT JOIN posts ON posts.user_id = users.id
                    GROUP BY users.name;
                    ```
                    This query also shows people with 0 posts. With INNER JOIN they would disappear.

                    ## The same in Laravel
                    ```php
                    DB::table('users')
                        ->leftJoin('posts', 'posts.user_id', '=', 'users.id')
                        ->select('users.name', DB::raw('COUNT(posts.id) as posts_count'))
                        ->groupBy('users.name')
                        ->get();

                    // or simpler with Eloquent:
                    User::withCount('posts')->get();
                    ```
                    > How to choose: "I need every record on the left, even empty ones" — LEFT JOIN; "only matches" — INNER JOIN.
                    """, "G3lJAxg1cy8", "5:04"),
                QuizEn("Quiz: Eloquent ORM")),

            new("Module 4. REST API and authentication",
                L("Designing a REST API", """
                    An API is a website for programs, not people. It returns data as JSON, and a mobile app or a frontend draws it themselves.

                    ## REST principles
                    - The address names a **resource** (a noun): `/api/posts`, `/api/posts/5`.
                    - The **HTTP method** sets the action: GET reads, POST creates, PUT/PATCH changes, DELETE deletes.
                    - The **status code** reports the result: 200, 201, 404, 422…

                    ## Five addresses for one resource
                    - `GET /api/posts` — list of posts
                    - `POST /api/posts` — create a post
                    - `GET /api/posts/5` — one post
                    - `PUT /api/posts/5` — change a post
                    - `DELETE /api/posts/5` — delete a post

                    ## In Laravel
                    ```php
                    // routes/api.php
                    Route::apiResource('posts', PostController::class);

                    // controller
                    public function show(Post $post)
                    {
                        return new PostResource($post);   // tidy JSON
                    }
                    ```
                    > Bad: `/api/getAllPosts`, `/api/deletePost?id=5`. Good: `GET /api/posts`, `DELETE /api/posts/5`.
                    """, "lsMQRaeKNDk", "9:12"),
                L("Laravel Sanctum", """
                    Sanctum is a Laravel package for token-based sign-in to an API. The user logs in, receives a token and then sends it with every request.

                    ## How it works
                    1. The client sends `POST /api/login` with an email and a password.
                    2. The server checks the password and issues a token.
                    3. The client adds the header `Authorization: Bearer <token>` to every next request.

                    ## Code
                    ```php
                    // issue a token
                    public function login(Request $request)
                    {
                        $user = User::where('email', $request->email)->first();
                        if (! $user || ! Hash::check($request->password, $user->password)) {
                            return response()->json(['message' => 'Wrong email or password'], 401);
                        }
                        return ['token' => $user->createToken('mobile')->plainTextToken];
                    }

                    // protect routes
                    Route::middleware('auth:sanctum')->group(function () {
                        Route::apiResource('posts', PostController::class)->except(['index', 'show']);
                    });
                    ```
                    Inside protected routes the current user is available as `$request->user()`.

                    > Signing out means deleting the token: `$request->user()->currentAccessToken()->delete()`.
                    """, "iXrfSFEXd-M", "5:30"),
                L("HTTP status codes and API errors", """
                    The status code is the first thing an API client looks at. It tells what happened before the text is even read.

                    ## Codes you need to know
                    - **200 OK** — all good, the data is in the response.
                    - **201 Created** — a record was created (the answer to POST).
                    - **204 No Content** — success, nothing to return (the answer to DELETE).
                    - **401 Unauthorized** — not signed in: no token or a wrong one.
                    - **403 Forbidden** — signed in, but not allowed.
                    - **404 Not Found** — no such record.
                    - **422 Unprocessable Entity** — validation errors.
                    - **500 Server Error** — a bug in your code.

                    ## How Laravel answers a validation error
                    ```json
                    {
                      "message": "The title field is required.",
                      "errors": {
                        "title": ["The title field is required."]
                      }
                    }
                    ```
                    > An easy way to remember: 2xx — success, 4xx — the client made a mistake, 5xx — the server did.
                    """),
                QuizEn("Quiz: REST API"),
                L("Final project", """
                    Build a REST API for a blog with Sanctum authentication.

                    ## Requirements
                    1. Registration and sign-in: `POST /api/register`, `POST /api/login` return a token.
                    2. Posts: `GET /api/posts` (paginated), `GET /api/posts/{id}` — open to everyone.
                    3. Creating, editing and deleting a post — signed-in users only, and only their own posts (Policy).
                    4. Comments on a post: `POST /api/posts/{id}/comments`.
                    5. Input validation and correct status codes (201, 401, 403, 404, 422).
                    6. Responses built with API Resources.

                    ## What to hand in
                    The project archive (.zip without `vendor`) and a Postman collection or a README with sample requests.

                    > Grading: working endpoints (40), authentication and permissions (25), validation and status codes (20), clean code (15).
                    """)),
        ],
        [
            M("MVC architecture in plain words", """
                A short video on why code is split into a model, a view and a controller.

                Picture a restaurant. The waiter (controller) takes the order, the cook (model) prepares the dish from a recipe, and the plate (view) is what the guest sees.

                Change the plate and the recipe stays the same. MVC works the same way: the design changes without rewriting the logic.
                """, "DUg2SWWK18I", "4:13"),
            M("Eloquent Relationships: the complete guide", """
                A detailed look at the many-to-many relationship (belongsToMany): the pivot table, extra columns on it, and the `attach`, `detach` and `sync` methods.

                Watch it after the "Eloquent Relationships" lesson, once you're comfortable with hasMany and belongsTo.
                """, "x1UCiE0hZiw", "14:30"),
            M("Introduction to REST APIs", """
                The HTTP methods in depth: how GET, POST, PUT, PATCH and DELETE differ and when to use each.

                ## Remember
                - GET only reads and changes nothing.
                - POST creates a new record.
                - PUT/PATCH changes an existing one.
                - DELETE deletes.
                """, "KF-3jtGH6Yk", "11:19"),
            M("Laravel cheat sheet", """
                ## Routes
                ```php
                Route::get('/posts', [PostController::class, 'index']);
                Route::resource('posts', PostController::class);    // 7 CRUD routes
                Route::apiResource('posts', PostController::class); // 5 routes for an API
                ```

                ## Eloquent
                ```php
                Post::with('user')->where('published', true)->latest()->paginate(10);
                Post::findOrFail($id);
                User::withCount('posts')->get();
                ```

                ## Blade
                ```blade
                {{ $var }}   @if  @foreach  @csrf  @error('field')  @extends  @section  @yield
                ```

                ## Artisan
                ```bash
                php artisan make:model Post -mcr
                php artisan migrate:fresh --seed
                php artisan route:list
                ```
                """, meta: "5 min read"),
        ]);
}
