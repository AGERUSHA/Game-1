using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class PhpLaravel
{
    public static CourseText Kk => new(
        "PHP & Laravel", "Backend әзірлеу",
        "Laravel-де заманауи веб-қосымшалар жасаңыз: маршруттау, MVC, Eloquent ORM және REST API. Орнатудан бастап авторизациясы бар дайын API-ге дейін.",
        ["Laravel-де веб-қосымшалар жасау", "MVC архитектурасын жобалау", "Деректер базасымен Eloquent арқылы жұмыс істеу", "Sanctum токендері бар REST API әзірлеу"],
        [
            new("1-модуль. Laravel-ге кіріспе",
                L("Орнату және жоба құрылымы", """
                    Laravel — PHP фреймворкі: сайттың дайын «қаңқасы», онда типтік міндеттер (маршруттар, деректер базасы, формалар, кіру) әлдеқашан шешілген. Сіз тек қосымшаңыздың өз логикасын жазасыз.

                    ## Не орнату керек
                    - **PHP 8.2+** — Laravel жұмыс істейтін тіл.
                    - **Composer** — PHP пакеттер менеджері (JavaScript үшін npm сияқты).
                    - Деректер базасы: оқу үшін SQLite жеткілікті, ол PHP-ге кіріктірілген.

                    ## Жоба жасаймыз
                    ```bash
                    composer create-project laravel/laravel blog
                    cd blog
                    php artisan serve
                    ```
                    `http://localhost:8000` ашыңыз — Laravel-дің бастапқы бетін көресіз.

                    ## Негізгі папкалар
                    - `app/` — сіздің кодыңыз: модельдер (`Models`) және контроллерлер (`Http/Controllers`).
                    - `routes/web.php` — сайтта қандай мекенжайлар бар.
                    - `resources/views/` — бет үлгілері.
                    - `database/migrations/` — деректер базасы кестелерінің сипаттамасы.
                    - `.env` — баптаулар: база атауы, құпиясөздер. Бұл файл git-ке салынбайды.

                    > Ережені есте сақтаңыз: мекенжай → `routes`, логика → `app`, сыртқы түр → `resources/views`, кестелер → `database`.
                    """, "0NCSHDFvl60", "1:13:40"),
                L("Маршруттау және контроллерлер", """
                    Маршрут (route) мына сұраққа жауап береді: «Пайдаланушы осы мекенжайды ашқанда қандай код орындалады?»

                    ## Ең қарапайым маршрут
                    ```php
                    // routes/web.php
                    Route::get('/hello', function () {
                        return 'Сәлем, Laravel!';
                    });
                    ```
                    `get` — HTTP әдісі (бетті ашу). Формаларды жіберу үшін `post`, өзгерту үшін `put`/`patch`, жою үшін `delete` қолданылады.

                    ## Мекенжайдағы параметрлер
                    ```php
                    Route::get('/posts/{id}', function (int $id) {
                        return "Пост нөмірі $id";
                    });
                    ```

                    ## Контроллер
                    Логика көбейгенде, оны контроллер класына шығарады. Оны мына командамен жасаймыз:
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
                    > Маршруттарға ат беріңіз (`->name(...)`). Сонда сілтемені `route('posts.index')` арқылы аласыз, мекенжай өзгерсе де ол бұзылмайды.

                    Жобаның барлық маршруттарын көру: `php artisan route:list`.
                    """, "eKPUn-5W8Tg", "54:41"),
                L("Blade үлгілері", """
                    Blade — Laravel-дің шаблонизаторы. Бұл деректерге арналған шағын қосымшалары бар кәдімгі HTML. Файлдар `*.blade.php` деп аталады және `resources/views` ішінде жатады.

                    ## Деректерді шығару
                    ```php
                    // контроллер
                    return view('posts.show', ['title' => 'Менің алғашқы постым']);
                    ```
                    ```blade
                    <h1>{{ $title }}</h1>
                    ```
                    `{{ }}` мәтінді автоматты түрде экрандайды, сондықтан бөтен HTML немесе скрипт орындалмайды. Бұл XSS-тен қорғау.

                    ## Шарттар мен циклдер
                    ```blade
                    @if ($posts->isEmpty())
                        <p>Әзірге пост жоқ</p>
                    @else
                        @foreach ($posts as $post)
                            <li>{{ $post->title }}</li>
                        @endforeach
                    @endif
                    ```

                    ## Ортақ макет
                    Әр бетте тақырып пен төменгі бөлікті қайталамау үшін макет жасайды:
                    ```blade
                    {{-- resources/views/layouts/app.blade.php --}}
                    <html><body>
                        <header>Менің блогым</header>
                        @yield('content')
                    </body></html>

                    {{-- resources/views/posts/index.blade.php --}}
                    @extends('layouts.app')
                    @section('content')
                        <h1>Барлық посттар</h1>
                    @endsection
                    ```
                    > Қайталанатын бөліктерді (батырма, карточка, хабарлама) компонент етіп жасаңыз: `<x-alert type="success" />`.
                    """, "S1aIMKXWe9o", "1:00:21"),
                QuizKk("Тест: Laravel негіздері")),

            new("2-модуль. MVC архитектурасы",
                L("Модельдер, көріністер, контроллерлер", """
                    MVC — кодты оқу және өзгерту оңай болуы үшін үш «сөреге» бөлу тәсілі.

                    ## Мейрамхана мысалы
                    - **Controller (даяшы)** тапсырысты — HTTP сұрауды — қабылдап, не істеу керегін шешеді.
                    - **Model (аспаз)** рецептерді біледі: деректерді алады және сақтайды, ережелерді тексереді.
                    - **View (ұсыну)** — қонақ көретін нәрсе: HTML беті.

                    ## Сұрау қалай өтеді
                    1. Пайдаланушы `/posts` ашады.
                    2. Маршрут `PostController@index` шақырады.
                    3. Контроллер модельден сұрайды: `Post::latest()->get()`.
                    4. Контроллер деректерді көрініске береді: `view('posts.index', compact('posts'))`.
                    5. Blade HTML жинайды, браузер оны көрсетеді.

                    ```php
                    public function index()
                    {
                        $posts = Post::latest()->paginate(10);
                        return view('posts.index', compact('posts'));
                    }
                    ```
                    > Контроллерлерді «жіңішке» ұстаңыз. Әдіс 50 жолдан асып кетсе, логиканы модельге немесе бөлек сервиске шығарған жөн.
                    """, "oghf3RuD5pU", "18:19"),
                L("Формаларды валидациялау", """
                    Формадан келген деректерге ешқашан сенбеңіз. Пайдаланушы өрісті бос қалдыруы, қателесуі немесе әдейі зиянды деректер жіберуі мүмкін.

                    ## Жылдам тәсіл — контроллерде
                    ```php
                    public function store(Request $request)
                    {
                        $data = $request->validate([
                            'title' => 'required|string|max:255',
                            'body'  => 'required|min:10',
                            'email' => 'nullable|email',
                        ]);

                        Post::create($data);
                        return redirect()->route('posts.index')->with('success', 'Пост жасалды');
                    }
                    ```
                    Тексеруден өтпесе, Laravel пайдаланушыны формаға өзі қайтарады және енгізілген мәндер мен қателерді сақтайды.

                    ## Blade-те қателерді көрсету
                    ```blade
                    <input name="title" value="{{ old('title') }}">
                    @error('title')
                        <div class="error">{{ $message }}</div>
                    @enderror
                    ```

                    ## Дұрыс тәсіл — Form Request
                    ```bash
                    php artisan make:request StorePostRequest
                    ```
                    Ережелер бөлек класқа көшеді, ал контроллер таза болады: `public function store(StorePostRequest $request)`.

                    > POST әдісі бар әр форманың ішінде `@csrf` ұмытпаңыз. Онсыз Laravel сұрауды 419 қатесімен қабылдамайды.
                    """, "S1aIMKXWe9o", "1:00:21"),
                L("Шпаргалка: Artisan командалары", """
                    Artisan — Laravel-дің консольдық көмекшісі. Командалар уақытты үнемдейді: дайындама файлдар жасайды және базаны басқарады.

                    ## Файлдар жасау
                    ```bash
                    php artisan make:model Post -mcr   # модель + миграция + ресурстық контроллер
                    php artisan make:controller PostController
                    php artisan make:request StorePostRequest
                    php artisan make:seeder PostSeeder
                    ```

                    ## Деректер базасы
                    ```bash
                    php artisan migrate                # жаңа миграцияларды қолдану
                    php artisan migrate:rollback       # соңғы топты болдырмау
                    php artisan migrate:fresh --seed   # базаны қайта құрып, деректермен толтыру
                    ```

                    ## Күнде пайдалы
                    - `php artisan serve` — сайтты жергілікті іске қосу.
                    - `php artisan route:list` — барлық маршруттар.
                    - `php artisan tinker` — кодты сынап көретін консоль: `Post::count()`.
                    - `php artisan optimize:clear` — «ештеңе өзгермесе», кэшті тазалау.

                    > Жалаушаларды біріктіруге болады: `-m` — миграция, `-c` — контроллер, `-r` — ресурстық контроллер, `-f` — фабрика.
                    """),
                QuizKk("Тест: MVC және валидация"),
                L("Практика: CRUD-қосымша", """
                    «Жазбалар» қосымшасын жасаңыз: тізім, жасау, өңдеу және жою. Ресурстық контроллер мен валидацияны қолданыңыз.

                    ## Не болуы керек
                    1. `title` (255 таңбаға дейін) және `body` (мәтін) өрістері бар `Note` моделі.
                    2. Ресурстық маршрут `Route::resource('notes', NoteController::class)`.
                    3. Беттер: жазбалар тізімі, жасау формасы, өңдеу формасы.
                    4. Валидация: тақырып міндетті, мәтін кемінде 10 таңба.
                    5. Сақтағаннан кейін — «Жазба сақталды» хабарламасы.

                    ## Қалай тапсыру керек
                    Жобаны `vendor` және `node_modules` папкаларынсыз архивтеңіз (.zip) немесе түсініктемеде репозиторийге сілтеме қалдырыңыз.

                    > Бағалау: бәрі жұмыс істейді (50 балл), қателерді шығаратын валидация бар (25), код ұқыпты және MVC бойынша бөлінген (25).
                    """)),

            new("3-модуль. Деректер базасы және Eloquent ORM",
                L("Миграциялар және сидерлер", """
                    Миграция — деректер базасының өзгерісін сипаттайтын файл: кесте жасау, баған қосу. Бұл база құрылымына арналған git сияқты: командада бәрі бірдей кестелер алады.

                    ## Кесте жасаймыз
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
                            $table->timestamps();   // created_at және updated_at
                        });
                    }
                    ```
                    Іске қосу: `php artisan migrate`. `down()` әдісі барлығын қалай кері қайтаруды сипаттайды.

                    ## Сидерлер — тестілік деректер
                    ```php
                    // database/seeders/DatabaseSeeder.php
                    public function run(): void
                    {
                        User::factory(5)->create();
                        Post::factory(20)->create();
                    }
                    ```
                    `php artisan db:seed` базаны толтырады, деректерді қолмен енгізудің қажеті болмайды.

                    > Серверде қолданылған миграцияны өңдемеңіз. Жаңасын жасаңыз: `add_status_to_posts_table`.
                    """, "DAQPotoedCs", "49:32"),
                L("Eloquent: модельдер және сұраулар", """
                    Eloquent — Laravel-дің ORM-і. Әр кесте — модель класы, әр жол — объект. SQL орнына түсінікті PHP жазасыз.

                    ## Модель
                    ```php
                    class Post extends Model
                    {
                        protected $fillable = ['title', 'body', 'user_id'];
                    }
                    ```
                    `$fillable` — жаппай толтыруға болатын өрістер тізімі. Бұл қорғаныс: шабуылдаушы, мысалы, `is_admin` өрісін жіберіп жібере алмайды.

                    ## Негізгі сұраулар
                    ```php
                    Post::all();                                  // барлық жазбалар
                    Post::find(5);                                // id бойынша
                    Post::where('published', true)
                        ->orderByDesc('created_at')
                        ->take(10)
                        ->get();                                  // шарттармен
                    Post::create(['title' => 'Сәлем', 'body' => '...']);
                    $post->update(['title' => 'Жаңа тақырып']);
                    $post->delete();
                    ```

                    ## SQL-де бұл қалай көрінеді
                    `Post::where('published', true)->get()` мынаған айналады: `SELECT * FROM posts WHERE published = 1`.

                    > Жазба болмаса, `find()` `null` қайтарады. Контроллерлерде `findOrFail()` ыңғайлырақ: ол 404 бетін өзі көрсетеді.
                    """, "DAQPotoedCs", "49:32"),
                L("Eloquent Relationships", """
                    Байланыстар кестелердің бір-біріне қатысын сипаттайды. Eloquent-те байланыс — жай ғана модельдің әдісі.

                    ## Бір-көпке
                    Пайдаланушының көп посты бар, посттың бір авторы бар.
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
                    $user->posts;          // пайдаланушының барлық посттары
                    $post->user->name;     // пост авторының аты
                    ```

                    ## Көп-көпке
                    Студент көп курсқа жазылған, курста көп студент бар. `course_user` аралық кестесі керек.
                    ```php
                    public function courses() { return $this->belongsToMany(Course::class); }
                    ```

                    ## N+1 мәселесі
                    ```php
                    $posts = Post::all();
                    foreach ($posts as $post) echo $post->user->name;  // 1 + N сұрау!
                    ```
                    Шешімі — алдын ала жүктеу: `Post::with('user')->get()`. Барлығы 2 сұрау болады.

                    > Тізімі бар бет баяу жұмыс істесе, алдымен `with()` ұмытылмағанын тексеріңіз.
                    """, "WUXZxiCbpfA", "1:07:38"),
                L("SQL JOIN тәжірибеде", """
                    Eloquent SQL-ді жасырады, бірақ байланыстардың астында JOIN жатыр. Есептер жазу және баяу сұрауларды табу үшін оны түсіну керек.

                    ## JOIN түрлері
                    - **INNER JOIN** — тек екі кестеде де жұбы бар жолдар.
                    - **LEFT JOIN** — сол жақ кестенің барлық жолдары, жұбы болмаса да (онда оң жақта NULL болады).
                    - **RIGHT JOIN** — дәл солай, бірақ керісінше. Сирек қолданылады.

                    ```sql
                    SELECT users.name, COUNT(posts.id) AS posts_count
                    FROM users
                    LEFT JOIN posts ON posts.user_id = users.id
                    GROUP BY users.name;
                    ```
                    Бұл сұрау посты 0 болғандарды да көрсетеді. INNER JOIN-мен олар жоғалып кетер еді.

                    ## Laravel-де дәл осылай
                    ```php
                    DB::table('users')
                        ->leftJoin('posts', 'posts.user_id', '=', 'users.id')
                        ->select('users.name', DB::raw('COUNT(posts.id) as posts_count'))
                        ->groupBy('users.name')
                        ->get();

                    // немесе Eloquent арқылы қарапайымырақ:
                    User::withCount('posts')->get();
                    ```
                    > Таңдау ережесі: «сол жақтағы барлық жазба керек, бос болса да» — LEFT JOIN, «тек сәйкестіктер» — INNER JOIN.
                    """, "7qhBfn3UM_U", "7:54"),
                QuizKk("Тест: Eloquent ORM")),

            new("4-модуль. REST API және аутентификация",
                L("REST API жобалау", """
                    API — адамдарға емес, бағдарламаларға арналған сайт. Ол деректерді JSON түрінде береді, ал мобильді қосымша немесе фронтенд оларды өзі салады.

                    ## REST принциптері
                    - Мекенжай **ресурсты** білдіреді (зат есім): `/api/posts`, `/api/posts/5`.
                    - Әрекетті **HTTP әдісі** анықтайды: GET — алу, POST — жасау, PUT/PATCH — өзгерту, DELETE — жою.
                    - Нәтижені **жауап коды** хабарлайды: 200, 201, 404, 422…

                    ## Бір ресурсқа бес мекенжай
                    - `GET /api/posts` — посттар тізімі
                    - `POST /api/posts` — пост жасау
                    - `GET /api/posts/5` — бір пост
                    - `PUT /api/posts/5` — постты өзгерту
                    - `DELETE /api/posts/5` — постты жою

                    ## Laravel-де
                    ```php
                    // routes/api.php
                    Route::apiResource('posts', PostController::class);

                    // контроллер
                    public function show(Post $post)
                    {
                        return new PostResource($post);   // ұқыпты JSON
                    }
                    ```
                    > Нашар: `/api/getAllPosts`, `/api/deletePost?id=5`. Жақсы: `GET /api/posts`, `DELETE /api/posts/5`.
                    """, "yPPzMo826vs", "54:18"),
                L("Laravel Sanctum", """
                    Sanctum — API-ге токен арқылы кіруге арналған Laravel пакеті. Пайдаланушы жүйеге кіреді, токен алады және оны әр сұраумен жібереді.

                    ## Бұл қалай жұмыс істейді
                    1. Клиент email мен құпиясөз арқылы `POST /api/login` жібереді.
                    2. Сервер құпиясөзді тексеріп, токен береді.
                    3. Клиент келесі барлық сұрауларға `Authorization: Bearer <токен>` тақырыбын қосады.

                    ## Код
                    ```php
                    // токен береміз
                    public function login(Request $request)
                    {
                        $user = User::where('email', $request->email)->first();
                        if (! $user || ! Hash::check($request->password, $user->password)) {
                            return response()->json(['message' => 'Логин немесе құпиясөз қате'], 401);
                        }
                        return ['token' => $user->createToken('mobile')->plainTextToken];
                    }

                    // маршруттарды қорғаймыз
                    Route::middleware('auth:sanctum')->group(function () {
                        Route::apiResource('posts', PostController::class)->except(['index', 'show']);
                    });
                    ```
                    Қорғалған маршруттардың ішінде ағымдағы пайдаланушы `$request->user()` ретінде қолжетімді.

                    > Аккаунттан шығу — токенді жою: `$request->user()->currentAccessToken()->delete()`.
                    """),
                L("HTTP жауап кодтары және API қателері", """
                    Жауап коды — API клиенті бірінші қарайтын нәрсе. Мәтінді оқымай-ақ не болғанын соған қарап түсінеді.

                    ## Білу керек кодтар
                    - **200 OK** — бәрі жақсы, деректер жауапта.
                    - **201 Created** — жазба жасалды (POST-қа жауап).
                    - **204 No Content** — сәтті, бірақ қайтаратын ештеңе жоқ (DELETE-ке жауап).
                    - **401 Unauthorized** — кірмеген: токен жоқ немесе қате.
                    - **403 Forbidden** — кірген, бірақ құқық жетпейді.
                    - **404 Not Found** — мұндай жазба жоқ.
                    - **422 Unprocessable Entity** — валидация қателері.
                    - **500 Server Error** — кодыңыздағы қате.

                    ## Laravel валидация қатесіне қалай жауап береді
                    ```json
                    {
                      "message": "The title field is required.",
                      "errors": {
                        "title": ["The title field is required."]
                      }
                    }
                    ```
                    > Есте сақтаудың оңай жолы: 2xx — сәтті, 4xx — клиент қателесті, 5xx — сервер қателесті.
                    """),
                QuizKk("Тест: REST API"),
                L("Қорытынды жоба", """
                    Sanctum арқылы авторизациясы бар блогқа REST API жасаңыз.

                    ## Талаптар
                    1. Тіркелу және кіру: `POST /api/register`, `POST /api/login` токен қайтарады.
                    2. Посттар: `GET /api/posts` (беттеумен), `GET /api/posts/{id}` — барлығына қолжетімді.
                    3. Постты жасау, өзгерту және жою — тек кірген пайдаланушыларға және тек өз посттарына (Policy).
                    4. Постқа пікірлер: `POST /api/posts/{id}/comments`.
                    5. Кіріс деректерді валидациялау және дұрыс жауап кодтары (201, 401, 403, 404, 422).
                    6. Жауаптар API Resources арқылы ресімделген.

                    ## Не тапсыру керек
                    Жоба архиві (`vendor`-сыз .zip) және Postman коллекциясы немесе сұрау мысалдары бар README файлы.

                    > Бағалау: жұмыс істейтін эндпоинттар (40), авторизация және құқықтар (25), валидация және жауап кодтары (20), кодтың тазалығы (15).
                    """)),
        ],
        [
            M("MVC архитектурасы қарапайым тілмен", """
                Кодты не үшін модельге, көрініске және контроллерге бөлетіні туралы қысқа бейне.

                Мейрамхананы елестетіңіз. Даяшы (контроллер) тапсырысты қабылдайды, аспаз (модель) рецепт бойынша тағам дайындайды, ал ұсынылған табақ (көрініс) — қонақ көретін нәрсе.

                Табақты ауыстырсаңыз, рецепт өзгермейді. MVC-де де солай: дизайн логиканы қайта жазбай өзгереді.
                """),
            M("Eloquent Relationships: толық нұсқаулық", """
                «Көп-көпке» байланысының (belongsToMany) толық талдауы: аралық кесте, ондағы қосымша өрістер, `attach`, `detach` және `sync` әдістері.

                hasMany және belongsTo меңгергеннен кейін, «Eloquent Relationships» сабағынан соң қараңыз.
                """, "WUXZxiCbpfA", "1:07:39"),
            M("REST API-ге кіріспе", """
                HTTP-дің барлық әдістері: GET, POST, PUT, PATCH және DELETE немен ерекшеленеді және қайсысын қашан қолдану керек.

                ## Есте сақтаңыз
                - GET — тек оқиды, ештеңені өзгертпейді.
                - POST — жаңа жазба жасайды.
                - PUT/PATCH — барын өзгертеді.
                - DELETE — жояды.
                """),
            M("Laravel бойынша шпаргалка", """
                ## Маршруттар
                ```php
                Route::get('/posts', [PostController::class, 'index']);
                Route::resource('posts', PostController::class);    // 7 CRUD маршрут
                Route::apiResource('posts', PostController::class); // API үшін 5 маршрут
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
                """, meta: "5 мин оқу"),
        ]);
}
