using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class Sql
{
    public static CourseText En => new(
        "SQL and databases", "SQL Server · PostgreSQL",
        "Database design, SELECT, JOIN and GROUP BY queries, changing data, normalization, indexes and transactions. From scratch, with clear examples.",
        ["Design tables and the relations between them", "Write queries with JOIN and GROUP BY", "Change data safely with transactions", "Speed up queries with indexes"],
        [
            new("Module 1. SQL basics",
                L("What is a database", """
                    A database is an organised store of information where a program quickly finds what it needs. Almost every site and app has one: users, orders, student grades all live in a database.

                    ## Why not just an Excel file
                    - Thousands of users work at the same time without getting in each other's way.
                    - Searching millions of rows takes milliseconds.
                    - The database enforces the rules itself: for example, it won't let you record a grade for a student who doesn't exist.

                    ## Relational databases and SQL
                    The most common databases are **relational**: data lives in tables, and the tables are linked. Examples: PostgreSQL, MySQL, SQL Server, SQLite.

                    You talk to them in **SQL** (Structured Query Language). You describe *what* you want, and the database decides *how* to find it.
                    ```sql
                    SELECT name FROM students WHERE group_name = 'IT-2101';
                    ```
                    > You can read that line almost as English: "select the names from the students table where the group is IT-2101".
                    """, "OqjJjpjDRLc", "7:54"),
                L("Tables, rows, columns", """
                    A database table looks like an Excel table, but stricter: every column has a data type set in advance.

                    ## What a table is made of
                    - **Column (field)** — one property: name, email, date of birth.
                    - **Row (record)** — one object: a specific student.
                    - **Primary key** (`PRIMARY KEY`) — the row's unique number, usually `id`. No two are the same.

                    ## Create a table
                    ```sql
                    CREATE TABLE students (
                        id         INT PRIMARY KEY,
                        name       VARCHAR(100) NOT NULL,
                        email      VARCHAR(255) UNIQUE,
                        group_name VARCHAR(20),
                        birth_date DATE
                    );
                    ```

                    ## Common data types
                    - `INT` — whole numbers (age, quantity).
                    - `DECIMAL(10,2)` — money and exact fractions.
                    - `VARCHAR(n)` — a string of up to n characters.
                    - `TEXT` — long text.
                    - `DATE`, `TIMESTAMP` — a date, and a date with time.
                    - `BOOLEAN` — yes/no.

                    > `NOT NULL` forbids an empty value and `UNIQUE` forbids repeats. Such constraints stop bad data before it even reaches the database.
                    """, "kbKty5ZVKMY", "17:39"),
                L("SELECT, WHERE, ORDER BY", """
                    `SELECT` is the most common SQL command. It changes nothing; it only reads data.

                    ## Pick columns
                    ```sql
                    SELECT name, email FROM students;   -- the columns you need
                    SELECT * FROM students;             -- all columns
                    ```

                    ## Filter rows — WHERE
                    ```sql
                    SELECT name FROM students
                    WHERE group_name = 'IT-2101' AND birth_date >= '2005-01-01';
                    ```
                    Operators: `=`, `<>` (not equal), `>`, `<`, `>=`, `<=`, `AND`, `OR`, `NOT`.
                    - `BETWEEN 70 AND 90` — a range.
                    - `IN ('IT-2101', 'IT-2102')` — one of a list.
                    - `LIKE 'A%'` — starts with "A".
                    - `IS NULL` — the value is not filled in (`= NULL` doesn't work!).

                    ## Sort — ORDER BY
                    ```sql
                    SELECT name, score FROM results
                    ORDER BY score DESC, name ASC
                    LIMIT 10;
                    ```
                    `DESC` — descending, `ASC` — ascending (the default). `LIMIT` keeps the first N rows (in SQL Server — `SELECT TOP 10`).

                    > The parts of a query always come in one order: SELECT → FROM → WHERE → ORDER BY → LIMIT.
                    """, "eRWOdpludPM", "12:57"),
                QuizEn("Quiz: SQL basics")),

            new("Module 2. Relations and JOIN",
                L("Foreign keys", """
                    It is convenient to keep data in different tables and link them. The link is a **foreign key** (`FOREIGN KEY`) — a column that points to an `id` in another table.

                    ## Example: students and grades
                    ```sql
                    CREATE TABLE grades (
                        id         INT PRIMARY KEY,
                        student_id INT NOT NULL REFERENCES students(id),
                        subject    VARCHAR(100),
                        score      INT CHECK (score BETWEEN 0 AND 100)
                    );
                    ```
                    Now the database won't let you give a grade to a student with `id = 999` if there is no such student.

                    ## Kinds of relations
                    - **One to one** — a student has one student card.
                    - **One to many** — a student has many grades. The most common relation.
                    - **Many to many** — a student takes many courses and a course has many students. You need a pivot table `enrollments (student_id, course_id)`.

                    ## What happens on delete
                    - `ON DELETE CASCADE` — delete a student and their grades go too.
                    - `ON DELETE RESTRICT` — you can't delete a student while they still have grades.

                    > Why split data? If a student's name is stored in one place, you change it once and it never gets out of sync across ten tables.
                    """, "B5r8CcTUs5Y", "8:25"),
                L("INNER, LEFT, RIGHT JOIN", """
                    JOIN glues rows from two tables by a condition, usually "foreign key = primary key".

                    ## INNER JOIN — only matches
                    ```sql
                    SELECT s.name, g.subject, g.score
                    FROM students s
                    INNER JOIN grades g ON g.student_id = s.id;
                    ```
                    Students without grades won't be in the result.

                    ## LEFT JOIN — everything on the left
                    ```sql
                    SELECT s.name, g.score
                    FROM students s
                    LEFT JOIN grades g ON g.student_id = s.id;
                    ```
                    Every student is included. Those without grades get `NULL` in `score`.

                    ## Find the "empty" ones
                    ```sql
                    SELECT s.name
                    FROM students s
                    LEFT JOIN grades g ON g.student_id = s.id
                    WHERE g.id IS NULL;     -- students without a single grade
                    ```

                    ## How to choose
                    - You only need pairs — `INNER JOIN`.
                    - You need every record from the main table — `LEFT JOIN`.
                    - `RIGHT JOIN` is the same as LEFT with the tables swapped. People usually write LEFT.

                    > The short table names (`s`, `g`) are aliases. They shorten the query and are required when two tables have columns with the same name, such as `id`.
                    """, "9yeOJ0ZMUYw", "10:26"),
                L("GROUP BY and HAVING", """
                    Grouping answers "how many?", "on average?", "the maximum?" per group: the average score of each group, the number of students on each course.

                    ## Aggregate functions
                    `COUNT()` — count, `SUM()` — sum, `AVG()` — average, `MIN()` / `MAX()` — minimum and maximum.

                    ## GROUP BY
                    ```sql
                    SELECT s.group_name, AVG(g.score) AS avg_score, COUNT(*) AS grades
                    FROM students s
                    JOIN grades g ON g.student_id = s.id
                    GROUP BY s.group_name
                    ORDER BY avg_score DESC;
                    ```
                    Each row of the result is one group.

                    ## HAVING — filter groups
                    ```sql
                    SELECT student_id, AVG(score) AS avg_score
                    FROM grades
                    GROUP BY student_id
                    HAVING AVG(score) < 60;      -- who is falling behind
                    ```

                    ## WHERE or HAVING?
                    - `WHERE` filters **rows before** grouping.
                    - `HAVING` filters **groups after** grouping.

                    > Rule: everything in SELECT without an aggregate function must also be in GROUP BY. Otherwise the database doesn't know which value to show.
                    """, "VQf0V6Wwbf4", "7:57"),
                QuizEn("Quiz: JOIN and grouping"),
                L("Practice: grade report", """
                    Write SQL queries for a group's grade report.

                    ## Source tables
                    `students (id, name, group_name)`, `courses (id, title)`, `grades (id, student_id, course_id, score, graded_at)`.

                    ## Queries
                    1. Each student's average score, sorted descending.
                    2. The average score per course and the number of grades.
                    3. Students without a single grade (LEFT JOIN).
                    4. Students with an average score below 60 (HAVING).
                    5. The best student of each group.

                    ## How to hand in
                    A `.sql` file with all the queries and a comment before each one saying what it calculates.

                    > Grading: correct results (60), clear aliases and formatting (20), comments (20).
                    """)),

            new("Module 3. Changing data and design",
                L("INSERT, UPDATE, DELETE", """
                    Three commands change data: add, change, delete.

                    ## INSERT — add
                    ```sql
                    INSERT INTO students (id, name, group_name)
                    VALUES (1, 'Aidana', 'IT-2101'),
                           (2, 'Timur',  'IT-2102');
                    ```

                    ## UPDATE — change
                    ```sql
                    UPDATE students
                    SET group_name = 'IT-2102'
                    WHERE id = 1;
                    ```

                    ## DELETE — delete
                    ```sql
                    DELETE FROM grades WHERE score IS NULL;
                    ```

                    > The most dangerous beginner mistake is forgetting `WHERE` in UPDATE or DELETE. Then **every** row of the table is changed or deleted. First write a `SELECT` with the same `WHERE` and make sure it finds exactly the rows you mean.

                    ## Useful
                    - `INSERT INTO ... SELECT ...` — copy rows from another table.
                    - `TRUNCATE TABLE logs` — quickly empty the whole table.
                    - In PostgreSQL `RETURNING id` gives back the new record's number right away.
                    """, "YOjy9rpneNY", "25:51"),
                L("Normalization", """
                    Normalization is a way to spread data across tables so nothing is repeated or contradicts itself.

                    ## The problem
                    Table `orders(id, client_name, client_phone, product, price)`: the client's phone repeats in every order. If the client changes their number you have to change hundreds of rows, and if you miss one the data starts contradicting itself.

                    ## Three normal forms in plain words
                    1. **1NF** — one value per cell. Not "Python, SQL" in one cell, but separate rows.
                    2. **2NF** — every column depends on the whole key, not on part of it.
                    3. **3NF** — columns depend only on the key, not on each other. The phone depends on the client, not the order, so it belongs in the `clients` table.

                    ## After normalization
                    ```sql
                    clients  (id, name, phone)
                    products (id, title, price)
                    orders   (id, client_id, created_at)
                    order_items (order_id, product_id, quantity)
                    ```

                    > In practice 3NF is usually enough. Sometimes data is duplicated on purpose (denormalized) to speed up reports, but that is a deliberate decision, not an accident.
                    """, "GFQaEYEc8_8", "28:34"),
                L("Designing a database in 5 steps", """
                    Before writing `CREATE TABLE`, spend ten minutes thinking on paper.

                    ## Steps
                    1. **List the entities** — the nouns in the task: student, course, grade, teacher.
                    2. **Their properties**: a student has a name, an email, a group.
                    3. **Find the relations**: student ↔ course is many to many, so you need an `enrollments` table.
                    4. **Choose keys**: an `id` in every table, foreign keys for the relations.
                    5. **Check for repeats**: if the same value is stored in two places, move it into its own table.

                    ## Example for a learning platform
                    ```sql
                    teachers    (id, name, email)
                    courses     (id, title, teacher_id → teachers.id)
                    students    (id, name, email, group_name)
                    enrollments (student_id → students.id, course_id → courses.id, enrolled_at)
                    grades      (id, student_id, course_id, score, graded_at)
                    ```

                    > Draw the schema (an ER diagram) in dbdiagram.io or draw.io. Design mistakes show up on a picture straight away.
                    """),
                QuizEn("Quiz: changing data and normalization")),

            new("Module 4. Indexes and transactions",
                L("Indexes", """
                    An index is like the alphabetical index at the back of a book. Without it the database reads the table row by row; with it, it jumps straight to the right place.

                    ## Create an index
                    ```sql
                    CREATE INDEX ix_students_email ON students (email);
                    ```
                    Now `WHERE email = 'a@uni.kz'` over a million rows runs in milliseconds.

                    ## When you need an index
                    - Columns you often search by (`WHERE`).
                    - Foreign keys used in a `JOIN`.
                    - Columns used for sorting (`ORDER BY created_at`).

                    ## When it hurts
                    - The table is small — the database reads it quickly anyway.
                    - The table changes very often: every INSERT/UPDATE also updates the indexes.
                    - A column with two or three values (such as `is_active`) — an index barely helps.

                    ## Check that the index is used
                    ```sql
                    EXPLAIN SELECT * FROM students WHERE email = 'a@uni.kz';
                    ```
                    > Primary keys and `UNIQUE` create an index automatically; you don't need to add one by hand.
                    """, "Jemuod4wKWo", "5:13"),
                L("Transactions", """
                    A transaction is a group of commands that runs on an "all or nothing" basis.

                    ## The classic example: a money transfer
                    ```sql
                    BEGIN;
                    UPDATE accounts SET balance = balance - 5000 WHERE id = 1;
                    UPDATE accounts SET balance = balance + 5000 WHERE id = 2;
                    COMMIT;
                    ```
                    If the server crashes between the two UPDATEs, without a transaction the money simply vanishes. With a transaction the database rolls back the first change.

                    `ROLLBACK` cancels everything done after `BEGIN`.

                    ## ACID — four guarantees
                    - **Atomicity** — all or nothing.
                    - **Consistency** — after the transaction every database rule still holds.
                    - **Isolation** — parallel transactions don't see each other's half-finished data.
                    - **Durability** — after COMMIT the data survives even a power cut.

                    > Use a transaction whenever several changes only make sense together: an order plus a stock write-off, a grade plus the XP it awards.
                    """, "wHUOeXbZCYA", "9:46"),
                QuizEn("Quiz: indexes and transactions")),
        ],
        [
            M("Database normalization", """
                Normal forms explained step by step, with tables before and after normalization.

                Watch it after the "Normalization" lesson if you want to go deeper.
                """, "J-drts33N8g", "11:42"),
            M("SQL JOIN cheat sheet", """
                Tables for the examples: `students (id, name)` and `grades (id, student_id, score)`.

                ## INNER JOIN — only pairs
                ```sql
                SELECT s.name, g.score
                FROM students s
                JOIN grades g ON g.student_id = s.id;
                ```

                ## LEFT JOIN — every student, even without grades
                ```sql
                SELECT s.name, g.score            -- no grades → score = NULL
                FROM students s
                LEFT JOIN grades g ON g.student_id = s.id;
                ```

                ## Only those without a pair
                ```sql
                SELECT s.name
                FROM students s
                LEFT JOIN grades g ON g.student_id = s.id
                WHERE g.id IS NULL;
                ```

                ## FULL JOIN — every row of both tables
                ```sql
                SELECT s.name, g.score
                FROM students s
                FULL JOIN grades g ON g.student_id = s.id;   -- not in MySQL: use a UNION of two LEFT JOINs
                ```

                ## Several tables in a row
                ```sql
                SELECT s.name, c.title, g.score
                FROM grades g
                JOIN students s ON s.id = g.student_id
                JOIN courses  c ON c.id = g.course_id;
                ```

                > Put conditions on the right-hand table of a LEFT JOIN in `ON`, not in `WHERE`. Otherwise rows without a pair are filtered out and the LEFT JOIN turns into an INNER one.
                """, meta: "4 min read"),
            M("SQL cheat sheet", """
                ## Reading
                ```sql
                SELECT columns FROM table
                JOIN other ON condition
                WHERE row filter
                GROUP BY group
                HAVING group filter
                ORDER BY column DESC
                LIMIT 10;
                ```

                ## Changing
                ```sql
                INSERT INTO t (a, b) VALUES (1, 'x');
                UPDATE t SET a = 2 WHERE id = 1;
                DELETE FROM t WHERE id = 1;
                ```

                ## Structure
                ```sql
                CREATE TABLE t (id INT PRIMARY KEY, name VARCHAR(100) NOT NULL);
                ALTER TABLE t ADD COLUMN email VARCHAR(255);
                CREATE INDEX ix_t_email ON t (email);
                ```

                > The order a query runs in: FROM → JOIN → WHERE → GROUP BY → HAVING → SELECT → ORDER BY → LIMIT. That's why an alias from SELECT can't be used in WHERE.
                """, meta: "5 min read"),
        ]);
}
