using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class PythonData
{
    public static CourseText En => new(
        "Python for data analysis", "Pandas · NumPy · Matplotlib",
        "Loading, cleaning, analysing and visualising data with Python, Pandas and Jupyter Notebook. On real examples: sales, grades, surveys.",
        ["Work in Jupyter Notebook", "Load and clean data in Pandas", "Group and merge tables", "Build charts in Matplotlib and Seaborn", "Draw conclusions from data"],
        [
            new("Module 1. Pandas",
                L("Jupyter Notebook — the analyst's workspace", """
                    Jupyter Notebook is a "notebook" where code, results, charts and explanations sit side by side. Analysts work in it every day.

                    ## How to install
                    The easiest way is Anaconda: it already includes Python, Jupyter, Pandas and Matplotlib. Or, with nothing to install, Google Colab in the browser.
                    ```bash
                    pip install notebook pandas matplotlib seaborn
                    jupyter notebook
                    ```

                    ## Cells
                    - **Code** — Python code. Run it with `Shift + Enter`.
                    - **Markdown** — text with headings and lists: notes on your analysis.

                    ```python
                    import pandas as pd
                    df = pd.read_csv('sales.csv')
                    df.head()        # the last line of a cell is displayed automatically
                    ```

                    ## Good habits
                    - Import libraries in the first cell.
                    - Before handing in, restart the notebook: **Kernel → Restart & Run All**. If everything runs top to bottom without errors, the work is reproducible.

                    > Variables live while the kernel runs. If you run cells out of order you can get a result that won't happen again.
                    """, "HW29067qVWk", "30:20"),
                L("DataFrame and Series", """
                    Pandas is the main library for working with tables in Python. It has two core objects.

                    - **Series** — one column: values with labels (an index).
                    - **DataFrame** — a table: several Series sharing one index.

                    ## Create and load
                    ```python
                    import pandas as pd

                    df = pd.DataFrame({
                        'name':  ['Aidana', 'Timur', 'Yerlan'],
                        'group': ['IT-1', 'IT-2', 'IT-1'],
                        'score': [92, 67, 81],
                    })
                    sales = pd.read_csv('sales.csv')          # or pd.read_excel('sales.xlsx')
                    ```

                    ## A first look at the data
                    ```python
                    df.head()        # the first 5 rows
                    df.shape         # (rows, columns)
                    df.info()        # column types and missing values
                    df.describe()    # mean, min, max of the numbers
                    ```

                    ## Selecting data
                    ```python
                    df['score']                       # a column (Series)
                    df[['name', 'score']]             # several columns
                    df[df['score'] > 80]              # filter rows
                    df.loc[0, 'name']                 # by label
                    df.sort_values('score', ascending=False)
                    ```
                    > Combine conditions with `&` (and) and `|` (or), each in brackets: `df[(df.score > 80) & (df.group == 'IT-1')]`.
                    """, "zmdjNSmRXF4", "33:35"),
                L("Cleaning data", """
                    Real data is always "dirty": missing values, duplicates, typos, numbers stored as text. Analysts spend up to 80% of their time cleaning, and that's normal.

                    ## Missing values
                    ```python
                    df.isna().sum()                         # how many are missing in each column
                    df = df.dropna(subset=['price'])        # drop rows without a price
                    df['city'] = df['city'].fillna('Not given')
                    df['age'] = df['age'].fillna(df['age'].median())
                    ```

                    ## Duplicates
                    ```python
                    df.duplicated().sum()
                    df = df.drop_duplicates()
                    ```

                    ## Types and text
                    ```python
                    df['price'] = pd.to_numeric(df['price'], errors='coerce')   # "abc" becomes NaN
                    df['date']  = pd.to_datetime(df['date'])
                    df['city']  = df['city'].str.strip().str.title()           # " almaty " → "Almaty"
                    ```

                    ## Cleaning checklist
                    1. Look at `info()` and `describe()`.
                    2. Deal with missing values: drop or fill them.
                    3. Remove duplicates.
                    4. Fix the types: numbers, dates.
                    5. Find outliers: a price of −500 or an age of 230.

                    > Don't drop rows with missing values blindly: sometimes half the data disappears that way. First count how much you lose.
                    """, "Ck0QgwiCEIs", "8:57"),
                QuizEn("Quiz: Pandas")),

            new("Module 2. Visualisation",
                L("Charts in Matplotlib", """
                    A good chart explains data faster than a hundred-row table. Matplotlib is Python's basic charting library.

                    ## The main charts
                    ```python
                    import matplotlib.pyplot as plt

                    plt.plot(months, revenue, marker='o')      # line — change over time
                    plt.bar(cities, sales)                     # bars — comparing categories
                    plt.hist(scores, bins=10)                  # histogram — distribution
                    plt.scatter(hours, scores)                 # points — relation of two values
                    ```

                    ## Labels are a must
                    ```python
                    plt.title('Revenue by month, 2026')
                    plt.xlabel('Month')
                    plt.ylabel('Revenue, million ₸')
                    plt.grid(alpha=.3)
                    plt.show()
                    ```

                    ## Straight from Pandas
                    ```python
                    df.groupby('city')['price'].sum().plot(kind='bar')
                    ```

                    ## Which chart to choose
                    - How did it change over time? → a line.
                    - Who has more? → bars (sorted).
                    - How are the values spread? → a histogram.
                    - Are two values related? → a scatter plot.

                    > Use a pie chart only when there are few parts (up to 5) and the share of the whole matters. Otherwise bars read better.
                    """, "7Lc2AxiM17o", "30:51"),
                L("Seaborn: good-looking charts fast", """
                    Seaborn is built on top of Matplotlib. It draws statistical charts in one line, and they look tidy right away.

                    ```python
                    import seaborn as sns
                    sns.set_theme(style='whitegrid')

                    sns.histplot(data=df, x='score', hue='group')            # distribution by group
                    sns.boxplot(data=df, x='group', y='score')               # median, spread, outliers
                    sns.scatterplot(data=df, x='hours', y='score', hue='group')
                    sns.heatmap(df.corr(numeric_only=True), annot=True, cmap='Purples')
                    ```

                    ## Why a boxplot is useful
                    The "box" shows the median and the middle half of the values, the "whiskers" the spread, and the dots the outliers. At a glance you see which group scores higher and more steadily.

                    ## A correlation heatmap
                    A number from −1 to 1 shows how much two values move together. 0.8 between "study hours" and "score" is a strong relation.

                    > Correlation is not causation. Ice-cream sales and sunburns rise together, but both have one cause: the heat.
                    """, "ooqXQ37XHMM", "22:38"),
                QuizEn("Quiz: visualisation"),
                L("Practice: sales analysis", """
                    Analyse an online shop's sales and present your conclusions in a Jupyter Notebook.

                    ## Data
                    Take any open sales dataset (for example, "Superstore Sales" on Kaggle) or generate your own: date, city, category, product, quantity, price.

                    ## What to do
                    1. Load and clean the data: missing values, duplicates, types.
                    2. Calculate revenue (`quantity × price`).
                    3. Find the top 5 products and cities by revenue.
                    4. Plot revenue by month.
                    5. Plot revenue by category and write 3–5 conclusions in text.

                    ## How to hand in
                    An `.ipynb` file that runs top to bottom without errors.

                    > Grading: data cleaning (25), calculations and grouping (30), charts with labels (25), conclusions (20).
                    """)),

            new("Module 3. Data analysis",
                L("Grouping: groupby", """
                    `groupby` is the analyst's main tool. It splits a table into groups, computes something for each and combines the result back.

                    ## The "split — apply — combine" pattern
                    ```python
                    df.groupby('city')['price'].sum()                  # revenue by city
                    df.groupby('group')['score'].mean().round(1)       # average score by group
                    df.groupby(['city', 'category'])['qty'].sum()      # by two keys
                    ```

                    ## Several metrics at once
                    ```python
                    df.groupby('city').agg(
                        orders=('order_id', 'count'),
                        revenue=('price', 'sum'),
                        avg_check=('price', 'mean'),
                    ).sort_values('revenue', ascending=False)
                    ```

                    ## A pivot table
                    ```python
                    pd.pivot_table(df, index='city', columns='month',
                                   values='price', aggfunc='sum', fill_value=0)
                    ```
                    This is the same as a pivot table in Excel.

                    > If you know SQL, `groupby` is `GROUP BY`, and a filter after it is `HAVING`.
                    """, "VRmXto2YA2I", "11:05"),
                L("Combining tables: merge", """
                    Data often lives in different files: orders in one, clients in another. `merge` joins them by a shared column, like JOIN in SQL.

                    ```python
                    orders  = pd.read_csv('orders.csv')     # order_id, client_id, total
                    clients = pd.read_csv('clients.csv')    # client_id, name, city

                    full = orders.merge(clients, on='client_id', how='left')
                    ```

                    ## The how parameter
                    - `inner` — only matches (the default).
                    - `left` — every row of the left table.
                    - `right` — every row of the right one.
                    - `outer` — every row of both.

                    ## If the columns have different names
                    ```python
                    orders.merge(clients, left_on='customer', right_on='client_id')
                    ```

                    ## Stack tables on top of each other
                    ```python
                    year = pd.concat([jan, feb, mar], ignore_index=True)
                    ```

                    > Always check the row count after a merge. If it grew, the key repeats in the right table and rows got multiplied.
                    """, "TPivN7tpdwc", "22:09"),
                L("Drawing conclusions from data", """
                    An analysis is valuable not for its charts but for conclusions you can act on.

                    ## The formula of a good conclusion
                    **Fact + comparison + what it means for the business.**
                    - Bad: "Almaty revenue is 12 million".
                    - Good: "Almaty brings 45% of revenue, twice as much as Astana; but its average order is 15% lower — worth checking the discounts".

                    ## Questions to ask the data
                    1. What is the largest / the smallest?
                    2. How did it change over time? Is there seasonality?
                    3. How do the groups differ (cities, categories, cohorts)?
                    4. Are there anomalies and outliers? A mistake or reality?

                    ## How to present a report
                    - At the top — 3 main conclusions, one sentence each.
                    - Under each — the chart that proves it.
                    - At the end — recommendations: what to do next.

                    > Test yourself with "So what?". If someone can answer a conclusion with "so what?", it isn't finished yet.
                    """),
                QuizEn("Quiz: data analysis")),
        ],
        [
            M("Pandas: working with a DataFrame", """
                Select a column: `df['price']`. Filter rows: `df[df.price > 1000]`. Group: `df.groupby('city').price.mean()`.

                Method chains read top to bottom, so the analysis is easy to repeat:
                ```python
                (df
                 .dropna(subset=['price'])
                 .query('price > 0')
                 .assign(revenue=lambda d: d.qty * d.price)
                 .groupby('city', as_index=False)['revenue'].sum()
                 .sort_values('revenue', ascending=False))
                ```
                """, meta: "12 min read"),
            M("NumPy basics", """
                NumPy is a library for fast calculations on arrays of numbers. Pandas is built on it.

                Watch it if you want to understand why vector operations (`a * 2` for the whole array at once) are hundreds of times faster than loops.
                """, "QUT1VHiLmmI", "58:09"),
            M("Pandas on a real dataset", """
                Every main Pandas feature on real data: from loading to grouping and charts. A great review of the whole course.
                """, "2uvysYbKdjM", "1:34:11"),
        ]);
}
