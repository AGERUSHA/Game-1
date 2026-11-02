using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class EnglishForIt
{
    public static CourseText Kk => new(
        "English for IT", "B1 → B2",
        "Әзірлеушілерге арналған техникалық ағылшын: құжаттама, code review, командадағы кездесулер мен хат алмасу, жұмысқа сұхбат. Бейнелер ағылшынша, түсіндірмелер қазақша.",
        ["Техникалық құжаттаманы оқу", "Code review-да түсінікті пікірлер жазу", "Стендаптар мен кездесулерге қатысу", "Ағылшын тілінде сұхбаттан өту"],
        [
            new("Module 1. Reading docs",
                L("How documentation is structured", """
                    Құжаттама — әзірлеушінің басты білім көзі. Жақсы жаңалық: құжаттаманың барлығы дерлік бірдей құрылған және онда бір сөздер қайталанады.

                    ## Әдеттегі бөлімдер
                    - **Getting Started / Quickstart** — орнату және алғашқы мысал. Осыдан бастаңыз.
                    - **Guides / Tutorials** — тақырыптар бойынша қадамдық түсіндірмелер.
                    - **API Reference** — функциялардың, параметрлердің және қайтарылатын мәндердің толық тізімі.
                    - **Examples** — дайын код.
                    - **FAQ / Troubleshooting** — жиі кездесетін мәселелер.
                    - **Changelog / Release notes** — жаңа нұсқада не өзгерді.

                    ## API Reference-тегі сөздер
                    - **parameter / argument** — функция параметрі.
                    - **returns** — не қайтарады.
                    - **optional / required** — міндетті емес / міндетті.
                    - **default** — әдепкі мән.
                    - **deprecated** — ескірген, жақында жойылады. Қолданбаңыз!
                    - **throws / raises** — қандай қателер лақтыруы мүмкін.

                    ## Мысал
                    ```text
                    fetch(resource, options?)
                    Returns: a Promise that resolves to a Response object.
                    Note: the promise does not reject on HTTP error status (404, 500).
                    ```
                    Аудармасы: «Response объектісі бар промисті қайтарады. HTTP қателерінде промис қабылданбаған күйге өтпейді».

                    > Әр сөзді аудармаңыз. Алдымен код мысалын, содан кейін тақырыптарды оқыңыз, ал мәтінді тек түсініксіз жерде оқыңыз.
                    """),
                L("Useful phrases for code review", """
                    Code review-да *не* жазатыныңыз ғана емес, *қалай* жазатыныңыз да маңызды. Сыпайы тұжырым әріптесіңізге ескертуді ренжімей қабылдауға көмектеседі.

                    ## Өзгеріс ұсыну
                    - **Could we** extract this into a separate function? — Мұны бөлек функцияға шығарсақ қайтеді?
                    - **What do you think about** using a dictionary here? — Мұнда сөздік қолдану туралы не ойлайсың?
                    - **Consider** renaming `data` to `students`. — Атын өзгерту туралы ойлан.
                    - **Nit:** extra space here. — Ұсақ-түйек: артық бос орын. (*nit* — маңызды емес ескерту)

                    ## Сұрақ қою
                    - **Could you explain** why we need this check? — Бұл тексеру не үшін керек екенін түсіндірші?
                    - **Is there a reason** we don't use async here? — Мұнда async қолданбауымыздың себебі бар ма?

                    ## Мақтау
                    - **Nice catch!** — Жақсы байқадың!
                    - **Great refactoring**, much easier to read now. — Тамаша рефакторинг, оқу оңай болды.
                    - **LGTM** (Looks Good To Me) — Бәрі жақсы, мақұлдаймын.

                    ## Ескертуге жауап беру
                    - **Good point**, fixed in the latest commit. — Орынды, соңғы коммитте түзеттім.
                    - **I'd prefer to keep it** because… — Былай қалдырғым келеді, себебі…

                    > «You did this wrong» деп жазудан аулақ болыңыз. Адам туралы емес, код туралы айтыңыз: «You wrote a complicated function» орнына «This function could be simpler».
                    """),
                QuizKk("Quiz: IT vocabulary")),

            new("Module 2. Meetings & teamwork",
                L("Daily stand-up in English", """
                    Daily stand-up — команданың 10–15 минуттық қысқа күнделікті кездесуі. Әркім үш сұраққа жауап береді.

                    ## Үш сұрақ
                    1. **What did you do yesterday?** — Кеше не істедің?
                    2. **What are you working on today?** — Бүгін немен айналысасың?
                    3. **Any blockers?** — Не кедергі келтіріп тұр?

                    ## Дайын фразалар
                    - **Yesterday I finished** the login page **and started** working on validation.
                    - **Today I'm going to** fix the bug with file uploads.
                    - **I'm blocked by** the API — it's not ready yet.
                    - **I need some help with** the database migration.
                    - **No blockers** on my side.

                    ## Есептегі шақтар
                    - Кеше — Past Simple: *I fixed, I reviewed, I deployed*.
                    - Бүгін — *I'm going to* / Present Continuous: *I'm working on*.
                    - Қазірге дейін бірдеңе дайын — Present Perfect: *I've merged the PR*.

                    > Қысқа сөйлеңіз: стендап — егжей-тегжейді талқылайтын орын емес. «Let's discuss it after the stand-up» — ұзақ әңгімені кейінге қалдырудың сыпайы тәсілі.
                    """),
                L("Phrases for online meetings", """
                    Онлайн қоңырауларда бір жағдайлар қайталанады. Өзіңізді сенімді сезіну үшін 15–20 фразаны үйрену жеткілікті.

                    ## Техника
                    - **Can you hear me?** / **Can you see my screen?**
                    - **You're on mute.** — Микрофоның өшірулі.
                    - **Sorry, you broke up.** — Кешір, байланыс үзілді.
                    - **Let me share my screen.**

                    ## Қайта сұрау және нақтылау
                    - **Sorry, could you repeat that?**
                    - **Could you say that more slowly, please?**
                    - **Just to clarify**, do you mean the mobile version? — Нақтылайын: мобильді нұсқаны айтып тұрсың ба?
                    - **So, if I understand correctly**, we need to… — Дұрыс түсінсем, бізге … керек.

                    ## Пікір айту
                    - **I think / In my opinion**, we should…
                    - **I agree with** Timur. / **I see your point, but**…
                    - **What if we** try a different approach?

                    ## Аяқтау
                    - **Let's wrap up.** — Аяқтайық.
                    - **To sum up**, the next steps are… — Қорытындыласақ, келесі қадамдар…
                    - **I'll send a follow-up email.** — Нәтижелері бар хат жіберемін.

                    > «Sorry, could you repeat that?» — қалыпты фраза, оны тіл иелері де айтады. Дұрыс емес тапсырманы орындағаннан гөрі қайта сұраған жақсы.
                    """),
                L("Writing clear messages and emails", """
                    Командада сөйлегеннен гөрі көбірек жазады: Slack, Telegram, email, тапсырмалардағы пікірлер. Жақсы хабарлама бірінші оқығаннан түсінікті.

                    ## Жұмыс хатының құрылымы
                    ```text
                    Subject: Login API returns 500 on wrong password

                    Hi Aigerim,

                    When a user enters a wrong password, POST /api/login returns 500 instead of 401.
                    Steps to reproduce: …
                    Could you take a look when you have a moment?

                    Thanks,
                    Timur
                    ```

                    ## Ережелер
                    1. **Тақырып** хаттың не туралы екенін айтады: «Question» емес, «Question about deadline for task #42».
                    2. **Басты нәрсе — бірінші жолда.** Не болды немесе не керек.
                    3. **Бір өтініш — бір хабарлама.**
                    4. **Нақтылық**: тапсырма нөмірі, сілтеме, скриншот, қадамдар.

                    ## Сыпайы тұжырымдар
                    - **Could you please** review my PR?
                    - **When you have a moment**, could you…
                    - **Just a quick reminder** about… — Шағын еске салу…
                    - **Thanks in advance!** — Алдын ала рахмет!
                    - **Let me know if you have any questions.**

                    > Чатқа жай ғана «Hi» деп жазып, жауап күтпеңіз. Сұрақты бірден толық жазыңыз: «Hi! Could you share the access to the staging server?»
                    """),
                QuizKk("Quiz: meetings and teamwork")),

            new("Module 3. Job interview",
                L("Tell me about yourself", """
                    «Tell me about yourself» — кез келген сұхбаттың дерлік бірінші сұрағы. Оған 1–2 минуттық алдын ала дайындалған жауап керек.

                    ## «Present — Past — Future» формуласы
                    1. **Present** — қазір кімсіз: *I'm a third-year Computer Science student and a junior backend developer.*
                    2. **Past** — тәжірибе және жетістіктер: *Last year I built a REST API for a university project used by 200 students.*
                    3. **Future** — неге осы компания: *I'm looking for a team where I can grow in backend development, and your product really interests me.*

                    ## Пайдалы фразалар
                    - **I have experience with** PHP, Laravel and PostgreSQL.
                    - **I'm passionate about** clean code and good user experience.
                    - **I'm currently learning** TypeScript.
                    - **One of my proudest projects is**…

                    ## Не айтпау керек
                    - Түйіндемені жылдар бойынша толық қайталау.
                    - Жұмысқа қатысы жоқ жеке мәліметтер.
                    - «I don't have any experience» — оның орнына оқу жобаларыңыз туралы айтыңыз.

                    > Жауапты 5–10 рет дауыстап қайталап, телефонға жазып алыңыз. Осылай өзіңіз байқамайтын кідірістер мен қателерді естисіз.
                    """),
                L("Behavioral interview questions", """
                    Мінез-құлық сұрақтары командада қалай жұмыс істейтініңізді және мәселелерді қалай шешетініңізді тексереді. Олар «Tell me about a time when…» деп басталады.

                    ## Жиі кездесетін сұрақтар
                    - Tell me about a time when you **had a conflict** with a teammate.
                    - Describe a **difficult bug** you fixed.
                    - Tell me about a time you **missed a deadline**.
                    - What's your **biggest weakness**?

                    ## STAR әдісі
                    - **S — Situation**: қай жерде және қашан. *In my team project last semester…*
                    - **T — Task**: не істеу керек болды. *I was responsible for the payment module.*
                    - **A — Action**: **сіз** не істедіңіз. *I wrote tests and found that…*
                    - **R — Result**: немен аяқталды, сандармен болғаны жақсы. *We reduced errors by 40%.*

                    ## Пайдалы байланыстырғыштар
                    - **First / Then / After that / Finally**
                    - **As a result**, … — Нәтижесінде…
                    - **What I learned from this is**… — Бұдан үйренгенім…

                    > Тек «we» емес, «I» деп айтыңыз. Сұхбат алушы сіздің жеке үлесіңізді түсінгісі келеді.
                    """),
                QuizKk("Quiz: job interview"),
                L("Practice: self-introduction", """
                    Junior-әзірлеуші лауазымына сұхбат үшін «Tell me about yourself» сұрағына жауабыңызды дайындаңыз.

                    ## Тапсырма
                    1. Present — Past — Future формуласы бойынша ағылшынша жауап жазыңыз (150–200 сөз).
                    2. Модуль сабақтарынан кемінде 5 фраза қолданыңыз.
                    3. STAR әдісі бойынша бір мінез-құлық сұрағына жауап қосыңыз (100–150 сөз).
                    4. Қаласаңыз: бейне немесе аудио жазып, түсініктемеге сілтеме қалдырыңыз.

                    ## Қалай тапсыру керек
                    `.docx` немесе `.pdf` құжаты.

                    > Бағалау: жауап құрылымы (30), грамматика және лексика (30), курстағы фразаларды қолдану (20), STAR әдісі (20).
                    """)),
        ],
        [
            M("Writing an email at work", """
                BBC Learning English: түсінікті жұмыс хатын қалай жазу керегі туралы қысқа сабақ — хаттың басы мен соңына арналған дайын фразалармен.
                """),
            M("IT vocabulary: 40 words", """
                ## Әзірлеу процесі
                - **deploy** — серверге шығару
                - **release** — нұсқаның шығуы
                - **deadline** — соңғы мерзім
                - **estimate** — тапсырманың уақытын бағалау
                - **sprint** — команданың қысқа жұмыс циклі (1–2 апта)
                - **backlog** — болашақ тапсырмалар тізімі
                - **requirement** — талап

                ## Код
                - **bug / issue** — қате / тапсырма
                - **fix** — түзету
                - **feature** — жаңа функция
                - **refactoring** — мінез-құлқын өзгертпей кодты жақсарту
                - **branch / merge / commit** — тармақ / біріктіру / коммит
                - **pull request (PR)** — өзгерістерді біріктіруге сұрау
                - **legacy code** — мұраға қалған ескі код

                ## Қарым-қатынас
                - **blocker** — жұмысқа кедергі келтіретін нәрсе
                - **follow-up** — жалғасы, нәтижелері бар хат
                - **ASAP** — as soon as possible, мүмкіндігінше тез
                - **FYI** — for your information, мәлімет үшін
                - **ETA** — estimated time of arrival, қашан дайын болады
                """, meta: "6 мин оқу"),
        ]);
}
