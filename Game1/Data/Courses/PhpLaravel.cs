using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class PhpLaravel
{
    public static CourseDef Course => new(
        "PHP & Laravel", "Backend Development", "Программирование", "Айгерим Нурланова", "violet", "server", "Средний", 32,
        "Создавайте современные веб-приложения на Laravel: маршрутизация, MVC, Eloquent ORM и REST API. От установки до готового API с авторизацией.",
        ["Создавать веб-приложения на Laravel", "Проектировать архитектуру MVC", "Работать с базой данных через Eloquent", "Разрабатывать REST API с токенами Sanctum"],
        [
            new("Модуль 1. Введение в Laravel",
                Video("Установка и структура проекта", "BUiZDl3cokQ", "11:45", """
                    Laravel — PHP-фреймворк: готовый «скелет» сайта, где уже решены типовые задачи (маршруты, база данных, формы, вход). Вы пишете только логику своего приложения.

                    ## Что нужно установить
                    - **PHP 8.2+** — язык, на котором работает Laravel.
                    - **Composer** — менеджер пакетов PHP (как npm для JavaScript).
                    - Базу данных: для учёбы хватит SQLite, она уже встроена в PHP.

                    ## Создаём проект
                    ```bash
                    composer create-project laravel/laravel blog
                    cd blog
                    php artisan serve
                    ```
                    Откройте `http://localhost:8000` — вы увидите стартовую страницу Laravel.

                    ## Главные папки
                    - `app/` — ваш код: модели (`Models`) и контроллеры (`Http/Controllers`).
                    - `routes/web.php` — какие адреса есть на сайте.
                    - `resources/views/` — шаблоны страниц.
                    - `database/migrations/` — описание таблиц базы данных.
                    - `.env` — настройки: имя базы, пароли. Этот файл не кладут в git.

                    > Запомните правило: адрес → `routes`, логика → `app`, внешний вид → `resources/views`, таблицы → `database`.
                    """),
                Video("Маршрутизация и контроллеры", "eYyAkGQ02nQ", "6:24", """
                    Маршрут (route) отвечает на вопрос: «Какой код выполнить, когда пользователь открыл этот адрес?»

                    ## Простейший маршрут
                    ```php
                    // routes/web.php
                    Route::get('/hello', function () {
                        return 'Привет, Laravel!';
                    });
                    ```
                    `get` — метод HTTP (открыть страницу). Для отправки форм используют `post`, для изменения — `put`/`patch`, для удаления — `delete`.

                    ## Параметры в адресе
                    ```php
                    Route::get('/posts/{id}', function (int $id) {
                        return "Пост номер $id";
                    });
                    ```

                    ## Контроллер
                    Когда логики становится много, её выносят в класс-контроллер. Создаём его командой:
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
                    > Давайте маршрутам имена (`->name(...)`). Тогда ссылку можно получить через `route('posts.index')`, и она не сломается, если адрес поменяется.

                    Посмотреть все маршруты проекта: `php artisan route:list`.
                    """),
                Video("Шаблоны Blade", "TjqkNXExvNE", "30:26", """
                    Blade — шаблонизатор Laravel. Это обычный HTML с небольшими вставками для данных. Файлы называются `*.blade.php` и лежат в `resources/views`.

                    ## Вывод данных
                    ```php
                    // контроллер
                    return view('posts.show', ['title' => 'Мой первый пост']);
                    ```
                    ```blade
                    <h1>{{ $title }}</h1>
                    ```
                    `{{ }}` автоматически экранирует текст, поэтому чужой HTML или скрипт не выполнится. Это защита от XSS.

                    ## Условия и циклы
                    ```blade
                    @if ($posts->isEmpty())
                        <p>Постов пока нет</p>
                    @else
                        @foreach ($posts as $post)
                            <li>{{ $post->title }}</li>
                        @endforeach
                    @endif
                    ```

                    ## Общий макет
                    Чтобы не повторять шапку и подвал на каждой странице, делают макет:
                    ```blade
                    {{-- resources/views/layouts/app.blade.php --}}
                    <html><body>
                        <header>Мой блог</header>
                        @yield('content')
                    </body></html>

                    {{-- resources/views/posts/index.blade.php --}}
                    @extends('layouts.app')
                    @section('content')
                        <h1>Все посты</h1>
                    @endsection
                    ```
                    > Повторяющиеся куски (кнопка, карточка, уведомление) оформляйте компонентами: `<x-alert type="success" />`.
                    """),
                Test("Тест: основы Laravel")),

            new("Модуль 2. Архитектура MVC",
                Video("Модели, представления, контроллеры", "5_0GnDfaZbI", "13:39", """
                    MVC — способ разложить код по трём «полкам», чтобы его было легко читать и менять.

                    ## Аналогия с рестораном
                    - **Controller (официант)** принимает заказ — HTTP-запрос — и решает, что делать.
                    - **Model (повар)** знает рецепты: достаёт и сохраняет данные, проверяет правила.
                    - **View (подача)** — то, что видит гость: HTML-страница.

                    ## Как проходит запрос
                    1. Пользователь открывает `/posts`.
                    2. Маршрут вызывает `PostController@index`.
                    3. Контроллер просит модель: `Post::latest()->get()`.
                    4. Контроллер передаёт данные в представление: `view('posts.index', compact('posts'))`.
                    5. Blade собирает HTML, и браузер его показывает.

                    ```php
                    public function index()
                    {
                        $posts = Post::latest()->paginate(10);
                        return view('posts.index', compact('posts'));
                    }
                    ```
                    > Держите контроллеры «тонкими». Если метод разросся до 50+ строк, логику стоит вынести в модель или отдельный сервис.
                    """),
                Video("Валидация форм", "knZtHamb67Q", "9:54", """
                    Никогда не доверяйте данным из формы. Пользователь может оставить поле пустым, ошибиться или прислать вредные данные специально.

                    ## Быстрый способ — в контроллере
                    ```php
                    public function store(Request $request)
                    {
                        $data = $request->validate([
                            'title' => 'required|string|max:255',
                            'body'  => 'required|min:10',
                            'email' => 'nullable|email',
                        ]);

                        Post::create($data);
                        return redirect()->route('posts.index')->with('success', 'Пост создан');
                    }
                    ```
                    Если проверка не прошла, Laravel сам вернёт пользователя на форму и сохранит введённые значения и ошибки.

                    ## Показываем ошибки в Blade
                    ```blade
                    <input name="title" value="{{ old('title') }}">
                    @error('title')
                        <div class="error">{{ $message }}</div>
                    @enderror
                    ```

                    ## Правильный способ — Form Request
                    ```bash
                    php artisan make:request StorePostRequest
                    ```
                    Правила переезжают в отдельный класс, а контроллер становится чище: `public function store(StorePostRequest $request)`.

                    > Не забывайте `@csrf` внутри каждой формы с методом POST. Без него Laravel отклонит запрос с ошибкой 419.
                    """),
                Article("Шпаргалка: команды Artisan", "7 мин", """
                    Artisan — консольный помощник Laravel. Команды экономят время: создают файлы-заготовки и управляют базой.

                    ## Создать файлы
                    ```bash
                    php artisan make:model Post -mcr   # модель + миграция + ресурсный контроллер
                    php artisan make:controller PostController
                    php artisan make:request StorePostRequest
                    php artisan make:seeder PostSeeder
                    ```

                    ## База данных
                    ```bash
                    php artisan migrate                # применить новые миграции
                    php artisan migrate:rollback       # отменить последнюю партию
                    php artisan migrate:fresh --seed   # пересоздать базу и заполнить данными
                    ```

                    ## Полезное каждый день
                    - `php artisan serve` — запустить сайт локально.
                    - `php artisan route:list` — все маршруты.
                    - `php artisan tinker` — консоль, где можно попробовать код: `Post::count()`.
                    - `php artisan optimize:clear` — очистить кэш, если «ничего не меняется».

                    > Флаги можно комбинировать: `-m` — миграция, `-c` — контроллер, `-r` — ресурсный контроллер, `-f` — фабрика.
                    """),
                Test("Тест: MVC и валидация"),
                Assignment("Практика: CRUD-приложение", "1 ч", """
                    Сделайте приложение «Заметки»: список, создание, редактирование и удаление. Используйте ресурсный контроллер и валидацию.

                    ## Что должно быть
                    1. Модель `Note` с полями `title` (до 255 символов) и `body` (текст).
                    2. Ресурсный маршрут `Route::resource('notes', NoteController::class)`.
                    3. Страницы: список заметок, форма создания, форма редактирования.
                    4. Валидация: заголовок обязателен, текст — минимум 10 символов.
                    5. После сохранения — сообщение «Заметка сохранена».

                    ## Как сдать
                    Заархивируйте проект без папок `vendor` и `node_modules` (.zip) или приложите ссылку на репозиторий в комментарии.

                    > Критерии оценки: всё работает (50 баллов), есть валидация с выводом ошибок (25), код аккуратный и разложен по MVC (25).
                    """)),

            new("Модуль 3. Базы данных и Eloquent ORM",
                Video("Миграции и сидеры", "yUd8mAE6UuM", "18:50", """
                    Миграция — это файл, который описывает изменение базы данных: создать таблицу, добавить столбец. Это как git, только для структуры базы: все в команде получают одинаковые таблицы.

                    ## Создаём таблицу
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
                            $table->timestamps();   // created_at и updated_at
                        });
                    }
                    ```
                    Запуск: `php artisan migrate`. Метод `down()` описывает, как всё откатить.

                    ## Сидеры — тестовые данные
                    ```php
                    // database/seeders/DatabaseSeeder.php
                    public function run(): void
                    {
                        User::factory(5)->create();
                        Post::factory(20)->create();
                    }
                    ```
                    `php artisan db:seed` заполнит базу, и вам не придётся вводить данные руками.

                    > Не редактируйте миграцию, которая уже применена на сервере. Создайте новую: `add_status_to_posts_table`.
                    """),
                Video("Eloquent: модели и запросы", "A1b1Nr3o0cQ", "19:26", """
                    Eloquent — ORM Laravel. Каждая таблица — это класс-модель, каждая строка — объект. Вместо SQL вы пишете понятный PHP.

                    ## Модель
                    ```php
                    class Post extends Model
                    {
                        protected $fillable = ['title', 'body', 'user_id'];
                    }
                    ```
                    `$fillable` — список полей, которые можно заполнять массово. Это защита: злоумышленник не сможет подсунуть, например, `is_admin`.

                    ## Основные запросы
                    ```php
                    Post::all();                                  // все записи
                    Post::find(5);                                // по id
                    Post::where('published', true)
                        ->orderByDesc('created_at')
                        ->take(10)
                        ->get();                                  // с условиями
                    Post::create(['title' => 'Привет', 'body' => '...']);
                    $post->update(['title' => 'Новый заголовок']);
                    $post->delete();
                    ```

                    ## Как это выглядит в SQL
                    `Post::where('published', true)->get()` превращается в `SELECT * FROM posts WHERE published = 1`.

                    > `find()` вернёт `null`, если записи нет. В контроллерах удобнее `findOrFail()`: он сам покажет страницу 404.
                    """),
                Video("Eloquent Relationships", "FW4JIoy42kg", "9:18", """
                    Связи описывают, как таблицы относятся друг к другу. В Eloquent связь — это просто метод модели.

                    ## Один ко многим
                    У пользователя много постов, у поста один автор.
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
                    $user->posts;          // все посты пользователя
                    $post->user->name;     // имя автора поста
                    ```

                    ## Многие ко многим
                    Студент записан на много курсов, на курсе много студентов. Нужна промежуточная таблица `course_user`.
                    ```php
                    public function courses() { return $this->belongsToMany(Course::class); }
                    ```

                    ## Проблема N+1
                    ```php
                    $posts = Post::all();
                    foreach ($posts as $post) echo $post->user->name;  // 1 + N запросов!
                    ```
                    Решение — жадная загрузка: `Post::with('user')->get()`. Будет всего 2 запроса.

                    > Если страница тормозит и в ней есть список, первым делом проверьте, не забыли ли вы `with()`.
                    """),
                Video("SQL JOIN на практике", "H3LYwkePWfM", "15:48", """
                    Eloquent скрывает SQL, но под капотом связи — это JOIN. Понимать его нужно, чтобы писать отчёты и находить медленные запросы.

                    ## Виды JOIN
                    - **INNER JOIN** — только строки, у которых есть пара в обеих таблицах.
                    - **LEFT JOIN** — все строки левой таблицы, даже без пары (тогда справа будет NULL).
                    - **RIGHT JOIN** — то же, но наоборот. Используется редко.

                    ```sql
                    SELECT users.name, COUNT(posts.id) AS posts_count
                    FROM users
                    LEFT JOIN posts ON posts.user_id = users.id
                    GROUP BY users.name;
                    ```
                    Этот запрос покажет и тех, у кого 0 постов. С INNER JOIN они бы пропали.

                    ## То же в Laravel
                    ```php
                    DB::table('users')
                        ->leftJoin('posts', 'posts.user_id', '=', 'users.id')
                        ->select('users.name', DB::raw('COUNT(posts.id) as posts_count'))
                        ->groupBy('users.name')
                        ->get();

                    // или проще через Eloquent:
                    User::withCount('posts')->get();
                    ```
                    > Правило выбора: «нужны все записи слева, даже пустые» — LEFT JOIN, «только совпадения» — INNER JOIN.
                    """),
                Test("Тест: Eloquent ORM")),

            new("Модуль 4. REST API и аутентификация",
                Video("Проектирование REST API", "BRPismGYR6o", "7:27", """
                    API — это сайт для программ, а не для людей. Он отдаёт данные в JSON, а мобильное приложение или фронтенд рисуют их сами.

                    ## Принципы REST
                    - Адрес обозначает **ресурс** (существительное): `/api/posts`, `/api/posts/5`.
                    - Действие задаёт **метод HTTP**: GET — получить, POST — создать, PUT/PATCH — изменить, DELETE — удалить.
                    - Результат сообщает **код ответа**: 200, 201, 404, 422…

                    ## Пять адресов на один ресурс
                    - `GET /api/posts` — список постов
                    - `POST /api/posts` — создать пост
                    - `GET /api/posts/5` — один пост
                    - `PUT /api/posts/5` — изменить пост
                    - `DELETE /api/posts/5` — удалить пост

                    ## В Laravel
                    ```php
                    // routes/api.php
                    Route::apiResource('posts', PostController::class);

                    // контроллер
                    public function show(Post $post)
                    {
                        return new PostResource($post);   // аккуратный JSON
                    }
                    ```
                    > Плохо: `/api/getAllPosts`, `/api/deletePost?id=5`. Хорошо: `GET /api/posts`, `DELETE /api/posts/5`.
                    """),
                Video("Laravel Sanctum", "LiQvV07DtVE", "21:21", """
                    Sanctum — пакет Laravel для входа в API по токенам. Пользователь логинится, получает токен и дальше отправляет его с каждым запросом.

                    ## Как это работает
                    1. Клиент отправляет `POST /api/login` с email и паролем.
                    2. Сервер проверяет пароль и выдаёт токен.
                    3. Клиент добавляет заголовок `Authorization: Bearer <токен>` ко всем следующим запросам.

                    ## Код
                    ```php
                    // выдаём токен
                    public function login(Request $request)
                    {
                        $user = User::where('email', $request->email)->first();
                        if (! $user || ! Hash::check($request->password, $user->password)) {
                            return response()->json(['message' => 'Неверный логин или пароль'], 401);
                        }
                        return ['token' => $user->createToken('mobile')->plainTextToken];
                    }

                    // защищаем маршруты
                    Route::middleware('auth:sanctum')->group(function () {
                        Route::apiResource('posts', PostController::class)->except(['index', 'show']);
                    });
                    ```
                    Внутри защищённых маршрутов текущий пользователь доступен как `$request->user()`.

                    > Выход из аккаунта — это удаление токена: `$request->user()->currentAccessToken()->delete()`.
                    """),
                Article("Коды ответов HTTP и ошибки API", "8 мин", """
                    Код ответа — первое, на что смотрит клиент API. По нему он понимает, что произошло, ещё до чтения текста.

                    ## Коды, которые нужно знать
                    - **200 OK** — всё хорошо, данные в ответе.
                    - **201 Created** — запись создана (ответ на POST).
                    - **204 No Content** — успешно, но отдавать нечего (ответ на DELETE).
                    - **401 Unauthorized** — не вошёл: нет токена или он неверный.
                    - **403 Forbidden** — вошёл, но прав не хватает.
                    - **404 Not Found** — такой записи нет.
                    - **422 Unprocessable Entity** — ошибки валидации.
                    - **500 Server Error** — ошибка в вашем коде.

                    ## Как Laravel отвечает на ошибку валидации
                    ```json
                    {
                      "message": "The title field is required.",
                      "errors": {
                        "title": ["The title field is required."]
                      }
                    }
                    ```
                    > Лёгкий способ запомнить: 2xx — успех, 4xx — ошибся клиент, 5xx — ошибся сервер.
                    """),
                Test("Тест: REST API"),
                Assignment("Итоговый проект", "3 ч", """
                    Создайте REST API для блога с авторизацией через Sanctum.

                    ## Требования
                    1. Регистрация и вход: `POST /api/register`, `POST /api/login` возвращают токен.
                    2. Посты: `GET /api/posts` (с пагинацией), `GET /api/posts/{id}` — доступны всем.
                    3. Создание, изменение и удаление поста — только для вошедших, и только своих постов (Policy).
                    4. Комментарии к посту: `POST /api/posts/{id}/comments`.
                    5. Валидация входных данных и правильные коды ответов (201, 401, 403, 404, 422).
                    6. Ответы оформлены через API Resources.

                    ## Что сдать
                    Архив проекта (.zip без `vendor`) и коллекцию запросов Postman или файл README с примерами запросов.

                    > Критерии: работающие эндпоинты (40), авторизация и права (25), валидация и коды ответов (20), чистота кода (15).
                    """)),
        ],
        [
            VideoMaterial("Архитектура MVC простыми словами", "NDOPFWOId28", "4:02", """
                Короткое видео о том, зачем делить код на модель, представление и контроллер.

                Представьте ресторан. Официант (контроллер) принимает заказ, повар (модель) готовит блюдо по рецепту, а тарелка с подачей (представление) — то, что видит гость.

                Если поменять тарелку, рецепт не изменится. Так и в MVC: дизайн меняется без переписывания логики.
                """),
            VideoMaterial("Eloquent Relationships: полное руководство", "cwRuYQSHOYk", "30:37", """
                Подробный разбор связи «многие ко многим» (belongsToMany): промежуточная таблица, дополнительные поля в ней, методы `attach`, `detach` и `sync`.

                Смотрите после урока «Eloquent Relationships», когда освоите hasMany и belongsTo.
                """),
            VideoMaterial("Введение в REST API", "_fEzV5IFtjE", "14:43", """
                Все методы HTTP за 15 минут: чем отличаются GET, POST, PUT, PATCH и DELETE и когда какой использовать.

                ## Запомните
                - GET — только читает, ничего не меняет.
                - POST — создаёт новую запись.
                - PUT/PATCH — изменяет существующую.
                - DELETE — удаляет.
                """),
            Note("Шпаргалка по Laravel", "5 мин чтения", """
                ## Маршруты
                ```php
                Route::get('/posts', [PostController::class, 'index']);
                Route::resource('posts', PostController::class);    // 7 CRUD-маршрутов
                Route::apiResource('posts', PostController::class); // 5 маршрутов для API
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
                """),
        ]);
}
