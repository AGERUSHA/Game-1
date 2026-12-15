using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class EnglishForIt
{
    public static CourseText En => new(
        "English for IT", "B1 → B2",
        "Technical English for developers: documentation, code review, meetings and team chat, job interviews. All explanations in English.",
        ["Read technical documentation", "Write clear code review comments", "Take part in stand-ups and meetings", "Pass a job interview in English"],
        [
            new("Module 1. Reading docs",
                L("How documentation is structured", """
                    Documentation is a developer's main source of knowledge. The good news: almost all documentation is organised the same way and uses the same words again and again.

                    ## Typical sections
                    - **Getting Started / Quickstart** — installation and a first example. Start here.
                    - **Guides / Tutorials** — step-by-step explanations by topic.
                    - **API Reference** — the full list of functions, parameters and return values.
                    - **Examples** — ready code.
                    - **FAQ / Troubleshooting** — common problems.
                    - **Changelog / Release notes** — what changed in a new version.

                    ## Words from an API Reference
                    - **parameter / argument** — a value passed to a function.
                    - **returns** — what the function gives back.
                    - **optional / required** — may be left out / must be given.
                    - **default** — the value used when you give none.
                    - **deprecated** — still works, but will be removed soon. Don't use it!
                    - **throws / raises** — which errors it can produce.

                    ## Example
                    ```text
                    fetch(resource, options?)
                    Returns: a Promise that resolves to a Response object.
                    Note: the promise does not reject on HTTP error status (404, 500).
                    ```
                    In plain words: "It gives back a promise with a Response object. The promise doesn't fail on HTTP errors."

                    > Don't read every word. Look at the code example first, then the headings, and read the text only where something is unclear.
                    """),
                L("Useful phrases for code review", """
                    In a code review, *how* you write matters as much as *what* you write. Polite wording helps a colleague accept a remark without feeling hurt.

                    ## Suggest a change
                    - **Could we** extract this into a separate function?
                    - **What do you think about** using a dictionary here?
                    - **Consider** renaming `data` to `students`.
                    - **Nit:** extra space here. (*nit* — a small, non-blocking remark)

                    ## Ask a question
                    - **Could you explain** why we need this check?
                    - **Is there a reason** we don't use async here?

                    ## Give praise
                    - **Nice catch!**
                    - **Great refactoring**, much easier to read now.
                    - **LGTM** (Looks Good To Me) — approved.

                    ## Reply to a comment
                    - **Good point**, fixed in the latest commit.
                    - **I'd prefer to keep it** because…

                    > Avoid "You did this wrong". Talk about the code, not the person: "This function could be simpler" instead of "You wrote a complicated function".
                    """),
                QuizEn("Quiz: IT vocabulary")),

            new("Module 2. Meetings & teamwork",
                L("Daily stand-up in English", """
                    A daily stand-up is a short daily team meeting of 10–15 minutes. Everyone answers three questions.

                    ## Three questions
                    1. **What did you do yesterday?**
                    2. **What are you working on today?**
                    3. **Any blockers?** — anything stopping you?

                    ## Ready phrases
                    - **Yesterday I finished** the login page **and started** working on validation.
                    - **Today I'm going to** fix the bug with file uploads.
                    - **I'm blocked by** the API — it's not ready yet.
                    - **I need some help with** the database migration.
                    - **No blockers** on my side.

                    ## Tenses in your update
                    - Yesterday — Past Simple: *I fixed, I reviewed, I deployed*.
                    - Today — *I'm going to* / Present Continuous: *I'm working on*.
                    - Something already done by now — Present Perfect: *I've merged the PR*.

                    > Keep it short: a stand-up is not the place for details. "Let's discuss it after the stand-up" is a polite way to move a long conversation.
                    """),
                L("Phrases for online meetings", """
                    The same situations come up on every call. 15–20 phrases are enough to feel confident.

                    ## Tech
                    - **Can you hear me?** / **Can you see my screen?**
                    - **You're on mute.**
                    - **Sorry, you broke up.** — your connection dropped.
                    - **Let me share my screen.**

                    ## Ask again and clarify
                    - **Sorry, could you repeat that?**
                    - **Could you say that more slowly, please?**
                    - **Just to clarify**, do you mean the mobile version?
                    - **So, if I understand correctly**, we need to…

                    ## Give your opinion
                    - **I think / In my opinion**, we should…
                    - **I agree with** Timur. / **I see your point, but**…
                    - **What if we** try a different approach?

                    ## Wrap up
                    - **Let's wrap up.** — let's finish.
                    - **To sum up**, the next steps are…
                    - **I'll send a follow-up email.** — an email with the results.

                    > "Sorry, could you repeat that?" is a normal phrase; native speakers say it too. Better to ask again than to do the wrong task.
                    """),
                L("Writing clear messages and emails", """
                    A team writes more than it talks: Slack, Telegram, email, comments on tasks. A good message is clear on the first read.

                    ## The structure of a work email
                    ```text
                    Subject: Login API returns 500 on wrong password

                    Hi Aigerim,

                    When a user enters a wrong password, POST /api/login returns 500 instead of 401.
                    Steps to reproduce: …
                    Could you take a look when you have a moment?

                    Thanks,
                    Timur
                    ```

                    ## Rules
                    1. **The subject** says what the email is about: not "Question", but "Question about deadline for task #42".
                    2. **The main point goes in the first line.** What happened or what you need.
                    3. **One request — one message.**
                    4. **Be specific**: the task number, a link, a screenshot, the steps.

                    ## Polite formulas
                    - **Could you please** review my PR?
                    - **When you have a moment**, could you…
                    - **Just a quick reminder** about…
                    - **Thanks in advance!**
                    - **Let me know if you have any questions.**

                    > Don't just write "Hi" in a chat and wait for a reply. Write the whole question at once: "Hi! Could you share the access to the staging server?"
                    """),
                QuizEn("Quiz: meetings and teamwork")),

            new("Module 3. Job interview",
                L("Tell me about yourself", """
                    "Tell me about yourself" is the first question of almost any interview. You need a prepared answer of 1–2 minutes.

                    ## The "Present — Past — Future" formula
                    1. **Present** — who you are now: *I'm a third-year Computer Science student and a junior backend developer.*
                    2. **Past** — experience and achievements: *Last year I built a REST API for a university project used by 200 students.*
                    3. **Future** — why this company: *I'm looking for a team where I can grow in backend development, and your product really interests me.*

                    ## Useful phrases
                    - **I have experience with** PHP, Laravel and PostgreSQL.
                    - **I'm passionate about** clean code and good user experience.
                    - **I'm currently learning** TypeScript.
                    - **One of my proudest projects is**…

                    ## What not to say
                    - Retelling your whole CV year by year.
                    - Personal details unrelated to work.
                    - "I don't have any experience" — talk about your study projects instead.

                    > Rehearse the answer aloud 5–10 times and record yourself on your phone. You'll hear the pauses and mistakes you don't notice otherwise.
                    """),
                L("Behavioral interview questions", """
                    Behavioral questions check how you work in a team and solve problems. They start with "Tell me about a time when…".

                    ## Common questions
                    - Tell me about a time when you **had a conflict** with a teammate.
                    - Describe a **difficult bug** you fixed.
                    - Tell me about a time you **missed a deadline**.
                    - What's your **biggest weakness**?

                    ## The STAR method
                    - **S — Situation**: where and when. *In my team project last semester…*
                    - **T — Task**: what had to be done. *I was responsible for the payment module.*
                    - **A — Action**: what **you** did. *I wrote tests and found that…*
                    - **R — Result**: how it ended, ideally with numbers. *We reduced errors by 40%.*

                    ## Useful linkers
                    - **First / Then / After that / Finally**
                    - **As a result**, …
                    - **What I learned from this is**…

                    > Say "I", not only "we". The interviewer wants to understand your personal contribution.
                    """),
                QuizEn("Quiz: job interview"),
                L("Practice: self-introduction", """
                    Prepare your answer to "Tell me about yourself" for a junior developer interview.

                    ## Task
                    1. Write the answer in English using the Present — Past — Future formula (150–200 words).
                    2. Use at least 5 phrases from this module's lessons.
                    3. Add an answer to one behavioral question using the STAR method (100–150 words).
                    4. Optionally: record a video or audio and put the link in the comment.

                    ## How to hand in
                    A `.docx` or `.pdf` document.

                    > Grading: answer structure (30), grammar and vocabulary (30), use of phrases from the course (20), the STAR method (20).
                    """)),
        ],
        [
            M("Writing an email at work", """
                BBC Learning English: a short lesson on writing a clear work email, with ready phrases for the start and the end of an email.
                """),
            M("IT vocabulary: 40 words", """
                ## The development process
                - **deploy** — release code to a server
                - **release** — a version going out
                - **deadline** — the latest date to finish
                - **estimate** — how long a task will take
                - **sprint** — a short work cycle of the team (1–2 weeks)
                - **backlog** — the list of future tasks
                - **requirement** — what the product must do

                ## Code
                - **bug / issue** — a defect / a task
                - **fix** — a correction
                - **feature** — a new function
                - **refactoring** — improving code without changing what it does
                - **branch / merge / commit** — a line of work / joining it / a saved change
                - **pull request (PR)** — a request to merge your changes
                - **legacy code** — old code you inherited

                ## Communication
                - **blocker** — something that stops your work
                - **follow-up** — a continuation, an email with the results
                - **ASAP** — as soon as possible
                - **FYI** — for your information
                - **ETA** — estimated time of arrival: when it will be ready
                """, meta: "6 min read"),
        ]);
}
