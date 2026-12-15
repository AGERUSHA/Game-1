using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class MachineLearning
{
    public static CourseText En => new(
        "Machine learning basics", "scikit-learn · Models",
        "What machine learning is, regression and classification, evaluating models and how neural networks work — in plain words, with scikit-learn code.",
        ["Understand how a model learns", "Train regression and classification models in scikit-learn", "Evaluate a model with the right metrics", "Understand how a neural network works"],
        [
            new("Module 1. First models",
                L("What is machine learning", """
                    An ordinary program is rules a person wrote. Machine learning (ML) is when a program **finds the rules itself from examples**.

                    ## Example
                    Writing "spam or not spam" rules by hand is nearly impossible. But you can show a model 10,000 labelled emails, and it finds the patterns itself.

                    ## The main kinds of tasks
                    - **Regression** — predict a number: a flat's price, an exam score.
                    - **Classification** — predict a class: spam / not spam, will pass / won't pass.
                    - **Clustering** — split into similar groups without ready answers: customer segments.

                    ## Supervised learning
                    We have **features** (X) and **correct answers** (y):
                    - X: area, district, floor → y: price.
                    - X: study hours, attendance → y: score.

                    The model learns from (X, y) pairs and then predicts y for new X.

                    ## A typical process
                    1. Collect and clean the data.
                    2. Split it into training and test sets.
                    3. Train a model.
                    4. Evaluate quality on the test set.
                    5. Improve: other features, another model.

                    > A model is no smarter than its data. If the data has mistakes or a bias, the model learns them too.
                    """, "znF2U_3Z210", "10:39"),
                L("Linear regression", """
                    Linear regression is the simplest model for predicting numbers. It draws a straight line that best fits the data points.

                    ## The formula
                    `y = w · x + b`
                    - `x` — a feature (for example, study hours).
                    - `w` — the weight: how strongly x affects y.
                    - `b` — the offset.

                    The model picks `w` and `b` so the error (the gap between prediction and truth) is as small as possible.

                    ## Code in scikit-learn
                    ```python
                    from sklearn.linear_model import LinearRegression

                    X = df[['hours', 'attendance']]     # features
                    y = df['score']                     # answer

                    model = LinearRegression()
                    model.fit(X, y)                     # training
                    model.predict([[10, 0.9]])          # forecast for a new student
                    model.coef_                         # feature weights
                    ```

                    ## Reading the weights
                    A weight of 3.5 on `hours` means each extra study hour adds 3.5 points on average (all else being equal).

                    > A linear model is a good first attempt: it trains fast and is easy to explain. Complex models are compared against it.
                    """, "PaFPbb66DxQ", "9:21"),
                L("Training and test sets", """
                    You can't check a model on the same data it learned from. It's like testing a student on the exact problems from the textbook: they may simply have memorised them.

                    ## Splitting
                    ```python
                    from sklearn.model_selection import train_test_split

                    X_train, X_test, y_train, y_test = train_test_split(
                        X, y, test_size=0.2, random_state=42)

                    model.fit(X_train, y_train)
                    model.score(X_test, y_test)
                    ```
                    Usually 80% of the data goes to training and 20% to testing.

                    ## Overfitting
                    The model has "memorised" the training data, random noise included, and does badly on new data.
                    - Small error on training, large on the test set — the main sign.
                    - The cure: a simpler model, more data, regularisation.

                    ## Underfitting
                    The model is too simple and makes mistakes everywhere, on training and on test.

                    ## Cross-validation
                    ```python
                    from sklearn.model_selection import cross_val_score
                    cross_val_score(model, X, y, cv=5).mean()
                    ```
                    The data is split into 5 parts, and the model is checked 5 times, on each part. The estimate is more reliable.

                    > The test set is used once, at the very end. If you tune the model on the test set, it stops being a fair check.
                    """),
                QuizEn("Quiz: ML basics")),

            new("Module 2. Classification",
                L("Logistic regression", """
                    Despite its name, logistic regression solves **classification**: it predicts the probability that an object belongs to a class.

                    ## How it works
                    1. It computes a linear combination of features, like linear regression.
                    2. It passes the result through a **sigmoid** — a function that squeezes any number into the range 0 to 1.
                    3. If the probability is above 0.5 — class "1", otherwise "0".

                    ## Code
                    ```python
                    from sklearn.linear_model import LogisticRegression

                    model = LogisticRegression()
                    model.fit(X_train, y_train)            # y: 1 — passed, 0 — failed

                    model.predict(X_test)                  # classes
                    model.predict_proba(X_test)[:, 1]      # probability of "passed"
                    ```

                    ## The threshold can move
                    For an early warning about struggling students a threshold of 0.3 is better: let the system err on the side of "needs help" rather than miss a student who really needs it.

                    > Scale features (`StandardScaler`) before training if they're in different units: hours and percentages. Otherwise the model learns worse.
                    """, "yIYKR4sgzI8", "8:47"),
                L("Decision trees", """
                    A decision tree is a model like the game "20 questions". Each node asks about a feature, and depending on the answer we go left or right until we reach an answer.

                    ## Example
                    1. Attendance above 70%? If not → **won't pass**.
                    2. If yes: average quiz score above 60? Yes → **will pass**, no → **won't pass**.

                    ## Code
                    ```python
                    from sklearn.tree import DecisionTreeClassifier, plot_tree

                    tree = DecisionTreeClassifier(max_depth=3, random_state=42)
                    tree.fit(X_train, y_train)
                    tree.score(X_test, y_test)
                    plot_tree(tree, feature_names=X.columns, filled=True)
                    ```

                    ## Pros and cons
                    - ✔ Easy to explain: you can draw the tree and show it to a teacher.
                    - ✔ No need to scale features.
                    - ✘ A deep tree overfits easily. Limit `max_depth`.

                    ## Random forest
                    Many trees trained on different parts of the data "vote" together. Usually more accurate than one tree:
                    ```python
                    from sklearn.ensemble import RandomForestClassifier
                    RandomForestClassifier(n_estimators=200).fit(X_train, y_train)
                    ```
                    > `feature_importances_` shows which features the model finds important. A good start for conclusions.
                    """, "_L39rN6gz7Y", "18:08"),
                L("Classification metrics", """
                    Accuracy (the share of correct answers) is a clear but tricky metric.

                    ## The accuracy trap
                    Out of 100 students 95 pass. A model that **always** says "will pass" gets 95% accuracy but finds not a single struggling student.

                    ## The confusion matrix
                    - **TP** — predicted "won't pass", and indeed didn't.
                    - **FP** — predicted "won't pass", but they passed (a false alarm).
                    - **FN** — predicted "will pass", but they didn't (a miss).
                    - **TN** — predicted "will pass", and they did.

                    ## Precision and recall
                    - **Precision** = TP / (TP + FP): of those we flagged, how many are really at risk?
                    - **Recall** = TP / (TP + FN): of everyone at risk, how many did we find?
                    - **F1** — the balance of the two, when both matter.

                    ```python
                    from sklearn.metrics import classification_report, confusion_matrix
                    print(confusion_matrix(y_test, pred))
                    print(classification_report(y_test, pred))
                    ```

                    ## Which matters more
                    - Missing a sick or struggling person is worse — maximise **recall**.
                    - A false alarm is costly (blocking a card) — **precision** matters more.

                    > Regression uses other metrics: MAE (the average error in the answer's units) and R² (how much of the spread the model explains).
                    """),
                QuizEn("Quiz: classification")),

            new("Module 3. Neural networks",
                L("How a neural network works", """
                    A neural network is many simple computing units (neurons) connected in layers. Each neuron does almost the same as logistic regression.

                    ## Structure
                    - **Input layer** — the features. For a 28×28 image that's 784 pixel brightnesses.
                    - **Hidden layers** — find ever more complex patterns: strokes → parts of a digit → the whole digit.
                    - **Output layer** — the answer: 10 neurons for the digits 0–9, each with a probability.

                    ## What one neuron does
                    1. Multiplies each input by its own **weight** and adds them up.
                    2. Adds a **bias**.
                    3. Passes the result through an **activation function** (ReLU, sigmoid).

                    ## A simple network in scikit-learn
                    ```python
                    from sklearn.neural_network import MLPClassifier

                    net = MLPClassifier(hidden_layer_sizes=(64, 32), max_iter=500, random_state=42)
                    net.fit(X_train, y_train)
                    net.score(X_test, y_test)
                    ```
                    Large tasks (images, text) use PyTorch or TensorFlow.

                    > "Training a network" means finding thousands or millions of weights that make the answers right. How that's done is the next lesson.
                    """, "aircAruvnKk", "18:40"),
                L("Gradient descent", """
                    Gradient descent is the main training algorithm of almost every model, from linear regression to ChatGPT.

                    ## An analogy
                    You stand on a mountain in fog and want to get down to the valley. You can't see the valley, but you feel the slope underfoot. You take a step where it goes down most steeply, and repeat.

                    ## In a model
                    - "Height" is the **loss function**: how wrong the model is.
                    - "Slope" is the **gradient**: which way to change each weight so the error grows fastest. We go the opposite way.
                    - "Step length" is the **learning rate**.

                    ```python
                    for epoch in range(1000):
                        error = predict(X, w) - y
                        gradient = X.T @ error / len(y)
                        w = w - learning_rate * gradient
                    ```

                    ## Learning rate
                    - Too small — training takes forever.
                    - Too large — the model "jumps over" the minimum and the error grows.

                    ## Backpropagation
                    In a neural network the gradient for every layer is computed from the end to the start — that's **backpropagation**.

                    > If the training error doesn't go down, first try making the learning rate 10 times smaller.
                    """, "IHZwWFHWa-w", "20:33"),
                QuizEn("Quiz: neural networks"),
                L("Practice: a student performance model", """
                    Build a model that predicts whether a student will pass an exam.

                    ## Data
                    Use the open "Student Performance" dataset (UCI / Kaggle) or generate your own: study hours, attendance, quiz scores, passed / failed.

                    ## What to do in Jupyter Notebook
                    1. Explore the data: distributions, missing values, correlations.
                    2. Split into training and test sets.
                    3. Train logistic regression and a decision tree.
                    4. Compare them by accuracy, precision and recall.
                    5. Write a conclusion: which model is better at finding struggling students, and why.

                    ## How to hand in
                    An `.ipynb` file that runs top to bottom without errors.

                    > Grading: data preparation (25), model training (25), the right metrics (25), a well-argued conclusion (25).
                    """)),
        ],
        [
            M("scikit-learn basics", """
                A hands-on walk through scikit-learn: loading data, preprocessing, training, evaluation and tuning model parameters.
                """, "-IvNzmrcyUM", "23:36"),
            M("Precision, recall and the confusion matrix", """
                Classification metrics in detail, with examples. Watch together with the "Classification metrics" article.
                """, "Kdsp6soqA7o", "7:12"),
        ]);
}
