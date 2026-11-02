namespace Game1.Data;

// English versions of the quiz questions (Python, UI/UX, algorithms, machine learning).
public static partial class TestSeed
{
    private static Dictionary<string, Tq[]> En2 => new()
    {
        ["Тест: Pandas"] =
        [
            new("How do you load a CSV into Pandas?", "Pandas", "pd.read_csv reads the file into a DataFrame.", ["pd.read_csv('data.csv')", "pd.open('data.csv')", "pd.load('data.csv')", "csv.read('data.csv')"]),
            new("What does df.head() show?", "Pandas", "head() returns the first 5 rows (or as many as you ask for).", ["The column names", "The first rows of the table", "The last rows", "The data types"]),
            new("How do you drop rows with missing values?", "Cleaning", "dropna() drops rows that contain NaN; fillna() fills the gaps.", ["df.clean()", "df.fillna()", "df.dropna()", "df.remove()"]),
            new("How do you get the average price per city?", "Grouping", "groupby groups the rows, then mean() averages each group.", ["df.price.mean('city')", "df.mean().city", "df.sort('city').price", "df.groupby('city').price.mean()"]),
            new("Which chart best shows how values are distributed?", "Visualisation", "A histogram shows how often values fall into different ranges.", ["A pie chart", "A histogram", "A line chart", "A table"]),
            new("How do you keep the rows where score is above 80?", "Pandas", "A boolean mask inside square brackets keeps the matching rows.", ["df.score > 80", "df.filter(80)", "df.where('score > 80')", "df[df['score'] > 80]"]),
            new("How do you fill missing values in the age column with the median?", "Cleaning", "fillna puts a value in place of NaN; median() computes the column's median.", ["df['age'].dropna()", "df['age'].fillna(df['age'].median())", "df['age'].replace(0)", "df.median('age')"]),
            new("What does df.info() show?", "Pandas", "info() shows the column types, the number of non-empty values and memory use.", ["Column types and the number of non-empty values", "The first 5 rows", "The mean of each column", "A chart of the data"]),
        ],
        ["Тест: визуализация"] =
        [
            new("Which chart best shows revenue changing by month?", "Charts", "Change over time is best shown with a line.", ["A line chart", "A pie chart", "A heatmap", "A histogram"]),
            new("Which chart shows the relation between study hours and score?", "Charts", "A scatter plot shows how two values are related.", ["A pie chart", "Bars by city", "A scatter plot", "A line by month"]),
            new("What does a boxplot show?", "Seaborn", "The median, the spread of the middle half of values, the whiskers and the outliers.", ["Only the mean", "The median, the spread and the outliers", "The number of rows", "Correlation"]),
            new("When is a pie chart appropriate?", "Charts", "When there are few parts (up to 5) and the share of the whole matters; otherwise bars read better.", ["Always", "When there are more than 20 categories", "For change over time", "When there are few parts and the share of the whole matters"]),
            new("What must every chart have?", "Charts", "A title and axis labels with units.", ["A title and axis labels", "Animation", "At least 5 colours", "A 3D effect"]),
            new("A correlation of 0.85 between \"study hours\" and \"score\" means…", "Correlation", "A strong positive relation: more hours, higher score. It doesn't prove the cause.", ["No relation", "A strong negative relation", "A strong positive relation", "85% of students passed"]),
            new("How do you build a bar chart straight from Pandas?", "Pandas", "A Series/DataFrame can plot itself with .plot(kind='bar').", ["df.bar()", "df.groupby('city')['price'].sum().plot(kind='bar')", "plt.pandas(df)", "sns.pandas()"]),
            new("What does hue='group' do in a Seaborn chart?", "Seaborn", "hue colours the data by category — each group gets its own colour.", ["Changes the theme", "Removes the groups", "Sorts the X axis", "Colours the data by group"]),
        ],
        ["Тест: анализ данных"] =
        [
            new("What does df.groupby('city')['price'].sum() do?", "groupby", "groupby splits the table into groups by city and sums the price in each.", ["Sorts by city", "Removes duplicate cities", "Sums the prices for each city", "Counts the cities"]),
            new("Which merge parameter keeps every row of the left table?", "merge", "how='left' — like LEFT JOIN in SQL.", ["how='inner'", "how='left'", "how='right'", "how='cross'"]),
            new("After a merge there are more rows than before. What's most likely?", "merge", "If the key repeats in the right table, each left row is multiplied.", ["The key repeats in the right table", "Pandas added empty rows", "That's always normal", "Duplicates were removed"]),
            new("Which method stacks tables on top of each other?", "concat", "pd.concat([a, b]) puts tables one under another; merge joins by a key.", ["merge", "join", "groupby", "concat"]),
            new("What does pd.pivot_table do?", "Pivot tables", "pivot_table builds a pivot table, like in Excel: rows, columns and an aggregate.", ["Rotates a chart", "Builds a pivot table", "Removes missing values", "Saves to Excel"]),
            new("Which conclusion from the data is the most useful?", "Conclusions", "A good conclusion: a fact + a comparison + what it means for a decision.", ["Almaty revenue is 12 million", "There's a lot of data", "Almaty brings 45% of revenue, but its average order is 15% lower — worth checking the discounts", "The chart looks nice"]),
            new("How is correlation different from causation?", "Conclusions", "Two values can rise together because of a common cause; correlation doesn't prove one causes the other.", ["No difference", "Correlation always means a cause", "Causation is measured from −1 to 1", "Correlation shows a relation, not a cause"]),
            new("Which agg call computes the sum and the mean at once?", "groupby", "agg takes several functions or named aggregates.", ["df.sum().mean()", "df.groupby('city')['price'].agg(['sum', 'mean'])", "df.pivot('sum')", "df.merge('mean')"]),
        ],
        ["Тест: исследование пользователей"] =
        [
            new("Which question is better to ask in an interview?", "Interviews", "Questions about real past experience give honest answers; questions about a hypothetical future get polite \"yes\".", ["Would you like our app?", "Tell me how you prepared for your last exam", "Reminders are handy, right?", "How much would you pay?"]),
            new("How many interviews are usually enough to see repeating problems?", "Interviews", "In qualitative research answers start repeating after 5–8 conversations.", ["5–8", "1", "500", "10,000"]),
            new("What is a persona?", "Personas", "A persona is a composite portrait of a user based on research: goals, pains, context.", ["A real user with passport details", "The whole target audience", "A composite portrait of a user based on research", "A profile avatar"]),
            new("What does a Customer Journey Map show?", "CJM", "A CJM is the user's path by stages: actions, thoughts, emotions, touchpoints and pains.", ["The database structure", "An office map", "A sprint plan", "The user's steps to a goal, their emotions and pains"]),
            new("How does qualitative research differ from quantitative?", "Methods", "Qualitative (interviews) answers \"why?\", quantitative (surveys, analytics) answers \"how many?\".", ["Qualitative costs more", "Qualitative answers \"why?\", quantitative \"how many?\"", "They're the same", "Quantitative is done with 5 people"]),
            new("What is a user story?", "Scenarios", "The format: \"As a <who>, I want <what> so that <why>\".", ["A user's biography", "An app store review", "\"As a <who>, I want <what> so that <why>\"", "A screenshot"]),
            new("Why not create 10 personas?", "Personas", "The team stops relying on them; 2–3 personas are usually enough.", ["The team stops relying on them", "A standard forbids it", "Personas are expensive to print", "Figma supports only three"]),
            new("The interviewer's main rule:", "Interviews", "Listen more, talk less: the user will tell you the important things.", ["Ask as many questions as possible in 5 minutes", "Listen more, talk less", "Show your prototype first", "Argue with the user"]),
        ],
        ["Тест: прототипы в Figma"] =
        [
            new("How is a wireframe different from a mock-up?", "Prototypes", "A wireframe is a grey skeleton of the structure; a mock-up is the final look.", ["No difference", "A wireframe is a colourless skeleton, a mock-up the final look", "A mock-up is clickable", "Wireframes are made in code"]),
            new("Which shortcut turns on Auto Layout?", "Auto Layout", "Shift + A wraps the selected elements in Auto Layout.", ["Ctrl + K", "Shift + R", "Shift + A", "Alt + L"]),
            new("What does Hug contents do?", "Auto Layout", "The frame fits its content — a button as wide as its text.", ["Fits the size to the content", "Stretches to full width", "Fixes the size", "Hides the content"]),
            new("What happens when you change the main component?", "Components", "All its instances update automatically.", ["Nothing", "The instances are deleted", "Only it changes", "All instances change"]),
            new("What are variants for?", "Components", "They combine a component's states: Default, Hover, Disabled and so on.", ["For page animation", "To keep a component's states in one place", "For PDF export", "For comments"]),
            new("Which spacing is most convenient in an interface?", "Grid", "Multiples of 4 or 8 — the interface looks tidy and is easy to bring into code.", ["Multiples of 4 or 8", "Random", "Only 1 px", "Multiples of 7"]),
            new("How do you link screens into a clickable prototype?", "Prototypes", "On the Prototype tab drag a link from a button to a screen and choose On click → Navigate to.", ["On the Design tab", "By exporting to PNG", "Prototype tab: a link from a button to a screen", "Only developers can do it"]),
            new("Why show a prototype to users before development?", "Prototypes", "Fixing a prototype takes minutes; fixing a finished app takes weeks.", ["Figma requires it", "To get likes", "To check server speed", "Mistakes are cheaper to fix in a prototype than in code"]),
        ],
        ["Тест: дизайн-системы и тестирование"] =
        [
            new("How is a design system different from a UI kit?", "Design system", "A UI kit is a component library; a design system adds rules, tokens, documentation and code.", ["No difference", "A UI kit is bigger", "A design system also includes rules, tokens, documentation and code", "A design system is just colours"]),
            new("What is a design token?", "Design system", "A token is a named base value (a colour, spacing, radius) used everywhere.", ["A named base value: colour, spacing, radius", "A Figma password", "A button component", "An icon"]),
            new("How many usability test participants usually find most problems?", "Testing", "About 5 participants find roughly 85% of interface problems.", ["1", "5", "50", "500"]),
            new("A participant is stuck. What's best to do?", "Testing", "A hint spoils the result. Asking \"what would you do?\" reveals their thinking.", ["Show where to click", "End the test", "Tell them they're wrong", "Ask: \"What would you do now?\""]),
            new("What minimum text contrast does WCAG AA require?", "Visual design", "For normal text — at least 4.5:1.", ["1:1", "2:1", "4.5:1", "10:1"]),
            new("Which principle says a field's label should sit closer to its own field?", "Visual design", "Proximity: related elements sit close together.", ["Contrast", "Repetition", "Alignment", "Proximity"]),
            new("How many fonts are usually enough for a product?", "Typography", "1–2 fonts for the whole product; more looks chaotic.", ["1–2", "5–6", "One per screen", "At least 10"]),
            new("What is best to record during a usability test?", "Testing", "Success, time and the participant's quotes show where the interface is unclear.", ["Only whether they liked the design", "The participant's clothing colour", "Success, time and where the person went wrong", "Nothing, an impression is enough"]),
        ],
        ["Тест: сложность алгоритмов"] =
        [
            new("What is the complexity of finding an element in an unsorted array?", "Big O", "In the worst case you check all n elements — O(n).", ["O(1)", "O(n)", "O(log n)", "O(n²)"]),
            new("What is the complexity of binary search?", "Big O", "Each step halves the range — O(log n). It only works on sorted data.", ["O(n)", "O(1)", "O(log n)", "O(n log n)"]),
            new("How long does quicksort take on average?", "Sorting", "Quicksort is O(n log n) on average and O(n²) in the worst case (a bad pivot).", ["O(n)", "O(n²)", "O(log n)", "O(n log n)"]),
            new("Access by index in an array is…", "Data structures", "The element's address is computed at once, so access is instant — O(1).", ["O(1)", "O(n)", "O(log n)", "O(n²)"]),
            new("What is the complexity of two nested loops over n?", "Big O", "The inner loop runs n times for each of the outer loop's n iterations — n·n = O(n²).", ["O(n)", "O(2n)", "O(log n)", "O(n²)"]),
            new("What is O(3n + 100) after simplifying?", "Big O", "Constants and lower terms are dropped: O(3n + 100) = O(n).", ["O(3n)", "O(n)", "O(100)", "O(n + 100)"]),
            new("What is the main requirement of binary search?", "Binary search", "Binary search discards half at each step, which is only possible in a sorted array.", ["The array is small", "The elements are strings", "The array is sorted", "No repeats"]),
            new("Why can list.Contains inside a loop over the same list be slow?", "Complexity", "Contains on a List is O(n); inside a loop over n elements that's O(n²). HashSet gives O(1).", ["It becomes O(n²)", "Contains doesn't work in a loop", "It changes the list", "It's always O(1)"]),
        ],
        ["Тест: сортировки"] =
        [
            new("What is merge sort's worst-case complexity?", "Merge sort", "Merge sort is always O(n log n), but needs O(n) memory.", ["O(n)", "O(n log n)", "O(n²)", "O(log n)"]),
            new("When does quicksort run in O(n²)?", "Quicksort", "When the pivot is always the smallest or largest, e.g. an already sorted array with a poor pivot choice.", ["Never", "On random data", "With an unlucky choice of pivot", "When the array is short"]),
            new("What is a stable sort?", "Sorting", "Equal elements keep their original order — important when sorting by several fields.", ["Equal elements keep their original order", "A sort without bugs", "A sort in O(1)", "A sort without extra memory"]),
            new("Which sort is stable in C#?", "C#", "LINQ OrderBy is stable; Array.Sort is not.", ["Array.Sort", "List.Sort", "Bubble sort in any implementation", "LINQ OrderBy"]),
            new("What does the Partition function do in quicksort?", "Quicksort", "It rearranges elements: smaller than the pivot to the left, larger to the right, and returns the pivot's position.", ["Merges two arrays", "Arranges the elements around the pivot", "Finds the maximum", "Removes repeats"]),
            new("What is bubble sort's complexity?", "Sorting", "Two nested passes — O(n²).", ["O(n)", "O(n log n)", "O(n²)", "O(1)"]),
            new("Which step is the core of merge sort?", "Merge sort", "Merging two already sorted parts into one sorted array.", ["Merging two sorted halves", "Choosing a pivot", "Finding the minimum", "Swapping neighbours"]),
            new("How do you compare sorting speed fairly?", "Practice", "The same input data, several array sizes and timing with Stopwatch.", ["Run once on 5 elements", "Compare the code length", "Judge by eye", "Same data, different sizes, Stopwatch"]),
        ],
        ["Тест: структуры данных"] =
        [
            new("Which structure works on the LIFO principle?", "Stack", "Stack: the last element put in is taken out first, like a pile of plates.", ["Stack", "Queue", "Hash table", "Tree"]),
            new("What is the average complexity of lookup by key in a Dictionary?", "Hash tables", "The hash function points straight at the cell, so on average it's O(1).", ["O(n)", "O(1)", "O(log n)", "O(n²)"]),
            new("What is a collision in a hash table?", "Hash tables", "A collision is two different keys with the same hash landing in one cell.", ["Deleting a key", "Running out of memory", "Two different keys with the same hash", "A repeated key"]),
            new("How do you traverse a BST to get its values sorted?", "Trees", "In-order: left subtree → node → right subtree.", ["Pre-order", "Post-order", "Breadth-first", "In-order (left — node — right)"]),
            new("Which structure is needed for breadth-first graph traversal?", "Queue", "BFS takes vertices in the order they were added — it needs a queue (FIFO).", ["A stack", "A queue", "A set", "A heap"]),
            new("Why can a search tree become slow?", "Trees", "With sorted inserts the tree degenerates into a chain, and search becomes O(n).", ["It stretched into a \"stick\" from sorted inserts", "It has too many leaves", "It stores strings", "It's too balanced"]),
            new("Where is a stack used?", "Stack", "Ctrl+Z undoes the last action first — that's LIFO, a stack.", ["A print queue", "Undo with Ctrl+Z", "Lookup by key", "Sorting"]),
            new("Which C# collection checks fastest whether a number has been seen?", "Hash tables", "HashSet<T>.Contains runs in O(1) on average.", ["List<int>", "int[]", "LinkedList<int>", "HashSet<int>"]),
        ],
        ["Тест: графы и динамическое программирование"] =
        [
            new("What does breadth-first search (BFS) find in an unweighted graph?", "BFS", "BFS goes through the graph in waves and finds the path with the fewest edges.", ["The longest path", "All cycles", "The shortest path by number of edges", "A minimum spanning tree"]),
            new("Which algorithm fits the shortest path with edge weights (no negatives)?", "Dijkstra", "Dijkstra works with non-negative weights; for negative ones — Bellman–Ford.", ["BFS", "Dijkstra's algorithm", "Binary search", "Merge sort"]),
            new("What is the complexity of a BFS or DFS traversal?", "Graphs", "Every vertex and every edge is processed once — O(V + E).", ["O(1)", "O(V²·E)", "O(log V)", "O(V + E)"]),
            new("What is the main idea of dynamic programming?", "DP", "Solve the problem through smaller subproblems and remember their answers so nothing is computed twice.", ["Solve through subproblems and remember their answers", "Try every option", "Sort the data", "Use recursion only, without memory"]),
            new("You can climb 1 or 2 steps. Which formula gives the number of ways ways[i]?", "DP", "You reach step i from (i−1) or (i−2): ways[i] = ways[i−1] + ways[i−2].", ["ways[i] = 2 · i", "ways[i] = ways[i−1] · 2", "ways[i] = ways[i−1] + ways[i−2]", "ways[i] = i²"]),
            new("Why is naive recursion for Fibonacci numbers slow?", "DP", "It recomputes the same values many times — O(2ⁿ). DP remembers the answers.", ["Recursion is forbidden in C#", "The same subproblems are computed many times", "The numbers are too big", "It needs sorting"]),
            new("What is the handiest way to store a graph for BFS?", "Graphs", "An adjacency list: for each vertex, a list of its neighbours.", ["An adjacency list", "One string", "A stack of vertices", "A sorted array of edges"]),
            new("Does Dijkstra's algorithm work with negative edge weights?", "Dijkstra", "No: negative weights need the Bellman–Ford algorithm.", ["Yes, always", "Only in undirected graphs", "No, you need Bellman–Ford", "Only if there are fewer than 10 weights"]),
        ],
        ["Тест: основы ML"] =
        [
            new("Why split data into training and test sets?", "Evaluation", "A test on unseen data shows how the model will work in reality, not how well it memorised the examples.", ["To make training faster", "To have more data", "To check the model honestly on new data", "Python requires it"]),
            new("Which task is regression?", "Tasks", "Regression predicts a number (price, temperature); classification predicts a class.", ["Predict a flat's price", "Tell a cat from a dog", "Find spam", "Group customers"]),
            new("What is overfitting?", "Evaluation", "An overfitted model has memorised the training examples and does badly on new ones.", ["The model trained for too long", "The model works well on training and badly on new data", "The model didn't learn", "Too few features"]),
            new("Which metric fits regression?", "Metrics", "Mean squared error (MSE) measures how far predictions are from the real numbers.", ["Accuracy", "Precision", "Recall", "MSE"]),
            new("Which scikit-learn method trains a model?", "scikit-learn", "fit(X, y) trains the model, predict(X) makes predictions.", ["train()", "fit()", "learn()", "run()"]),
            new("Which task is classification?", "Tasks", "Classification predicts a class (a category), not a number.", ["Predict a flat's price", "Predict the temperature", "Decide whether an email is spam", "Split customers into groups without labels"]),
            new("What are features (X) in supervised learning?", "Data", "Features are the input data the model uses to predict the answer y.", ["The input data used to make a prediction", "The correct answers", "The model's errors", "Training settings"]),
            new("What does a weight of 3.5 on the hours feature mean in linear regression?", "Regression", "All else being equal, each extra hour changes the prediction by 3.5 on average.", ["The model was off by 3.5", "The feature has 3.5 values", "The feature doesn't matter", "Each hour adds 3.5 to the prediction on average"]),
        ],
        ["Тест: классификация"] =
        [
            new("What does logistic regression predict?", "Logistic regression", "It outputs the probability of a class (0 to 1), and through a threshold the class itself.", ["Any number", "The probability of belonging to a class", "Clusters", "A price"]),
            new("95% of students pass. A model always says \"will pass\". What's its accuracy?", "Metrics", "It's right 95 times out of 100 but useless: it doesn't find a single struggling student.", ["50%", "0%", "95%", "100%"]),
            new("What does recall show?", "Metrics", "Recall = TP / (TP + FN): the share of real positive cases the model found.", ["The share of real cases the model found", "The share of correct ones among those flagged", "Training speed", "Sample size"]),
            new("Which parameter limits a decision tree's overfitting?", "Trees", "max_depth limits the tree's depth so it doesn't memorise the data.", ["n_jobs", "random_state", "fit_intercept", "max_depth"]),
            new("What is a random forest?", "Ensembles", "Many trees trained on different parts of the data vote together.", ["One very deep tree", "Many trees that vote together", "A neural network", "A data cleaning method"]),
            new("Why lower logistic regression's threshold from 0.5 to 0.3 when looking for struggling students?", "Logistic regression", "The model says \"at risk\" more often — recall rises and fewer students are missed.", ["To find more students at risk", "To make training faster", "To raise precision at any cost", "The threshold can't be changed"]),
            new("What is a false alarm (FP)?", "Metrics", "A false positive: the model said \"yes\", but the truth is \"no\".", ["The model found a real case", "The model missed a real case", "The model said \"yes\" but the truth is \"no\"", "The model refused to answer"]),
            new("Which decision tree attribute shows feature importance?", "Trees", "feature_importances_ shows each feature's contribution to the tree's decisions.", ["coef_", "classes_", "n_features_", "feature_importances_"]),
        ],
        ["Тест: нейронные сети"] =
        [
            new("What does a single neuron do?", "Neural networks", "A weighted sum of the inputs plus a bias, then an activation function.", ["Stores one pixel", "Adds inputs with weights, adds a bias and applies an activation", "Sorts data", "Picks a random answer"]),
            new("What is tuned when a neural network is trained?", "Training", "Training means finding the weights and biases that make the error smallest.", ["Weights and biases", "The number of pixels", "The order of the layers", "The model's name"]),
            new("What does the loss function show?", "Training", "How far the model's predictions are from the correct answers.", ["The learning speed", "The number of layers", "The dataset size", "How wrong the model is"]),
            new("What happens with a learning rate that is too large?", "Gradient descent", "The model jumps over the minimum and the error can grow.", ["Training becomes perfect", "Nothing", "The model jumps over the minimum and the error grows", "The model stops using the GPU"]),
            new("Which way does gradient descent step?", "Gradient descent", "Against the gradient — towards where the error falls fastest.", ["Along the gradient — where the error grows", "Against the gradient — where the error falls", "In a random direction", "Always towards zero"]),
            new("What is backpropagation?", "Neural networks", "A way to compute the gradients for every layer from the output back to the input.", ["Computing gradients from the output to the input", "Removing extra layers", "Shuffling the data", "Saving the model"]),
            new("How many neurons does the output layer need to recognise the digits 0–9?", "Neural networks", "One per class — 10.", ["1", "2", "784", "10"]),
            new("Which scikit-learn class trains a simple neural network classifier?", "scikit-learn", "MLPClassifier — a multi-layer perceptron.", ["LinearRegression", "KMeans", "MLPClassifier", "DecisionTreeRegressor"]),
        ],
    };
}
