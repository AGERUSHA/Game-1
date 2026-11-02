using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class EnglishForIt
{
    public static CourseDef Course => new(
        "English for IT", "B1 → B2", "Языки", "Sarah Collins", "indigo", "languages", "B1–B2", 18,
        "Технический английский для разработчиков: документация, code review, митинги и переписка в команде, собеседование. Видео на английском, объяснения на русском.",
        ["Читать техническую документацию", "Писать понятные комментарии в code review", "Участвовать в стендапах и митингах", "Проходить собеседование на английском"],
        [
            new("Module 1. Reading docs",
                Video("How documentation is structured", "lwqeNnboh_4", "18:10", """
                    Документация — главный источник знаний разработчика. Хорошая новость: почти вся документация устроена одинаково, и в ней повторяются одни и те же слова.

                    ## Типичные разделы
                    - **Getting Started / Quickstart** — установка и первый пример. Начинайте отсюда.
                    - **Guides / Tutorials** — пошаговые объяснения по темам.
                    - **API Reference** — полный список функций, параметров и возвращаемых значений.
                    - **Examples** — готовый код.
                    - **FAQ / Troubleshooting** — частые проблемы.
                    - **Changelog / Release notes** — что изменилось в новой версии.

                    ## Слова из API Reference
                    - **parameter / argument** — параметр функции.
                    - **returns** — что возвращает.
                    - **optional / required** — необязательный / обязательный.
                    - **default** — значение по умолчанию.
                    - **deprecated** — устарело, скоро удалят. Не используйте!
                    - **throws / raises** — какие ошибки может выбросить.

                    ## Пример
                    ```text
                    fetch(resource, options?)
                    Returns: a Promise that resolves to a Response object.
                    Note: the promise does not reject on HTTP error status (404, 500).
                    ```
                    Перевод: «Возвращает промис с объектом Response. Промис не отклоняется при HTTP-ошибках».

                    > Не переводите каждое слово. Сначала прочитайте пример кода, потом заголовки, а текст — только там, где непонятно.
                    """),
                Article("Useful phrases for code review", "8 мин", """
                    В code review важно не только *что* вы пишете, но и *как*. Вежливая формулировка помогает коллеге принять замечание без обиды.

                    ## Предложить изменение
                    - **Could we** extract this into a separate function? — Может, вынесем это в отдельную функцию?
                    - **What do you think about** using a dictionary here? — Что думаешь насчёт словаря здесь?
                    - **Consider** renaming `data` to `students`. — Подумай о переименовании.
                    - **Nit:** extra space here. — Мелочь: лишний пробел. (*nit* — незначительное замечание)

                    ## Задать вопрос
                    - **Could you explain** why we need this check? — Объясни, зачем эта проверка?
                    - **Is there a reason** we don't use async here? — Есть ли причина не использовать async?

                    ## Похвалить
                    - **Nice catch!** — Хорошо подмечено!
                    - **Great refactoring**, much easier to read now. — Отличный рефакторинг, читать стало проще.
                    - **LGTM** (Looks Good To Me) — Всё хорошо, одобряю.

                    ## Ответить на замечание
                    - **Good point**, fixed in the latest commit. — Справедливо, исправил в последнем коммите.
                    - **I'd prefer to keep it** because… — Я бы оставил так, потому что…

                    > Избегайте «You did this wrong». Говорите о коде, а не о человеке: «This function could be simpler» вместо «You wrote a complicated function».
                    """),
                Test("Quiz: IT vocabulary")),

            new("Module 2. Meetings & teamwork",
                Video("Daily stand-up in English", "MsxcpZr1LpM", "7:29", """
                    Daily stand-up — короткий ежедневный митинг команды, 10–15 минут. Каждый отвечает на три вопроса.

                    ## Три вопроса
                    1. **What did you do yesterday?** — Что делал вчера?
                    2. **What are you working on today?** — Над чем работаешь сегодня?
                    3. **Any blockers?** — Что мешает?

                    ## Готовые фразы
                    - **Yesterday I finished** the login page **and started** working on validation.
                    - **Today I'm going to** fix the bug with file uploads.
                    - **I'm blocked by** the API — it's not ready yet.
                    - **I need some help with** the database migration.
                    - **No blockers** on my side.

                    ## Время в отчёте
                    - Вчера — Past Simple: *I fixed, I reviewed, I deployed*.
                    - Сегодня — *I'm going to* / Present Continuous: *I'm working on*.
                    - Что-то уже готово к этому моменту — Present Perfect: *I've merged the PR*.

                    > Говорите коротко: стендап — не место для обсуждения деталей. Фраза «Let's discuss it after the stand-up» — вежливый способ перенести долгий разговор.
                    """),
                Video("Phrases for online meetings", "PLhAzAymMsY", "5:14", """
                    На созвонах повторяются одни и те же ситуации. Достаточно выучить 15–20 фраз, чтобы чувствовать себя уверенно.

                    ## Техника
                    - **Can you hear me?** / **Can you see my screen?**
                    - **You're on mute.** — У тебя выключен микрофон.
                    - **Sorry, you broke up.** — Извини, связь прервалась.
                    - **Let me share my screen.**

                    ## Переспросить и уточнить
                    - **Sorry, could you repeat that?**
                    - **Could you say that more slowly, please?**
                    - **Just to clarify**, do you mean the mobile version? — Уточню: ты имеешь в виду мобильную версию?
                    - **So, if I understand correctly**, we need to… — Если я правильно понял, нам нужно…

                    ## Высказать мнение
                    - **I think / In my opinion**, we should…
                    - **I agree with** Timur. / **I see your point, but**…
                    - **What if we** try a different approach?

                    ## Завершить
                    - **Let's wrap up.** — Давайте закругляться.
                    - **To sum up**, the next steps are… — Подведём итог, дальше…
                    - **I'll send a follow-up email.** — Пришлю письмо с итогами.

                    > «Sorry, could you repeat that?» — нормальная фраза, её говорят и носители языка. Лучше переспросить, чем сделать не ту задачу.
                    """),
                Article("Writing clear messages and emails", "8 мин", """
                    В команде больше пишут, чем говорят: Slack, Telegram, email, комментарии в задачах. Хорошее сообщение понятно с первого прочтения.

                    ## Структура рабочего письма
                    ```text
                    Subject: Login API returns 500 on wrong password

                    Hi Aigerim,

                    When a user enters a wrong password, POST /api/login returns 500 instead of 401.
                    Steps to reproduce: …
                    Could you take a look when you have a moment?

                    Thanks,
                    Timur
                    ```

                    ## Правила
                    1. **Тема** говорит, о чём письмо: не «Question», а «Question about deadline for task #42».
                    2. **Главное — в первой строке.** Что случилось или что нужно.
                    3. **Одна просьба — одно сообщение.**
                    4. **Конкретика**: номер задачи, ссылка, скриншот, шаги.

                    ## Вежливые формулы
                    - **Could you please** review my PR?
                    - **When you have a moment**, could you…
                    - **Just a quick reminder** about… — Небольшое напоминание о…
                    - **Thanks in advance!** — Заранее спасибо!
                    - **Let me know if you have any questions.**

                    > Не пишите в чате просто «Hi» и не ждите ответа. Пишите сразу вопрос целиком: «Hi! Could you share the access to the staging server?»
                    """),
                Test("Quiz: meetings and teamwork")),

            new("Module 3. Job interview",
                Video("Tell me about yourself", "aJdA4eD7rkA", "5:56", """
                    «Tell me about yourself» — первый вопрос почти любого собеседования. На него нужен заранее подготовленный ответ на 1–2 минуты.

                    ## Формула «Present — Past — Future»
                    1. **Present** — кто вы сейчас: *I'm a third-year Computer Science student and a junior backend developer.*
                    2. **Past** — опыт и достижения: *Last year I built a REST API for a university project used by 200 students.*
                    3. **Future** — почему эта компания: *I'm looking for a team where I can grow in backend development, and your product really interests me.*

                    ## Полезные фразы
                    - **I have experience with** PHP, Laravel and PostgreSQL.
                    - **I'm passionate about** clean code and good user experience.
                    - **I'm currently learning** TypeScript.
                    - **One of my proudest projects is**…

                    ## Чего не говорить
                    - Пересказ всего резюме по годам.
                    - Личные подробности, не связанные с работой.
                    - «I don't have any experience» — лучше расскажите об учебных проектах.

                    > Отрепетируйте ответ вслух 5–10 раз и запишите себя на телефон. Так вы услышите паузы и ошибки, которых не замечаете.
                    """),
                Video("Behavioral interview questions", "ld0cvWnrVsU", "8:14", """
                    Поведенческие вопросы проверяют, как вы работаете в команде и решаете проблемы. Они начинаются с «Tell me about a time when…».

                    ## Частые вопросы
                    - Tell me about a time when you **had a conflict** with a teammate.
                    - Describe a **difficult bug** you fixed.
                    - Tell me about a time you **missed a deadline**.
                    - What's your **biggest weakness**?

                    ## Метод STAR
                    - **S — Situation**: где и когда. *In my team project last semester…*
                    - **T — Task**: что нужно было сделать. *I was responsible for the payment module.*
                    - **A — Action**: что сделали **вы**. *I wrote tests and found that…*
                    - **R — Result**: чем закончилось, лучше с цифрами. *We reduced errors by 40%.*

                    ## Полезные связки
                    - **First / Then / After that / Finally**
                    - **As a result**, … — В результате…
                    - **What I learned from this is**… — Из этого я вывел…

                    > Говорите «I», а не только «we». Интервьюер хочет понять ваш личный вклад.
                    """),
                Test("Quiz: job interview"),
                Assignment("Practice: self-introduction", "45 мин", """
                    Подготовьте свой ответ на вопрос «Tell me about yourself» для собеседования на позицию junior-разработчика.

                    ## Задание
                    1. Напишите ответ на английском по формуле Present — Past — Future (150–200 слов).
                    2. Используйте минимум 5 фраз из уроков модуля.
                    3. Добавьте ответ на один поведенческий вопрос по методу STAR (100–150 слов).
                    4. По желанию: запишите видео или аудио и приложите ссылку в комментарии.

                    ## Как сдать
                    Документ `.docx` или `.pdf`.

                    > Критерии: структура ответа (30), грамматика и лексика (30), использование фраз из курса (20), метод STAR (20).
                    """)),
        ],
        [
            VideoMaterial("Writing an email at work", "aO3Det4ir8U", "4:04", """
                BBC Learning English: короткий урок о том, как написать понятное рабочее письмо, — с готовыми фразами для начала и конца письма.
                """),
            Note("IT vocabulary: 40 words", "6 мин чтения", """
                ## Процесс разработки
                - **deploy** — выкатить на сервер
                - **release** — выпуск версии
                - **deadline** — крайний срок
                - **estimate** — оценка времени задачи
                - **sprint** — короткий цикл работы команды (1–2 недели)
                - **backlog** — список задач на будущее
                - **requirement** — требование

                ## Код
                - **bug / issue** — ошибка / задача
                - **fix** — исправление
                - **feature** — новая функция
                - **refactoring** — улучшение кода без изменения поведения
                - **branch / merge / commit** — ветка / слияние / коммит
                - **pull request (PR)** — запрос на слияние изменений
                - **legacy code** — старый код, доставшийся по наследству

                ## Общение
                - **blocker** — то, что мешает работать
                - **follow-up** — продолжение, письмо с итогами
                - **ASAP** — as soon as possible, как можно скорее
                - **FYI** — for your information, к сведению
                - **ETA** — estimated time of arrival, когда будет готово
                """),
        ]);
}
