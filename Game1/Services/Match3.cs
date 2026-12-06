namespace Game1.Services;

/// <summary>
/// "Gems of code" — match-3. The server deals a seed; the browser plays and sends back only its moves; the server replays
/// them here with exactly the same rules as wwwroot/js/games/match3.js and computes the score, the goal and the stars
/// itself, so a score typed into a request is worth nothing.
///
/// Rules (keep in sync with match3.js):
///   8×8 board, K colors. RNG: s = s·1664525 + 1013904223 (uint32), value = s >> 8.
///   A swap of two neighbours must make a line of 3+; otherwise it is undone and costs nothing.
///   A line of 4 leaves a striped gem (horizontal line → clears its row, vertical → its column), a line of 5+ a rainbow
///   gem; a rainbow swapped with any gem clears every gem of that color (two rainbows clear the board).
///   Cleared gems score 10 × cascade; gems fall, new ones come from the RNG column by column; no move left → reshuffle.
///   Ice sits on cells and breaks when the gem on it is cleared.
/// </summary>
public static class Match3
{
    public const int W = 8, H = 8;

    public enum Goal { Collect, Score, Ice, Specials }

    public record Level(int Id, int Colors, int Moves, Goal Goal, int Target, int Color, int Star2, int Star3, (int R, int C)[] Ice);

    private static (int, int)[] Ring(int r0, int c0, int r1, int c1) =>
        Enumerable.Range(r0, r1 - r0 + 1).SelectMany(r => Enumerable.Range(c0, c1 - c0 + 1).Select(c => (r, c)))
            .Where(p => p.r == r0 || p.r == r1 || p.c == c0 || p.c == c1).ToArray();

    public static readonly Level[] Levels =
    [
        new(1, 5, 20, Goal.Collect, 10, 1, 1200, 2000, []),
        new(2, 5, 22, Goal.Collect, 15, 0, 1500, 2600, []),
        new(3, 5, 20, Goal.Score, 1000, -1, 1600, 2400, []),
        new(4, 5, 25, Goal.Ice, 0, -1, 1800, 2800, Ring(2, 2, 5, 5)),
        new(5, 6, 18, Goal.Specials, 3, -1, 1400, 2400, []),
        new(6, 6, 26, Goal.Ice, 0, -1, 2000, 3200, [.. Ring(0, 0, 1, 7), .. Ring(6, 0, 7, 7)]),
        new(7, 6, 25, Goal.Score, 3000, -1, 3800, 5000, []),
        new(8, 6, 24, Goal.Collect, 30, 3, 2600, 4000, []),
    ];

    public static Level? Find(int id) => Levels.FirstOrDefault(l => l.Id == id);

    /// <summary>The play mode changes the number of moves: easy +3, hard −3.</summary>
    public static int MovesFor(Level l, string mode) => l.Moves + (mode == "easy" ? 3 : mode == "hard" ? -3 : 0);

    // ------------------------------------------------------------------ state

    public sealed class Cell { public int C; public int S; }   // C: color (−1 rainbow), S: 0 plain, 1 row, 2 column, 3 rainbow

    public sealed class Game
    {
        private uint seed;
        public readonly Cell?[,] G = new Cell?[H, W];
        public readonly bool[,] Ice = new bool[H, W];
        public readonly Level L;
        public int K => L.Colors;
        public int Score, MovesLeft, Specials, IceLeft, Cascades;
        public readonly int[] Collected = new int[6];
        public bool Won, Over;

        public Game(Level level, uint s, string mode)
        {
            L = level; seed = s == 0 ? 1u : s;
            MovesLeft = MovesFor(level, mode);
            foreach (var (r, c) in level.Ice) { Ice[r, c] = true; }
            IceLeft = level.Ice.Length;
            for (var r = 0; r < H; r++)
                for (var c = 0; c < W; c++)
                    G[r, c] = new Cell { C = SafeColor(r, c) };
            if (!HasMove()) Reshuffle();
        }

        private int Next() { seed = unchecked(seed * 1664525u + 1013904223u); return (int)(seed >> 8); }
        private int Rnd(int n) => Next() % n;

        private int Col(int r, int c) => G[r, c]?.C ?? -2;

        /// <summary>A color that doesn't complete a line with the two cells to the left or above.</summary>
        private int SafeColor(int r, int c)
        {
            int col;
            do col = Rnd(K);
            while ((c >= 2 && Col(r, c - 1) == col && Col(r, c - 2) == col) || (r >= 2 && Col(r - 1, c) == col && Col(r - 2, c) == col));
            return col;
        }

        private bool MatchAt(int r, int c)
        {
            var col = Col(r, c);
            if (col < 0) return false;
            int h = 1, v = 1;
            for (var x = c - 1; x >= 0 && Col(r, x) == col; x--) h++;
            for (var x = c + 1; x < W && Col(r, x) == col; x++) h++;
            for (var y = r - 1; y >= 0 && Col(y, c) == col; y--) v++;
            for (var y = r + 1; y < H && Col(y, c) == col; y++) v++;
            return h >= 3 || v >= 3;
        }

        private void SwapCells(int r1, int c1, int r2, int c2) => (G[r1, c1], G[r2, c2]) = (G[r2, c2], G[r1, c1]);

        public bool HasMove()
        {
            for (var r = 0; r < H; r++)
                for (var c = 0; c < W; c++)
                {
                    if (G[r, c]!.S == 3) return true;
                    foreach (var (dr, dc) in new[] { (0, 1), (1, 0) })
                    {
                        int r2 = r + dr, c2 = c + dc;
                        if (r2 >= H || c2 >= W) continue;
                        SwapCells(r, c, r2, c2);
                        var ok = MatchAt(r, c) || MatchAt(r2, c2);
                        SwapCells(r, c, r2, c2);
                        if (ok) return true;
                    }
                }
            return false;
        }

        private void Reshuffle()
        {
            for (var tries = 0; tries < 50; tries++)
            {
                for (var r = 0; r < H; r++)
                    for (var c = 0; c < W; c++)
                        if (G[r, c]!.S == 0) { G[r, c]!.C = -2; G[r, c]!.C = SafeColor(r, c); }
                if (HasMove()) return;
            }
        }

        /// <summary>One move. False when it is not a legal swap (then nothing changes).</summary>
        public bool Move(int r1, int c1, int r2, int c2)
        {
            if (Over || r1 < 0 || r1 >= H || r2 < 0 || r2 >= H || c1 < 0 || c1 >= W || c2 < 0 || c2 >= W) return false;
            if (Math.Abs(r1 - r2) + Math.Abs(c1 - c2) != 1) return false;
            var a = G[r1, c1]!; var b = G[r2, c2]!;
            if (a.S == 3 || b.S == 3)
            {
                var mask = new bool[H, W];
                if (a.S == 3 && b.S == 3) { for (var r = 0; r < H; r++) for (var c = 0; c < W; c++) mask[r, c] = true; }
                else
                {
                    var color = a.S == 3 ? b.C : a.C;
                    for (var r = 0; r < H; r++) for (var c = 0; c < W; c++) if (G[r, c]!.C == color) mask[r, c] = true;
                    mask[r1, c1] = mask[r2, c2] = true;
                }
                MovesLeft--;
                Resolve(mask, null);
                return true;
            }
            SwapCells(r1, c1, r2, c2);
            if (!MatchAt(r1, c1) && !MatchAt(r2, c2)) { SwapCells(r1, c1, r2, c2); return false; }
            MovesLeft--;
            Resolve(null, [(r1, c1), (r2, c2)]);
            return true;
        }

        private record Create(int R, int C, int S, int Color);

        private (bool[,] Mask, List<Create> Creates, bool Any) FindMatches((int R, int C)[]? swap)
        {
            var mask = new bool[H, W];
            var creates = new List<Create>();
            var any = false;
            void Run(bool horizontal)
            {
                for (var i = 0; i < (horizontal ? H : W); i++)
                {
                    var j = 0;
                    while (j < (horizontal ? W : H))
                    {
                        int R(int k) => horizontal ? i : k;
                        int C(int k) => horizontal ? k : i;
                        var col = Col(R(j), C(j));
                        var len = 1;
                        while (j + len < (horizontal ? W : H) && col >= 0 && Col(R(j + len), C(j + len)) == col) len++;
                        if (col >= 0 && len >= 3)
                        {
                            any = true;
                            for (var k = j; k < j + len; k++) mask[R(k), C(k)] = true;
                            if (len >= 4)
                            {
                                var pos = j;
                                if (swap != null)
                                    foreach (var p in swap)
                                        if (horizontal ? p.R == i && p.C >= j && p.C < j + len : p.C == i && p.R >= j && p.R < j + len) { pos = horizontal ? p.C : p.R; break; }
                                var s = len >= 5 ? 3 : horizontal ? 1 : 2;
                                if (!creates.Any(x => x.R == R(pos) && x.C == C(pos))) creates.Add(new(R(pos), C(pos), s, s == 3 ? -1 : col));
                            }
                        }
                        j += len;
                    }
                }
            }
            Run(true); Run(false);
            return (mask, creates, any);
        }

        private void Resolve(bool[,]? first, (int R, int C)[]? swap)
        {
            var cascade = 0;
            while (true)
            {
                cascade++;
                bool[,] mask; List<Create> creates;
                if (cascade == 1 && first != null) { mask = first; creates = []; }
                else
                {
                    var f = FindMatches(cascade == 1 ? swap : null);
                    if (!f.Any) break;
                    mask = f.Mask; creates = f.Creates;
                }
                // striped gems in the cleared set fire their row / column, and so on
                var queue = new List<(int R, int C)>();
                for (var r = 0; r < H; r++) for (var c = 0; c < W; c++) if (mask[r, c] && G[r, c]!.S is 1 or 2) queue.Add((r, c));
                for (var q = 0; q < queue.Count; q++)
                {
                    var (qr, qc) = queue[q];
                    var row = G[qr, qc]!.S == 1;
                    for (var k = 0; k < (row ? W : H); k++)
                    {
                        int r = row ? qr : k, c = row ? k : qc;
                        if (mask[r, c]) continue;
                        mask[r, c] = true;
                        if (G[r, c]!.S is 1 or 2) queue.Add((r, c));
                    }
                }
                foreach (var x in creates) mask[x.R, x.C] = false;
                for (var r = 0; r < H; r++)
                    for (var c = 0; c < W; c++)
                    {
                        if (!mask[r, c]) continue;
                        var cell = G[r, c]!;
                        if (cell.C >= 0) Collected[cell.C]++;
                        Score += 10 * cascade;
                        if (Ice[r, c]) { Ice[r, c] = false; IceLeft--; }
                        G[r, c] = null;
                    }
                foreach (var x in creates) { G[x.R, x.C] = new Cell { C = x.Color, S = x.S }; Specials++; }
                // gravity, then new gems column by column from the top
                for (var c = 0; c < W; c++)
                {
                    var write = H - 1;
                    for (var r = H - 1; r >= 0; r--)
                        if (G[r, c] != null) { var g = G[r, c]; G[r, c] = null; G[write, c] = g; write--; }
                    for (var r = write; r >= 0; r--) G[r, c] = new Cell { C = Rnd(K) };
                }
            }
            Cascades = Math.Max(Cascades, cascade - 1);
            if (!HasMove()) Reshuffle();
            CheckEnd();
        }

        public int Progress => L.Goal switch
        {
            Goal.Collect => Math.Min(L.Target, Collected[L.Color]),
            Goal.Score => Math.Min(L.Target, Score),
            Goal.Ice => L.Ice.Length - IceLeft,
            _ => Math.Min(L.Target, Specials),
        };
        public int Target => L.Goal == Goal.Ice ? L.Ice.Length : L.Target;

        private void CheckEnd()
        {
            if (Progress >= Target) { Won = true; Over = true; Score += MovesLeft * 50; }   // moves left become points
            else if (MovesLeft <= 0) Over = true;
        }

        public int Stars => !Won ? 0 : Score >= L.Star3 ? 3 : Score >= L.Star2 ? 2 : 1;
    }

    public record Replay(bool Valid, bool Won, int Score, int Stars, int Progress, int Target, int MovesUsed, bool Over = false);

    // ------------------------------------------------------------------ rounds on the server

    public const string GameId = "match3";

    /// <summary>Level 1 is open; each won level opens the next one.</summary>
    public static int Unlocked(IReadOnlyDictionary<int, int> best)
    {
        var n = 1;
        while (n < Levels.Length && best.GetValueOrDefault(n) > 0) n++;
        return n;
    }

    /// <summary>The client asks for a level with an "m3L{n}" option.</summary>
    public static int? RequestedLevel(string? mode) =>
        (mode ?? "").Split(',').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("m3L")) is { } o && int.TryParse(o[3..], out var n) ? n : null;

    /// <summary>What the round stores: "lvl-normal,m3:3:123456" (fits the 30-character Mode).</summary>
    public static string ModeString(string playMode, int level, uint seed) => $"lvl-{playMode},m3:{level}:{seed}";

    public static (int Level, uint Seed)? ParseMode(string? mode)
    {
        var part = (mode ?? "").Split(',').FirstOrDefault(x => x.StartsWith("m3:"));
        var bits = part?.Split(':');
        return bits is { Length: 3 } && int.TryParse(bits[1], out var l) && uint.TryParse(bits[2], out var s) ? (l, s) : null;
    }

    /// <summary>XP base: a win pays a third of the maximum per star; a lost level that was played to the last move pays for the progress made.</summary>
    public static int BaseXp(Replay r, int maxXp) =>
        !r.Valid ? 0
        : r.Won ? (int)Math.Round(maxXp * r.Stars / 3.0)
        : r.Over && r.Target > 0 ? (int)Math.Round(maxXp / 6.0 * Math.Min(1.0, (double)r.Progress / r.Target)) : 0;

    /// <summary>Replays the moves of a round from its seed. Any illegal move makes the whole round invalid.</summary>
    public static Replay Play(Level level, uint seed, string mode, IReadOnlyList<int[]> moves)
    {
        var g = new Game(level, seed, mode);
        var used = 0;
        if (moves.Count > 60) return new(false, false, 0, 0, 0, g.Target, 0);
        foreach (var m in moves)
        {
            if (g.Over || m is not { Length: 4 } || !g.Move(m[0], m[1], m[2], m[3])) return new(false, false, 0, 0, 0, g.Target, used);
            used++;
        }
        return new(true, g.Won, g.Score, g.Stars, g.Progress, g.Target, used, g.Over);
    }
}
