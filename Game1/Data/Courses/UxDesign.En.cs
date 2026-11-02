using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class UxDesign
{
    public static CourseText En => new(
        "UI/UX design", "Figma · Design Systems",
        "User research, personas and journey maps, wireframes and prototypes in Figma, components, design systems and usability testing.",
        ["Run interviews and build personas", "Make wireframes and prototypes in Figma", "Work with Auto Layout and components", "Build a design system", "Check decisions with usability tests"],
        [
            new("Module 1. Research",
                L("Who is our user", """
                    UX (User Experience) is a person's experience with a product: is it convenient, is it clear, does it solve their task. Good UX starts not with a mock-up but with a question: **who are we making the product for, and why?**

                    ## Kinds of research
                    - **Qualitative** — interviews, observation. They answer "why?". 5–8 people are enough.
                    - **Quantitative** — surveys, analytics. They answer "how many?". You need hundreds of answers.

                    ## How to run an interview
                    1. Set a goal: what do we want to learn?
                    2. Prepare 8–10 open questions.
                    3. Talk for 30–40 minutes and record it (with permission).
                    4. After 5 interviews, look for problems that repeat.

                    ## Good and bad questions
                    - Bad: "Would you like an app with reminders?" — people say "yes" to be polite.
                    - Good: "Tell me how you prepared for your last exam." Ask about **past experience**, not fantasies.

                    > The main rule of an interview: listen more, talk less. If the user goes quiet, wait — they often finish with the most important thing.
                    """, "5tVbFfGDQCk", "9:04"),
                L("Personas and scenarios", """
                    A persona is a composite portrait of a user, based on research. It helps the team remember who they are building the product for.

                    ## What a persona has
                    - A name, age, photo — so the persona feels like a real person.
                    - **Goals** — what they want to achieve.
                    - **Pains** — what gets in the way now.
                    - **Context** — where, when and on which device they use it.

                    ## Example
                    **Aidana, 19, a second-year IT student.** She studies and works part-time and learns on her phone for 10–15 minutes on the bus. Goal: keep up with programming and pass the session. Pain: long video lectures that are hard to watch in short bursts.

                    ## Scenario (user story)
                    > As a **student with a part-time job**, I want to **take 10-minute lessons on my phone** so that I can **study on the way**.

                    ## What to avoid
                    - A persona "all students aged 17–25" is not a persona, it is an audience.
                    - A persona "from your head" without interviews is a stereotype.

                    > 2–3 personas are usually enough. With ten, the team stops relying on them.
                    """, "DvV7ZcRVQ4g", "9:06"),
                L("Customer journey map (CJM)", """
                    A Customer Journey Map (CJM) is a map of the steps a user goes through to solve a task. It shows where they feel good and where they get lost.

                    ## What the map is made of
                    1. **Stages** — found out → signed up → started a course → passed a quiz → got a certificate.
                    2. **Actions** at each stage.
                    3. **Thoughts and emotions** — "How long will this take?", "Where's the button?".
                    4. **Touchpoints** — the website, a push notification, an email.
                    5. **Pains and opportunities** — what to improve.

                    ## A fragment as an example
                    - Stage: "Started the first lesson".
                    - Emotion: confusion — it's unclear how many lessons lie ahead.
                    - Opportunity: show progress "lesson 1 of 18" and the time left in the module.

                    > A CJM is built from interview data, not guesses. Draw the user's emotions as a line: wherever it dips is where to work.
                    """, "2W13ext26kQ", "2:18"),
                QuizEn("Quiz: user research")),

            new("Module 2. Prototypes",
                L("Wireframes, mock-ups and prototypes", """
                    Design is done in layers: the skeleton first, then the details. That way mistakes are cheaper to fix.

                    ## Three levels
                    - **Wireframe** — a grey skeleton of boxes: what goes where on the screen. No colours or images.
                    - **Mock-up** — the final look: colours, fonts, icons.
                    - **Prototype** — a clickable version: screens are linked by transitions, so you can "walk through" a scenario.

                    ## Why start with wireframes
                    Structure is easier to discuss when nobody is distracted by a button's colour. A wireframe takes 15 minutes, and it's no loss to throw away.

                    ## A prototype in Figma
                    1. Open the **Prototype** tab.
                    2. Select a button and drag an arrow to the next screen.
                    3. Pick the action: On click → Navigate to.
                    4. Press ▶ (Present) and walk through the scenario.

                    > Show the prototype to five people before handing it to developers. Fixing an arrow in Figma takes a minute; fixing a finished app takes a week.
                    """, "miVcrftnhzM", "2:34"),
                L("Auto Layout in Figma", """
                    Auto Layout makes elements arrange themselves, like flexbox in CSS. A button stretches to fit its text, and a list shifts when you add an item.

                    ## How to turn it on
                    Select the elements and press `Shift + A`.

                    ## The main settings
                    - **Direction** — horizontal or vertical.
                    - **Gap** — the space between elements.
                    - **Padding** — the inner spacing.
                    - **Alignment** — left, centre and so on.

                    ## Sizing behaviour
                    - **Hug contents** — fit the content (a button as wide as its text).
                    - **Fill container** — stretch to the parent's full width.
                    - **Fixed** — a fixed size.

                    ## Example: a button
                    The text "Start course" → `Shift + A` → padding 12/24 → radius 10 → Hug. Change the text to "Continue learning", and the button widens by itself.

                    > Use spacing in multiples of 4 or 8 (8, 16, 24, 32). The interface looks tidier at once, and it's easier for developers to bring into code.
                    """, "TyaGpGDFczw", "6:50"),
                L("Components and variants", """
                    A component is an element you draw once and use many times. Change the main component and every copy changes.

                    ## Creating one
                    Select a button and press `Ctrl + Alt + K`. A purple diamond appears — that's the **main component**. Its copies (**instances**) are dragged from the Assets panel.

                    ## Variants
                    A button has several states: normal, hover, pressed, disabled. They are combined into one component with variants.
                    - The `State` property: Default / Hover / Disabled.
                    - The `Type` property: Primary / Secondary / Ghost.

                    ## Component properties
                    - **Text** — change the label right in the instance.
                    - **Boolean** — show or hide an icon.
                    - **Instance swap** — swap one icon for another.

                    > Name layers and components clearly: `Button / Primary / Hover`, not `Frame 128`. In a month you'll thank yourself.
                    """, "y29Xwt9dET0", "14:15"),
                QuizEn("Quiz: prototypes in Figma"),
                L("Practice: app prototype", """
                    Design a clickable prototype of a mobile app called "Study Tracker".

                    ## What it must include
                    1. A persona (1 slide): who the user is, their goal, their pain.
                    2. Wireframes of 4–5 screens: home, course list, lesson, progress, profile.
                    3. Mock-ups of these screens in one style.
                    4. At least 3 components with variants (a button, a course card, an input field).
                    5. A prototype where you can walk through "open the app → pick a course → take a lesson".

                    ## How to hand in
                    A link to the Figma file (access "can view") in the comment and a PDF or PNG of the screens.

                    > Grading: scenario logic (30), visual neatness (25), components and Auto Layout (25), persona and reasoning (20).
                    """)),

            new("Module 3. Design systems and testing",
                L("Principles of visual design", """
                    Four principles make any screen tidier, even if you're not an artist.

                    ## 1. Contrast
                    The important thing must stand out: by size, colour, weight. One main button per screen; the rest are calmer.

                    ## 2. Alignment
                    Every element lines up with an invisible line. Use a grid: 4 columns on a phone, 12 on a computer.

                    ## 3. Repetition
                    Similar elements look the same: all cards with one radius, all headings of one size.

                    ## 4. Proximity
                    Related things sit close together; unrelated ones further apart. A field's label is closer to its own field than to the next one.

                    ## Typography
                    - 1–2 fonts for the whole product.
                    - A size scale: for example 12 / 14 / 16 / 20 / 28 / 36.
                    - Line length of text — 50–75 characters.
                    - Line height for body text — about 1.5.

                    ## Colour
                    The brand's main colour, neutral greys and 4 status colours: success (green), error (red), warning (orange), info (blue).

                    > Check text contrast: at least 4.5:1 against the background (the WCAG AA standard). Otherwise text is hard to read in sunlight and for people with weak eyesight.
                    """),
                L("What is a design system", """
                    A design system is a shared language of designers and developers: a set of rules, components and code from which the whole product is assembled.

                    ## A UI kit and a design system are not the same
                    - **UI kit** — a component library in Figma: buttons, fields, cards.
                    - **Design system** — a UI kit **plus** rules (when to use which button), tokens, documentation and the same components in code.

                    ## What it is made of
                    1. **Tokens** — base values: colours (`primary-600 = #7C3AED`), spacing, radii, shadows, fonts.
                    2. **Components** — buttons, fields, badges, dialogs, with all their states.
                    3. **Patterns** — ready solutions: a sign-in form, an empty state, a table with filters.
                    4. **Documentation** — when and how to use things.

                    ## Why
                    - New screens come together faster.
                    - The product looks consistent even when 20 people build it.
                    - Change the main colour in a token, and it changes everywhere.

                    > Start small: colours, fonts, spacing and the 5 main components. A design system grows with the product.
                    """, "YLo6g58vUm0", "15:43"),
                L("Usability testing", """
                    A usability test means watching a real person do a task in your prototype. It's the fastest way to find where the interface is unclear.

                    ## How to run one
                    1. **Write the tasks**: "Find an SQL course and enrol in it."
                    2. **Find 5 participants** from the target audience. Five people uncover about 85% of the problems.
                    3. **Ask them to think aloud**: what they see, what they look for, what they expect.
                    4. **Don't give hints.** If someone is stuck, ask: "What would you do now?".
                    5. **Write down**: did they manage, how long it took, where they went wrong.

                    ## What to record
                    - Task success: yes / with difficulty / no.
                    - Time taken.
                    - Quotes: "Where's the Back button?".

                    ## After the test
                    List the problems and rate each one: how often it happens × how much it gets in the way. Start fixing the most serious ones.

                    > You test the interface, not the person. Tell the participant at the start: "You can't get this wrong — we're testing the design, not you."
                    """, "LKaCtvvhbcg", "6:04"),
                QuizEn("Quiz: design systems and testing")),
        ],
        [
            M("Design systems 101", """
                A short overview of what a design system is made of in 2025 — tokens, components, documentation — and how to start one without a big team.
                """, "oz3Ubo5T-7Y", "5:38"),
            M("Figma from scratch", """
                A quick crash course in Figma: the interface, frames, shapes, text, Auto Layout, components and prototypes. Start here if you've never opened Figma.
                """, "jQ1sfKIl50E", "13:21"),
            M("Principles of graphic design", """
                A short overview of the basic principles: contrast, repetition, alignment, proximity. A good companion to the "Principles of visual design" article.
                """, "uwNClNmekGU", "9:15"),
        ]);
}
