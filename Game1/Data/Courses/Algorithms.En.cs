using static Game1.Data.Courses.Def;

namespace Game1.Data.Courses;

public static partial class Algorithms
{
    public static CourseText En => new(
        "Algorithms and data structures", "C# · Big O",
        "Algorithm complexity, binary search, sorting, stacks, queues, hash tables, trees, graphs and dynamic programming — for interviews and olympiads. Examples in C#.",
        ["Estimate an algorithm's complexity in Big O", "Pick the right data structure for a task", "Write sorting and binary search", "Solve graph and dynamic programming problems"],
        [
            new("Module 1. Complexity",
                L("Big O notation", """
                    Big O answers the question: **how many times slower does a program get when there is more data?** Not "how many seconds", but how the time grows.

                    ## The main complexity classes
                    - **O(1)** — constant: reading an array element by index.
                    - **O(log n)** — logarithmic: binary search. A million elements take about 20 steps.
                    - **O(n)** — linear: one pass over an array.
                    - **O(n log n)** — good sorts (merge sort, quicksort).
                    - **O(n²)** — two nested loops: bubble sort.
                    - **O(2ⁿ)** — trying every subset. Already at n = 40 it runs for hours.

                    ## How to count
                    ```csharp
                    int Sum(int[] a)
                    {
                        int s = 0;
                        foreach (var x in a) s += x;   // n steps
                        return s;                       // O(n)
                    }

                    bool HasDuplicate(int[] a)
                    {
                        for (int i = 0; i < a.Length; i++)
                            for (int j = i + 1; j < a.Length; j++)   // a loop inside a loop
                                if (a[i] == a[j]) return true;
                        return false;                               // O(n²)
                    }
                    ```

                    ## Simplification rules
                    - Drop constants: O(2n) = O(n).
                    - Keep the fastest-growing term: O(n² + n) = O(n²).

                    > Memory is measured in Big O too. An algorithm may be fast but need O(n) extra memory.
                    """, "XMUe3zFhM5c", "6:24"),
                L("Arrays and lists", """
                    Arrays and lists are the most common data structures. It's important to know which of their operations are fast and which are slow.

                    ## Array `int[]`
                    Elements sit next to each other in memory, so access by index is instant.
                    - Reading and writing `a[i]` — **O(1)**.
                    - Searching for a value — **O(n)**.
                    - The size is fixed.

                    ## Dynamic list `List<T>`
                    Inside is an array that doubles when it runs out of space.
                    ```csharp
                    var list = new List<int> { 5, 3, 8 };
                    list.Add(10);          // O(1) on average
                    list.Insert(0, 1);     // O(n) — every element shifts
                    list.RemoveAt(0);      // O(n)
                    list.Contains(8);      // O(n)
                    ```

                    ## Linked list `LinkedList<T>`
                    Every element keeps a link to the next one.
                    - Inserting and removing at a known spot — **O(1)**.
                    - Access by index — **O(n)**: you walk the chain.

                    ## Which to choose
                    - Index access and adding to the end — `List<T>` (95% of cases).
                    - Frequent inserts at the start or middle — `LinkedList<T>` or a `Deque`.
                    - Frequent "is it there?" checks — `HashSet<T>` (see module 3).

                    > `Contains` on a `List` looks harmless, but inside a loop it turns O(n) into O(n²). It's one of the most common causes of slow code.
                    """),
                L("Binary search", """
                    Binary search finds an element in a **sorted** array in O(log n): every step discards half of the remaining elements.

                    ## The idea
                    Like looking up a word in a dictionary: open the middle. If the word comes earlier, search the left half; if later, the right one.

                    ## Code
                    ```csharp
                    int BinarySearch(int[] a, int target)
                    {
                        int lo = 0, hi = a.Length - 1;
                        while (lo <= hi)
                        {
                            int mid = lo + (hi - lo) / 2;
                            if (a[mid] == target) return mid;
                            if (a[mid] < target) lo = mid + 1;
                            else hi = mid - 1;
                        }
                        return -1;   // not found
                    }
                    ```
                    The video shows the algorithm in Java, but the logic is the same in any language.

                    ## Why it's so fast
                    - 1,000 elements — at most 10 steps.
                    - 1,000,000 — 20 steps.
                    - 1,000,000,000 — 30 steps.

                    > `lo + (hi - lo) / 2` instead of `(lo + hi) / 2` protects against int overflow on very large arrays. The ready-made .NET version is `Array.BinarySearch`.
                    """, "xrMppTpoqdw", "10:04"),
                QuizEn("Quiz: algorithm complexity")),

            new("Module 2. Sorting",
                L("Quicksort", """
                    Quicksort is one of the fastest sorts in practice. O(n log n) on average.

                    ## The "divide and conquer" idea
                    1. Pick a **pivot** element.
                    2. Rearrange: everything smaller than the pivot to the left, larger to the right.
                    3. Recursively sort the left and right parts.

                    ## Code
                    ```csharp
                    void QuickSort(int[] a, int lo, int hi)
                    {
                        if (lo >= hi) return;
                        int p = Partition(a, lo, hi);
                        QuickSort(a, lo, p - 1);
                        QuickSort(a, p + 1, hi);
                    }

                    int Partition(int[] a, int lo, int hi)
                    {
                        int pivot = a[hi], i = lo;
                        for (int j = lo; j < hi; j++)
                            if (a[j] < pivot) (a[i], a[j]) = (a[j], a[i++]);
                        (a[i], a[hi]) = (a[hi], a[i]);
                        return i;
                    }
                    ```

                    ## The weak spot
                    If the pivot is always the smallest or largest element (for example, the array is already sorted), complexity drops to O(n²). That's why the pivot is chosen at random or as the median of three.

                    > `Array.Sort` in .NET uses introsort: quicksort that switches to heapsort if things go badly.
                    """, "Vtckgz38QHs", "13:48"),
                L("Merge sort", """
                    Merge sort always runs in O(n log n), even in the worst case. The price is O(n) extra memory.

                    ## The idea
                    1. Split the array in half until only one-element arrays remain (they're already sorted).
                    2. **Merge** pairs of sorted halves into one sorted array.

                    ## Merging two sorted arrays
                    ```csharp
                    int[] Merge(int[] left, int[] right)
                    {
                        var result = new int[left.Length + right.Length];
                        int i = 0, j = 0, k = 0;
                        while (i < left.Length && j < right.Length)
                            result[k++] = left[i] <= right[j] ? left[i++] : right[j++];
                        while (i < left.Length) result[k++] = left[i++];
                        while (j < right.Length) result[k++] = right[j++];
                        return result;
                    }

                    int[] MergeSort(int[] a)
                    {
                        if (a.Length <= 1) return a;
                        int mid = a.Length / 2;
                        return Merge(MergeSort(a[..mid]), MergeSort(a[mid..]));
                    }
                    ```

                    ## When to choose it
                    - You need **stability**: equal elements keep their order (important when sorting by several fields).
                    - The data doesn't fit in memory and lives on disk (external sorting).

                    > The LINQ `OrderBy` method in C# is a stable sort; `Array.Sort` is not.
                    """, "3j0SWDX4AtU", "13:45"),
                QuizEn("Quiz: sorting"),
                L("Practice: comparing sorts", """
                    Implement and compare three sorts in C#.

                    ## Task
                    1. Write bubble sort, quicksort and merge sort.
                    2. Generate arrays of 1,000, 10,000 and 100,000 random numbers.
                    3. Time each sort with `Stopwatch`.
                    4. Check a special case: an already sorted array.
                    5. Put the results in a table and explain them with Big O.

                    ## How to hand in
                    A `.zip` with the console project and a `.pdf` or `.docx` report with the table and conclusions.

                    > Grading: correct sorts (40), fair measurements (25), explanation of the results (25), clean code (10).
                    """)),

            new("Module 3. Data structures",
                L("Stack and queue", """
                    A stack and a queue are lists with a restriction: you can add and take elements only at certain ends. In return both operations are O(1).

                    ## Stack (LIFO — last in, first out)
                    Like a pile of plates: put on top, take from the top.
                    ```csharp
                    var stack = new Stack<int>();
                    stack.Push(1); stack.Push(2);
                    stack.Pop();    // 2
                    stack.Peek();   // 1 — look without taking
                    ```
                    Where it's used: the Undo button (Ctrl+Z), the call stack, checking brackets.

                    ## Example: are the brackets balanced
                    ```csharp
                    bool IsBalanced(string s)
                    {
                        var st = new Stack<char>();
                        foreach (var c in s)
                        {
                            if (c is '(' or '[' or '{') st.Push(c);
                            else if (c is ')' or ']' or '}')
                            {
                                if (st.Count == 0) return false;
                                var open = st.Pop();
                                if ((open, c) is not (('(', ')') or ('[', ']') or ('{', '}'))) return false;
                            }
                        }
                        return st.Count == 0;
                    }
                    ```

                    ## Queue (FIFO — first in, first out)
                    Like a queue at the checkout.
                    ```csharp
                    var queue = new Queue<string>();
                    queue.Enqueue("Aidana"); queue.Enqueue("Timur");
                    queue.Dequeue();   // "Aidana"
                    ```
                    Where it's used: print queues, order processing, breadth-first graph traversal.
                    """, "wjI1WNcIntg", "5:46"),
                L("Hash tables", """
                    A hash table stores "key → value" pairs and finds a value by key in **O(1)** on average. It's the most popular data structure in real programs.

                    ## How it works
                    1. A **hash function** turns the key into a number: `"Aidana"` → 7.
                    2. The number picks the array cell where the value goes.
                    3. To look up, the hash is computed again and we go straight to the right cell.

                    ## Collisions
                    Two different keys can give the same number. Then the cell holds a small list. With a good hash function those lists stay short.

                    ## In C#
                    ```csharp
                    var scores = new Dictionary<string, int>();
                    scores["Aidana"] = 92;
                    scores["Timur"] = 67;

                    if (scores.TryGetValue("Aidana", out var s)) Console.WriteLine(s);

                    var seen = new HashSet<int>();
                    seen.Add(5);
                    seen.Contains(5);   // O(1), while List gives O(n)
                    ```

                    ## A classic task: two numbers that add up to target
                    ```csharp
                    (int, int)? TwoSum(int[] a, int target)
                    {
                        var index = new Dictionary<int, int>();
                        for (int i = 0; i < a.Length; i++)
                        {
                            if (index.TryGetValue(target - a[i], out var j)) return (j, i);
                            index[a[i]] = i;
                        }
                        return null;   // O(n) instead of O(n²) with two loops
                    }
                    ```
                    > If a task says "quickly check whether we've seen it", you almost certainly need a `HashSet` or a `Dictionary`.
                    """, "FsfRsGFHuv4", "13:26"),
                L("Binary search trees", """
                    A tree is a structure of nodes: each node has a value and links to its children. A binary search tree (BST) stores data so that search takes O(log n).

                    ## The BST rule
                    For every node: everything in the **left** subtree is **smaller**, everything in the **right** is **larger**.

                    ## Search
                    ```csharp
                    class Node(int value)
                    {
                        public int Value = value;
                        public Node? Left, Right;
                    }

                    bool Contains(Node? node, int x)
                    {
                        while (node != null)
                        {
                            if (x == node.Value) return true;
                            node = x < node.Value ? node.Left : node.Right;
                        }
                        return false;
                    }
                    ```

                    ## In-order traversal
                    Left subtree → node → right subtree. For a BST it gives the values **sorted**.
                    ```csharp
                    void InOrder(Node? n)
                    {
                        if (n == null) return;
                        InOrder(n.Left);
                        Console.Write($"{n.Value} ");
                        InOrder(n.Right);
                    }
                    ```

                    ## Balancing
                    If you insert numbers in ascending order, the tree stretches into a "stick" and search becomes O(n). Balanced trees (red-black, AVL) keep their height in check. .NET builds `SortedDictionary` and `SortedSet` on them.

                    > Trees are everywhere: the file system, a page's DOM, database indexes (B-trees).
                    """, "Gt2yBZAhsGM", "20:24"),
                QuizEn("Quiz: data structures")),

            new("Module 4. Graphs and dynamic programming",
                L("Graph traversal: BFS and DFS", """
                    A graph is vertices and the edges between them: cities and roads, people and friendships, pages and links.

                    ## How to store it
                    An adjacency list: for each vertex, a list of its neighbours.
                    ```csharp
                    var graph = new Dictionary<int, List<int>>
                    {
                        [1] = [2, 3], [2] = [4], [3] = [4], [4] = [],
                    };
                    ```

                    ## Breadth-first search (BFS)
                    Goes through the graph in "waves": neighbours first, then neighbours of neighbours. It finds the **shortest path by number of edges**. It uses a queue.
                    ```csharp
                    Dictionary<int, int> Bfs(Dictionary<int, List<int>> g, int start)
                    {
                        var dist = new Dictionary<int, int> { [start] = 0 };
                        var q = new Queue<int>();
                        q.Enqueue(start);
                        while (q.Count > 0)
                        {
                            var v = q.Dequeue();
                            foreach (var u in g[v])
                                if (!dist.ContainsKey(u)) { dist[u] = dist[v] + 1; q.Enqueue(u); }
                        }
                        return dist;
                    }
                    ```

                    ## Depth-first search (DFS)
                    Follows one path to the end, then backtracks. It uses a stack or recursion. Good for finding every connected vertex, cycles and connected components. See the DFS video in the course materials.

                    > Both run in O(V + E): every vertex and every edge is processed once.
                    """, "HZ5YTanv5QE", "3:59"),
                L("Dijkstra's algorithm", """
                    Dijkstra's algorithm finds the shortest path in a graph whose edges have a **weight**: distance, time, cost. It's exactly how a navigation app builds a route.

                    ## The idea
                    1. The distance to the start is 0; to everything else, infinity.
                    2. Take the unprocessed vertex with the smallest distance.
                    3. Try to improve the distances to its neighbours: `dist[u] = min(dist[u], dist[v] + w)`.
                    4. Repeat until every vertex is processed.

                    ## Code with a priority queue
                    ```csharp
                    int[] Dijkstra(List<(int To, int W)>[] g, int start)
                    {
                        var dist = Enumerable.Repeat(int.MaxValue, g.Length).ToArray();
                        dist[start] = 0;
                        var pq = new PriorityQueue<int, int>();
                        pq.Enqueue(start, 0);
                        while (pq.TryDequeue(out var v, out var d))
                        {
                            if (d > dist[v]) continue;          // an outdated entry
                            foreach (var (u, w) in g[v])
                                if (dist[v] + w < dist[u])
                                {
                                    dist[u] = dist[v] + w;
                                    pq.Enqueue(u, dist[u]);
                                }
                        }
                        return dist;
                    }
                    ```
                    The complexity is O((V + E) log V).

                    > Dijkstra doesn't work with negative weights. For those there's the Bellman–Ford algorithm.
                    """, "EFg3u_E6eHU", "8:31"),
                L("Dynamic programming", """
                    Dynamic programming (DP) solves a problem through the answers to its smaller subproblems and **remembers** them so nothing is computed twice.

                    ## Example: Fibonacci numbers
                    Naive recursion computes the same things millions of times — O(2ⁿ).
                    ```csharp
                    long Fib(int n)
                    {
                        var dp = new long[n + 2];
                        dp[1] = 1;
                        for (int i = 2; i <= n; i++)
                            dp[i] = dp[i - 1] + dp[i - 2];   // the answer from smaller subproblems
                        return dp[n];                        // O(n)
                    }
                    ```

                    ## Example: the staircase
                    You can climb 1 or 2 steps at a time. In how many ways can you reach step n? `ways[i] = ways[i-1] + ways[i-2]` — the same formula!

                    ## How to solve DP problems
                    1. **What we store**: `dp[i]` — the answer for the first i elements.
                    2. **The transition**: how `dp[i]` is expressed through earlier values.
                    3. **The base**: answers for the smallest cases.
                    4. **The order**: compute from small to large.
                    5. **The answer**: where it is — `dp[n]`, the maximum over the array…

                    > A sign of a DP problem: "count the number of ways", "the minimum cost", "the maximum sum", and the solution is built from solutions to smaller parts.
                    """, "vYquumk4nWw", "14:27"),
                QuizEn("Quiz: graphs and dynamic programming")),
        ],
        [
            M("Big O notation", """
                Everything about Big O you need for coding interviews: loops, recursion, nested calls and common pitfalls, on code examples.
                """, "rv_ZacJYRFA", "14:39"),
            M("The queue as a data structure", """
                A follow-up to the stack lesson: how a queue works inside and where it's used.
                """, "nqXaPZi99JI", "10:07"),
            M("Depth-first search (DFS)", """
                How depth-first graph traversal works. Complements the "Graph traversal: BFS and DFS" lesson.
                """, "Urx87-NMm6c", "4:00"),
            M("Algorithms and data structures: full course", """
                A complete course from A to Z: graphs, trees, hash tables, sorting and searching. Great for reviewing before an interview.
                """, "CBYHwZcbD-s", "4:00:14"),
        ]);
}
